using System.Text;
using System.Text.Json;

namespace dotnetapp.Services
{
    /// <summary>
    /// Thin client for Google's Gemini (Generative Language) REST API.
    /// <para>
    /// Provides <see cref="EmbedAsync"/> (text -> semantic vector for similarity
    /// search) and <see cref="GenerateAsync"/> (natural-language reply grounded in
    /// a matched FAQ). When no API key is configured, <see cref="IsEnabled"/> is
    /// false and callers fall back to a local strategy.
    /// </para>
    /// </summary>
    public class GeminiService
    {
        private const string BaseUrl = "https://generativelanguage.googleapis.com/v1beta/models/";

        private readonly IHttpClientFactory _httpClientFactory;
        private readonly ILogger<GeminiService> _logger;
        private readonly string _apiKey;
        private readonly string _embeddingModel;
        private readonly string _generationModel;

        public GeminiService(
            IHttpClientFactory httpClientFactory,
            IConfiguration configuration,
            ILogger<GeminiService> logger)
        {
            _httpClientFactory = httpClientFactory;
            _logger = logger;

            // Prefer the environment variable, fall back to appsettings.
            _apiKey = Environment.GetEnvironmentVariable("GEMINI_API_KEY")
                      ?? configuration["Gemini:ApiKey"]
                      ?? string.Empty;
            _embeddingModel = configuration["Gemini:EmbeddingModel"] ?? "text-embedding-004";
            _generationModel = configuration["Gemini:GenerationModel"] ?? "gemini-2.0-flash";
        }

        /// <summary>True when an API key is configured and Gemini calls can be made.</summary>
        public bool IsEnabled => !string.IsNullOrWhiteSpace(_apiKey);

        /// <summary>Embed text into a semantic vector, or null on failure/disabled.</summary>
        public async Task<float[]?> EmbedAsync(string text)
        {
            if (!IsEnabled)
            {
                return null;
            }
            try
            {
                var payload = new
                {
                    model = "models/" + _embeddingModel,
                    content = new { parts = new[] { new { text } } }
                };
                var url = $"{BaseUrl}{_embeddingModel}:embedContent?key={_apiKey}";
                using var doc = await PostAsync(url, payload);
                if (doc == null)
                {
                    return null;
                }

                if (!doc.RootElement.TryGetProperty("embedding", out var embedding)
                    || !embedding.TryGetProperty("values", out var values)
                    || values.ValueKind != JsonValueKind.Array)
                {
                    _logger.LogWarning("Gemini embedding response had no values");
                    return null;
                }

                var vector = new float[values.GetArrayLength()];
                var i = 0;
                foreach (var value in values.EnumerateArray())
                {
                    vector[i++] = value.GetSingle();
                }
                return vector;
            }
            catch (Exception e)
            {
                _logger.LogWarning("Gemini embedding call failed: {Message}", e.Message);
                return null;
            }
        }

        /// <summary>Generate a natural-language reply, or null on failure/disabled.</summary>
        public async Task<string?> GenerateAsync(string prompt)
        {
            if (!IsEnabled)
            {
                return null;
            }
            try
            {
                var payload = new
                {
                    contents = new[]
                    {
                        new { parts = new[] { new { text = prompt } } }
                    },
                    generationConfig = new { temperature = 0.3, maxOutputTokens = 512 }
                };
                var url = $"{BaseUrl}{_generationModel}:generateContent?key={_apiKey}";
                using var doc = await PostAsync(url, payload);
                if (doc == null)
                {
                    return null;
                }

                if (!doc.RootElement.TryGetProperty("candidates", out var candidates)
                    || candidates.ValueKind != JsonValueKind.Array
                    || candidates.GetArrayLength() == 0)
                {
                    _logger.LogWarning("Gemini generation response had no candidates");
                    return null;
                }

                var text = candidates[0]
                    .GetProperty("content")
                    .GetProperty("parts")[0]
                    .GetProperty("text")
                    .GetString();
                return text?.Trim();
            }
            catch (Exception e)
            {
                _logger.LogWarning("Gemini generation call failed: {Message}", e.Message);
                return null;
            }
        }

        private async Task<JsonDocument?> PostAsync(string url, object payload)
        {
            var client = _httpClientFactory.CreateClient();
            client.Timeout = TimeSpan.FromSeconds(30);

            var json = JsonSerializer.Serialize(payload);
            using var content = new StringContent(json, Encoding.UTF8, "application/json");
            var response = await client.PostAsync(url, content);
            var body = await response.Content.ReadAsStringAsync();

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning("Gemini API returned HTTP {Status}: {Body}", (int)response.StatusCode, body);
                return null;
            }
            return JsonDocument.Parse(body);
        }
    }
}
