namespace dotnetapp.Models
{
    /// <summary>
    /// A single FAQ entry as read from <c>faqs.json</c> during seeding.
    /// </summary>
    public class Faq
    {
        public long Id { get; set; }
        public string Category { get; set; } = string.Empty;
        public string Question { get; set; } = string.Empty;
        public string Answer { get; set; } = string.Empty;
    }
}
