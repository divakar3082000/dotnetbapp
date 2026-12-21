using System.Text;
using dotnetapp.Data;
using dotnetapp.Dtos;
using dotnetapp.Models;

namespace dotnetapp.Services
{
    /// <summary>
    /// Orchestrates a chatbot turn with short-term conversational memory:
    /// resolve the session, rewrite a follow-up into a standalone question using
    /// history, embed and match against the FAQs, ground a reply in the matched
    /// FAQ (or fall back), then remember and persist the turn.
    /// </summary>
    public class ChatService
    {
        private const string FallbackReply =
            "I'm sorry, I couldn't find an answer to that in our FAQs. "
            + "Please rephrase your question, or contact our support team at support@example.com.";

        private readonly GeminiService _gemini;
        private readonly FaqService _faqService;
        private readonly ConversationMemory _memory;
        private readonly ApplicationDbContext _db;
        private readonly ILogger<ChatService> _logger;

        private readonly double _cosineThreshold;
        private readonly double _lexicalThreshold;

        public ChatService(
            GeminiService gemini,
            FaqService faqService,
            ConversationMemory memory,
            ApplicationDbContext db,
            IConfiguration configuration,
            ILogger<ChatService> logger)
        {
            _gemini = gemini;
            _faqService = faqService;
            _memory = memory;
            _db = db;
            _logger = logger;

            _cosineThreshold = configuration.GetValue("Chatbot:SimilarityThreshold", 0.65);
            _lexicalThreshold = configuration.GetValue("Chatbot:LexicalThreshold", 0.08);
        }

        public async Task<ChatResponse> ReplyAsync(string? sessionId, string userMessage)
        {
            // 1. Resolve session and load its recent history.
            var session = string.IsNullOrWhiteSpace(sessionId) ? Guid.NewGuid().ToString() : sessionId;
            var history = _memory.GetHistory(session);

            // 2. Rewrite a follow-up into a standalone question using the history.
            var searchQuery = await ContextualizeAsync(history, userMessage);

            // 3. Embed and find the best FAQ match.
            var queryEmbedding = await _gemini.EmbedAsync(searchQuery);
            var usedEmbeddings = queryEmbedding != null;
            var match = _faqService.FindBestMatch(searchQuery, queryEmbedding);
            var threshold = usedEmbeddings ? _cosineThreshold : _lexicalThreshold;

            // 4. No confident match -> fallback.
            if (match == null || match.Score < threshold)
            {
                var score = match?.Score ?? 0.0;
                _logger.LogInformation("[{Session}] No FAQ matched '{Msg}' (resolved '{Resolved}', best {Score:F3} < {Threshold})",
                    session, userMessage, searchQuery, score, threshold);
                await FinishTurnAsync(session, userMessage, FallbackReply, null, score);
                return new ChatResponse
                {
                    Reply = FallbackReply,
                    Matched = false,
                    Confidence = Round(score),
                    Source = "fallback",
                    SessionId = session,
                    ResolvedQuestion = searchQuery
                };
            }

            // 5. Ground a reply in the matched FAQ, using the conversation as context.
            var faq = match.Faq;
            var groomed = await GroundReplyAsync(history, userMessage, faq);
            var source = groomed != null ? "gemini" : "faq";
            var reply = groomed ?? faq.Answer;

            await FinishTurnAsync(session, userMessage, reply, faq.Id, match.Score);
            return new ChatResponse
            {
                Reply = reply,
                Matched = true,
                MatchedQuestion = faq.Question,
                Category = faq.Category,
                Confidence = Round(match.Score),
                Source = source,
                SessionId = session,
                ResolvedQuestion = searchQuery
            };
        }

        /// <summary>
        /// Rewrite a possibly-elliptical follow-up into a self-contained question,
        /// resolving references against recent history. Falls back to the raw
        /// message when there is no history or Gemini is unavailable.
        /// </summary>
        private async Task<string> ContextualizeAsync(IReadOnlyList<Turn> history, string userMessage)
        {
            if (history.Count == 0 || !_gemini.IsEnabled)
            {
                return userMessage;
            }
            var prompt =
                "Given the conversation history and a follow-up message, rewrite the follow-up\n" +
                "as a STANDALONE question that can be fully understood without the history.\n" +
                "Resolve any pronouns or references (e.g. \"it\", \"that\", \"the previous one\",\n" +
                "\"what about ...\") using the history. If the follow-up is already standalone,\n" +
                "return it unchanged. Return ONLY the rewritten question, with no extra text.\n\n" +
                "Conversation history:\n" + FormatHistory(history) + "\n\n" +
                "Follow-up message: \"" + userMessage + "\"\n\n" +
                "Standalone question:";

            var rewritten = await _gemini.GenerateAsync(prompt);
            if (string.IsNullOrWhiteSpace(rewritten))
            {
                return userMessage;
            }
            rewritten = rewritten.Trim();
            if (!string.Equals(rewritten, userMessage, StringComparison.OrdinalIgnoreCase))
            {
                _logger.LogInformation("Rewrote follow-up '{Msg}' -> '{Rewritten}'", userMessage, rewritten);
            }
            return rewritten;
        }

        /// <summary>
        /// Ask Gemini to phrase a conversational answer strictly grounded in the
        /// matched FAQ, using the conversation history for context. Returns null
        /// if Gemini is disabled or the call fails.
        /// </summary>
        private async Task<string?> GroundReplyAsync(IReadOnlyList<Turn> history, string userMessage, FaqEntity faq)
        {
            if (!_gemini.IsEnabled)
            {
                return null;
            }
            var historyBlock = history.Count == 0 ? "(no previous messages)" : FormatHistory(history);
            var prompt =
                "You are a helpful customer-support assistant continuing a conversation.\n" +
                "Answer the user's latest message using ONLY the information in the reference\n" +
                "answer below. Use the conversation history to understand context and references.\n" +
                "Do not invent facts. Keep the reply concise, friendly, and conversational. If the\n" +
                "reference does not fully cover the question, answer what you can and suggest\n" +
                "contacting support.\n\n" +
                "Conversation history:\n" + historyBlock + "\n\n" +
                "User's latest message: \"" + userMessage + "\"\n\n" +
                "Reference FAQ question: \"" + faq.Question + "\"\n" +
                "Reference answer: \"" + faq.Answer + "\"\n\n" +
                "Your reply:";

            return await _gemini.GenerateAsync(prompt);
        }

        private static string FormatHistory(IReadOnlyList<Turn> history)
        {
            var sb = new StringBuilder();
            foreach (var turn in history)
            {
                sb.Append("User: ").Append(turn.UserMessage).Append('\n');
                sb.Append("Assistant: ").Append(turn.BotReply).Append('\n');
            }
            return sb.ToString().Trim();
        }

        /// <summary>Remember the turn in memory and persist it to the database.</summary>
        private async Task FinishTurnAsync(string session, string userMessage, string reply, long? faqId, double score)
        {
            _memory.AddTurn(session, userMessage, reply);
            try
            {
                _db.ChatMessages.Add(new ChatMessage
                {
                    SessionId = session,
                    UserMessage = userMessage,
                    BotReply = reply,
                    MatchedFaqId = faqId,
                    SimilarityScore = Round(score)
                });
                await _db.SaveChangesAsync();
            }
            catch (Exception e)
            {
                // Persistence must never break the chat experience (e.g. DB unavailable).
                _logger.LogWarning("Could not persist chat message: {Message}", e.Message);
            }
        }

        public void ClearMemory(string sessionId) => _memory.Clear(sessionId);

        private static double Round(double value) => Math.Round(value * 1000.0) / 1000.0;
    }
}
