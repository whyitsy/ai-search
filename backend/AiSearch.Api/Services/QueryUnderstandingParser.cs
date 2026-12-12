using System.Text.Json;

namespace AiSearch.Api.Services;

/// <summary>Parses the LLM's JSON query rewrite, tolerating markdown fences or stray prose.</summary>
public static class QueryUnderstandingParser
{
    public const int MaxKeywords = 8;

    public static QueryUnderstandingResult? Parse(string? content, string originalQuery)
    {
        if (string.IsNullOrWhiteSpace(content))
        {
            return null;
        }

        var start = content.IndexOf('{');
        var end = content.LastIndexOf('}');
        if (start < 0 || end <= start)
        {
            return null;
        }

        try
        {
            using var document = JsonDocument.Parse(content[start..(end + 1)]);
            var root = document.RootElement;

            var language = root.TryGetProperty("language", out var languageElement) &&
                           languageElement.ValueKind == JsonValueKind.String
                ? languageElement.GetString()?.Trim().ToLowerInvariant()
                : null;
            if (language is not ("zh" or "en"))
            {
                language = LanguageDetector.Detect(originalQuery);
            }

            var keywords = new List<string>();
            if (root.TryGetProperty("keywords", out var keywordsElement) &&
                keywordsElement.ValueKind == JsonValueKind.Array)
            {
                foreach (var item in keywordsElement.EnumerateArray())
                {
                    if (item.ValueKind != JsonValueKind.String)
                    {
                        continue;
                    }

                    var keyword = item.GetString()?.Trim();
                    if (!string.IsNullOrWhiteSpace(keyword) &&
                        !keywords.Contains(keyword, StringComparer.OrdinalIgnoreCase))
                    {
                        keywords.Add(keyword);
                    }
                }
            }

            if (keywords.Count == 0)
            {
                return null;
            }

            return new QueryUnderstandingResult(
                language!,
                keywords.Take(MaxKeywords).ToArray(),
                QueryModes.LlmExpanded);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
