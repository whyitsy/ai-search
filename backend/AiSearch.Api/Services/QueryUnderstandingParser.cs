using System.Text.Json;
using System.Text.RegularExpressions;

namespace AiSearch.Api.Services;

/// <summary>
/// Parses the LLM's structured query rewrite and applies a defensive filter:
/// <c>core</c> holds the meaningful words, <c>expansions</c> only true synonyms/aliases.
/// Generic topic words (testing, extract, product, ...) are rejected unless the user typed them.
/// </summary>
public static class QueryUnderstandingParser
{
    public const int MaxCore = 3;
    public const int MaxExpansions = 5;

    private static readonly Regex TokenPattern = new(
        @"[A-Za-z0-9]+",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private static readonly HashSet<string> GenericTerms = new(StringComparer.OrdinalIgnoreCase)
    {
        "testing", "test", "tests", "tested", "analysis", "analyses", "analyze", "analyse",
        "analyzed", "analysed", "extract", "extracts", "extraction", "extracted",
        "root", "roots", "powder", "powders", "product", "products", "quality", "qualities",
        "service", "services", "catalogue", "catalog", "catalogs", "supplier", "suppliers",
        "price", "prices", "buy", "wholesale", "ingredient", "ingredients", "specification",
        "specifications", "standard", "standards", "certificate", "certification", "sample",
        "samples", "herb", "herbs", "herbal", "benefit", "benefits", "application", "applications",
    };

    /// <summary>
    /// Plant-part qualifiers are acceptable inside a phrase such as "ginseng root"
    /// (the prompt allows it), but useless as a standalone expansion.
    /// </summary>
    private static readonly HashSet<string> PhraseOnlyGenericTerms = new(StringComparer.OrdinalIgnoreCase)
    {
        "root", "roots",
    };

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

            var originalTokens = Tokenize(originalQuery).ToHashSet(StringComparer.OrdinalIgnoreCase);
            // The prompt forbids generic words in core; the defensive filter below only applies
            // to expansions, because a Chinese query like "人参 检测" legitimately translates to
            // core ["ginseng","testing"] and the parser cannot map 检测 back to "testing".
            var core = (ReadArray(root, "core") ?? ReadArray(root, "keywords") ?? [])
                .Take(MaxCore)
                .ToList();
            if (core.Count == 0)
            {
                return null;
            }

            var expansions = SanitizeExpansions(ReadArray(root, "expansions"), originalTokens)
                .Where(expansion => !core.Contains(expansion, StringComparer.OrdinalIgnoreCase))
                .Take(MaxExpansions)
                .ToList();

            return new QueryUnderstandingResult(language!, core, expansions);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static List<string>? ReadArray(JsonElement root, string propertyName)
    {
        if (!root.TryGetProperty(propertyName, out var element) ||
            element.ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        var values = new List<string>();
        foreach (var item in element.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.String)
            {
                continue;
            }

            var value = item.GetString()?.Trim();
            if (!string.IsNullOrWhiteSpace(value) &&
                value.Length <= 60 &&
                !values.Contains(value, StringComparer.OrdinalIgnoreCase))
            {
                values.Add(value);
            }
        }

        return values;
    }

    private static IEnumerable<string> SanitizeExpansions(
        List<string>? values,
        HashSet<string> originalTokens)
    {
        if (values is null)
        {
            yield break;
        }

        foreach (var value in values)
        {
            var tokens = Tokenize(value).ToArray();
            if (tokens.Length > 0 && !ContainsForbiddenGeneric(tokens, originalTokens))
            {
                yield return value;
            }
        }
    }

    private static bool ContainsForbiddenGeneric(
        IReadOnlyList<string> tokens,
        HashSet<string> originalTokens)
    {
        foreach (var token in tokens)
        {
            if (!GenericTerms.Contains(token) || originalTokens.Contains(token))
            {
                continue;
            }

            if (tokens.Count > 1 && PhraseOnlyGenericTerms.Contains(token))
            {
                continue;
            }

            return true;
        }

        return false;
    }

    private static IEnumerable<string> Tokenize(string value) =>
        TokenPattern.Matches(value.ToLowerInvariant()).Select(match => match.Value);
}
