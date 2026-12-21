using System.ComponentModel.DataAnnotations;

namespace dotnetapp.Dtos
{
    public class ChatRequest
    {
        [Required(ErrorMessage = "message must not be blank")]
        [MaxLength(2000, ErrorMessage = "message must be at most 2000 characters")]
        public string Message { get; set; } = string.Empty;

        /// <summary>
        /// Identifies the conversation. Send back the SessionId returned in a
        /// previous reply to continue the same conversation with memory. If
        /// omitted, a new session is started.
        /// </summary>
        public string? SessionId { get; set; }
    }
}
