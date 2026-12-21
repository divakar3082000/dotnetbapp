using System.Collections.Concurrent;

namespace dotnetapp.Services
{
    /// <summary>A single conversational turn.</summary>
    public record Turn(string UserMessage, string BotReply);

    /// <summary>
    /// Short-term conversational memory. Keeps the most recent turns of each chat
    /// session in memory so the bot can understand follow-up messages that refer
    /// to earlier context (e.g. "what about the previous one?", "how much does it
    /// cost?"). Memory is bounded per session to keep prompts small and relevant.
    /// </summary>
    public class ConversationMemory
    {
        /// <summary>Number of recent turns retained per session.</summary>
        private const int MaxTurns = 8;

        private readonly ConcurrentDictionary<string, LinkedList<Turn>> _sessions = new();

        /// <summary>Returns the recent turns for a session, oldest first.</summary>
        public IReadOnlyList<Turn> GetHistory(string sessionId)
        {
            if (!_sessions.TryGetValue(sessionId, out var turns))
            {
                return Array.Empty<Turn>();
            }
            lock (turns)
            {
                return turns.ToList();
            }
        }

        /// <summary>Records one completed turn (a user message and the bot's reply).</summary>
        public void AddTurn(string sessionId, string userMessage, string botReply)
        {
            var turns = _sessions.GetOrAdd(sessionId, _ => new LinkedList<Turn>());
            lock (turns)
            {
                turns.AddLast(new Turn(userMessage, botReply));
                while (turns.Count > MaxTurns)
                {
                    turns.RemoveFirst();
                }
            }
        }

        /// <summary>Forgets everything for a session.</summary>
        public void Clear(string sessionId)
        {
            _sessions.TryRemove(sessionId, out _);
        }
    }
}
