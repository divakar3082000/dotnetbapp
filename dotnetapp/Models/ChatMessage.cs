using System.ComponentModel.DataAnnotations;

namespace dotnetapp.Models
{
    /// <summary>
    /// Persisted record of a single chatbot interaction (one user message and
    /// the bot's reply), grouped by conversation via <see cref="SessionId"/>.
    /// </summary>
    public class ChatMessage
    {
        public long Id { get; set; }

        [Required]
        public string SessionId { get; set; } = string.Empty;

        [Required]
        [MaxLength(2000)]
        public string UserMessage { get; set; } = string.Empty;

        [Required]
        public string BotReply { get; set; } = string.Empty;

        /// <summary>Id of the matched FAQ, or null if none met the threshold.</summary>
        public long? MatchedFaqId { get; set; }

        public double? SimilarityScore { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }
}
