using System.Text.Json;
using AiSearch.Api.Models;

namespace AiSearch.Api.Services;

public sealed record MappedSearch(
    long Total,
    long TookMs,
    IReadOnlyList<SearchItemDto> Items,
    FacetsDto Facets,
    IReadOnlyList<CachedHit> CacheHits);

/// <summary>Maps the raw <c>_search</c> JSON to API DTOs. Also extracts hits kept for AI context.</summary>
public static class ElasticResponseMapper
{
    private const int SnippetLength = 200;
    private const int CachedBodyLength = 600;
    private const int MaxHighlights = 5;

    public static MappedSearch Map(string responseBody, long elapsedMs)
    {
        using var document = JsonDocument.Parse(responseBody);
        var root = document.RootElement;

        var items = new List<SearchItemDto>();
        var cacheHits = new List<CachedHit>();

        if (root.TryGetProperty("hits", out var hits) &&
            hits.TryGetProperty("hits", out var hitArray) &&
            hitArray.ValueKind == JsonValueKind.Array)
        {
            foreach (var hit in hitArray.EnumerateArray())
            {
                var id = GetString(hit, "_id") ?? "";
                var source = hit.TryGetProperty("_source", out var sourceElement) &&
                             sourceElement.ValueKind == JsonValueKind.Object
                    ? sourceElement
                    : default;

                var title = GetString(source, "title") ?? id;
                var url = NullIfBlank(GetString(source, "url"));
                var catNo = NullIfBlank(GetString(source, "cat_no"));
                var body = GetString(source, "body") ?? "";

                var bodyHighlights = ReadHighlights(hit, "body");
                var titleHighlights = ReadHighlights(hit, "title");
                var highlights = bodyHighlights
                    .Concat(titleHighlights)
                    .Take(MaxHighlights)
                    .ToArray();
                var snippet = bodyHighlights.FirstOrDefault() ?? Truncate(body, SnippetLength);

                items.Add(new SearchItemDto(
                    id,
                    title,
                    url,
                    GetString(source, "content_type") ?? "",
                    catNo,
                    NullIfBlank(GetString(source, "product_category")),
                    NullIfBlank(GetString(source, "detail_category")),
                    NullIfBlank(GetString(source, "characteristic")),
                    snippet,
                    highlights));

                cacheHits.Add(new CachedHit(id, title, url, catNo, Truncate(body, CachedBodyLength)));
            }
        }

        var facets = new FacetsDto(
            ReadFacet(root, "content_type"),
            ReadFacet(root, "product_category"),
            ReadFacet(root, "detail_category"),
            ReadFacet(root, "characteristic"));

        return new MappedSearch(ReadTotal(root), ReadTook(root, elapsedMs), items, facets, cacheHits);
    }

    public static IReadOnlyList<string> MapTitles(string responseBody, int limit)
    {
        using var document = JsonDocument.Parse(responseBody);
        if (!document.RootElement.TryGetProperty("hits", out var hits) ||
            !hits.TryGetProperty("hits", out var hitArray) ||
            hitArray.ValueKind != JsonValueKind.Array)
        {
            return [];
        }

        return hitArray
            .EnumerateArray()
            .Select(hit => hit.TryGetProperty("_source", out var source) ? GetString(source, "title") : null)
            .Where(title => !string.IsNullOrWhiteSpace(title))
            .Select(title => title!)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Take(limit)
            .ToArray();
    }

    private static long ReadTotal(JsonElement root)
    {
        if (!root.TryGetProperty("hits", out var hits) ||
            !hits.TryGetProperty("total", out var total))
        {
            return 0;
        }

        if (total.ValueKind == JsonValueKind.Object)
        {
            return total.TryGetProperty("value", out var value) && value.TryGetInt64(out var parsed)
                ? parsed
                : 0;
        }

        return total.TryGetInt64(out var number) ? number : 0;
    }

    private static long ReadTook(JsonElement root, long elapsedMs) =>
        root.TryGetProperty("took", out var took) && took.TryGetInt64(out var parsed)
            ? parsed
            : elapsedMs;

    private static IReadOnlyList<FacetValueDto> ReadFacet(JsonElement root, string field)
    {
        if (!root.TryGetProperty("aggregations", out var aggregations) ||
            !aggregations.TryGetProperty(field, out var aggregation) ||
            !aggregation.TryGetProperty("buckets", out var buckets) ||
            buckets.ValueKind != JsonValueKind.Array)
        {
            return [];
        }

        var values = new List<FacetValueDto>();
        foreach (var bucket in buckets.EnumerateArray())
        {
            if (!bucket.TryGetProperty("key", out var keyElement))
            {
                continue;
            }

            var key = keyElement.ValueKind == JsonValueKind.String
                ? keyElement.GetString() ?? ""
                : keyElement.GetRawText();
            var count = bucket.TryGetProperty("doc_count", out var countElement) &&
                        countElement.TryGetInt64(out var parsedCount)
                ? parsedCount
                : 0;
            values.Add(new FacetValueDto(key, count));
        }

        return values;
    }

    private static IReadOnlyList<string> ReadHighlights(JsonElement hit, string field)
    {
        if (!hit.TryGetProperty("highlight", out var highlight) ||
            !highlight.TryGetProperty(field, out var fragments) ||
            fragments.ValueKind != JsonValueKind.Array)
        {
            return [];
        }

        return fragments
            .EnumerateArray()
            .Where(fragment => fragment.ValueKind == JsonValueKind.String)
            .Select(fragment => fragment.GetString() ?? "")
            .Where(fragment => fragment.Length > 0)
            .ToArray();
    }

    private static string? GetString(JsonElement element, string propertyName) =>
        element.ValueKind == JsonValueKind.Object &&
        element.TryGetProperty(propertyName, out var value) &&
        value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    private static string? NullIfBlank(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value;

    private static string Truncate(string value, int maxLength) =>
        value.Length <= maxLength ? value : value[..maxLength] + "…";
}
