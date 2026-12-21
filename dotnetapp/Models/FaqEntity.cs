using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace dotnetapp.Models
{
    /// <summary>
    /// A FAQ persisted to the database together with its precomputed embedding
    /// vector. The <see cref="Id"/> is assigned from <c>faqs.json</c> rather than
    /// generated, so re-seeding keeps stable identifiers. The embedding is stored
    /// as a comma-separated string via a value converter (see ApplicationDbContext).
    /// </summary>
    public class FaqEntity
    {
        public long Id { get; set; }

        [Required]
        public string Category { get; set; } = string.Empty;

        [Required]
        public string Question { get; set; } = string.Empty;

        [Required]
        public string Answer { get; set; } = string.Empty;

        /// <summary>
        /// Semantic embedding of the question. Empty when Gemini was unavailable
        /// at seeding time. Not serialized in API responses.
        /// </summary>
        [JsonIgnore]
        public float[] Embedding { get; set; } = Array.Empty<float>();
    }
}
