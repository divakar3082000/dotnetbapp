namespace dotnetapp.Dtos
{
    /// <summary>Reply returned by the chatbot.</summary>
    public class ChatResponse
    {
        /// <summary>The answer shown to the user.</summary>
        public string Reply { get; set; } = string.Empty;

        /// <summary>Whether an FAQ met the similarity threshold.</summary>
        public bool Matched { get; set; }

        /// <summary>The FAQ question that matched (null if none).</summary>
        public string? MatchedQuestion { get; set; }

        /// <summary>The category of the matched FAQ (null if none).</summary>
        public string? Category { get; set; }

        /// <summary>Cosine similarity of the best match, 0..1.</summary>
        public double Confidence { get; set; }

        /// <summary>
        /// "gemini" when rephrased by the model, "faq" when the stored answer was
        /// returned as-is, "fallback" when nothing matched.
        /// </summary>
        public string Source { get; set; } = string.Empty;

        /// <summary>Conversation id; send it back on the next request to keep memory.</summary>
        public string SessionId { get; set; } = string.Empty;

        /// <summary>
        /// The standalone question the bot actually searched for after resolving
        /// references against the history (equals the raw message when no rewrite
        /// was needed).
        /// </summary>
        public string ResolvedQuestion { get; set; } = string.Empty;
    }
}
