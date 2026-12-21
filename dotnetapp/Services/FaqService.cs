using System.Text.Json;
using dotnetapp.Data;
using dotnetapp.Models;
using Microsoft.EntityFrameworkCore;

namespace dotnetapp.Services
{
    /// <summary>Result of a similarity search: the matched FAQ and its score.</summary>
    public record Match(FaqEntity Faq, double Score);

    /// <summary>
    /// Seeds the FAQ knowledge base into the database (each FAQ stored together
    /// with its precomputed embedding vector) and answers similarity queries.
    /// <para>
    /// On startup the FAQs are read from <c>faqs.json</c>. When the Faqs table is
    /// empty, each question is embedded via Gemini and the FAQ + vector is
    /// persisted; the rows are then loaded into memory for fast matching. When
    /// Gemini is unavailable, embeddings are stored empty and queries fall back to
    /// a lexical Jaccard overlap so the app stays fully functional.
    /// </para>
    /// </summary>
    public class FaqService
    {
        private readonly IServiceScopeFactory _scopeFactory;
        private readonly GeminiService _gemini;
        private readonly ILogger<FaqService> _logger;

        // In-memory copy of the persisted FAQs, used for similarity search.
        private volatile List<FaqEntity> _faqs = new();

        public FaqService(
            IServiceScopeFactory scopeFactory,
            GeminiService gemini,
            ILogger<FaqService> logger)
        {
            _scopeFactory = scopeFactory;
            _gemini = gemini;
            _logger = logger;
        }

        public IReadOnlyList<FaqEntity> GetFaqs() => _faqs;

        /// <summary>Seed the database if empty, then load FAQs into memory.</summary>
        public async Task InitializeAsync()
        {
            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

            if (!await db.Faqs.AnyAsync())
            {
                await SeedFromJsonAsync(db);
            }
            else
            {
                _logger.LogInformation("faqs table already populated — skipping seed");
            }

            _faqs = await db.Faqs.AsNoTracking().ToListAsync();
            _logger.LogInformation("Loaded {Count} FAQs from database into memory", _faqs.Count);
        }

        private async Task SeedFromJsonAsync(ApplicationDbContext db)
        {
            var path = Path.Combine(AppContext.BaseDirectory, "faqs.json");
            List<Faq> loaded;
            try
            {
                await using var stream = File.OpenRead(path);
                loaded = await JsonSerializer.DeserializeAsync<List<Faq>>(stream,
                    new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? new List<Faq>();
            }
            catch (Exception e)
            {
                _logger.LogError(e, "Failed to load faqs.json from {Path}", path);
                return;
            }

            _logger.LogInformation("Seeding {Count} FAQs from faqs.json into the database", loaded.Count);
            if (!_gemini.IsEnabled)
            {
                _logger.LogWarning("GEMINI_API_KEY not set — FAQs will be stored without embeddings "
                    + "and matched using lexical similarity.");
            }

            var embedded = 0;
            foreach (var faq in loaded)
            {
                var vector = Array.Empty<float>();
                if (_gemini.IsEnabled)
                {
                    // Embed both category and question for a slightly richer signal.
                    var v = await _gemini.EmbedAsync($"{faq.Category}: {faq.Question}");
                    if (v != null)
                    {
                        vector = v;
                        embedded++;
                    }
                }
                db.Faqs.Add(new FaqEntity
                {
                    Id = faq.Id,
                    Category = faq.Category,
                    Question = faq.Question,
                    Answer = faq.Answer,
                    Embedding = vector
                });
            }

            await db.SaveChangesAsync();
            _logger.LogInformation("Stored {Count} FAQs in the database ({Embedded} with embeddings)",
                loaded.Count, embedded);
        }

        /// <summary>
        /// Find the FAQ most similar to the given query. Uses cosine similarity when
        /// a query embedding is supplied and the FAQ has one; otherwise falls back
        /// to lexical (Jaccard) overlap.
        /// </summary>
        public Match? FindBestMatch(string query, float[]? queryEmbedding)
        {
            FaqEntity? best = null;
            var bestScore = -1.0;

            foreach (var faq in _faqs)
            {
                var hasEmbedding = faq.Embedding is { Length: > 0 };
                double score = queryEmbedding != null && hasEmbedding
                    ? CosineSimilarity(queryEmbedding, faq.Embedding)
                    : LexicalSimilarity(query, faq.Question);

                if (score > bestScore)
                {
                    bestScore = score;
                    best = faq;
                }
            }

            return best == null ? null : new Match(best, bestScore);
        }

        /// <summary>Cosine similarity between two equal-length vectors, in [-1, 1].</summary>
        internal static double CosineSimilarity(float[] a, float[] b)
        {
            if (a.Length != b.Length)
            {
                return 0.0;
            }
            double dot = 0, normA = 0, normB = 0;
            for (var i = 0; i < a.Length; i++)
            {
                dot += a[i] * b[i];
                normA += a[i] * a[i];
                normB += b[i] * b[i];
            }
            if (normA == 0 || normB == 0)
            {
                return 0.0;
            }
            return dot / (Math.Sqrt(normA) * Math.Sqrt(normB));
        }

        /// <summary>Jaccard overlap of word sets — a rough offline fallback.</summary>
        internal static double LexicalSimilarity(string a, string b)
        {
            var setA = Tokenize(a);
            var setB = Tokenize(b);
            if (setA.Count == 0 || setB.Count == 0)
            {
                return 0.0;
            }
            var intersection = new HashSet<string>(setA);
            intersection.IntersectWith(setB);
            var union = new HashSet<string>(setA);
            union.UnionWith(setB);
            return (double)intersection.Count / union.Count;
        }

        private static HashSet<string> Tokenize(string text)
        {
            var tokens = new HashSet<string>();
            foreach (var token in text.ToLowerInvariant().Split(
                         new[] { ' ', '\t', '\n', '\r', '.', ',', '?', '!', ';', ':', '\'', '"', '(', ')', '/', '-' },
                         StringSplitOptions.RemoveEmptyEntries))
            {
                if (token.Length > 2)
                {
                    tokens.Add(token);
                }
            }
            return tokens;
        }
    }
}
