using dotnetapp.Data;
using dotnetapp.Dtos;
using dotnetapp.Models;
using dotnetapp.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace dotnetapp.Controllers
{
    /// <summary>REST API for the FAQ chatbot.</summary>
    [ApiController]
    [Route("api")]
    public class ChatController : ControllerBase
    {
        private readonly ChatService _chatService;
        private readonly FaqService _faqService;
        private readonly ApplicationDbContext _db;

        public ChatController(ChatService chatService, FaqService faqService, ApplicationDbContext db)
        {
            _chatService = chatService;
            _faqService = faqService;
            _db = db;
        }

        /// <summary>
        /// Send a message to the chatbot and get an FAQ-grounded reply. Include the
        /// SessionId from a previous reply to continue the conversation with memory;
        /// leave it out to start a new session.
        /// </summary>
        [HttpPost("chat")]
        public async Task<ActionResult<ChatResponse>> Chat([FromBody] ChatRequest request)
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }
            var response = await _chatService.ReplyAsync(request.SessionId, request.Message);
            return Ok(response);
        }

        /// <summary>Return the full persisted transcript for a conversation.</summary>
        [HttpGet("chat/history/{sessionId}")]
        public async Task<ActionResult<List<ChatMessage>>> History(string sessionId)
        {
            var messages = await _db.ChatMessages
                .Where(m => m.SessionId == sessionId)
                .OrderBy(m => m.CreatedAt)
                .ToListAsync();
            return Ok(messages);
        }

        /// <summary>Clear the short-term memory for a conversation.</summary>
        [HttpDelete("chat/memory/{sessionId}")]
        public IActionResult ClearMemory(string sessionId)
        {
            _chatService.ClearMemory(sessionId);
            return NoContent();
        }

        /// <summary>List all FAQs in the knowledge base (embeddings omitted).</summary>
        [HttpGet("faqs")]
        public ActionResult<IReadOnlyList<FaqEntity>> Faqs()
        {
            return Ok(_faqService.GetFaqs());
        }
    }
}
