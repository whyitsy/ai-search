using System.Text.Json;
using AiSearch.Api.Models;

namespace AiSearch.Api.Services;

/// <summary>
/// Hand-written Elasticsearch 7.x query DSL. Kept pure so it can be asserted in unit tests
/// without a live cluster.
/// </summary>
public static class ElasticQueryBuilder
{
    public static readonly string[] MultiMatchFields =
        ["title^3", "synonyms^2", "usage^1.5", "body"];

    public static readonly string[] FacetFields =
        ["content_type", "product_category", "detail_category", "characteristic"];

    public static readonly string[] SourceFields =
    [
        "id", "title", "url", "content_type", "cat_no", "product_category",
        "detail_category", "characteristic", "synonyms", "usage", "body",
    ];

    public const int FacetSize = 10;

    public static string BuildSearchBody(SearchExecutionRequest request)
    {
        var keywords = request.Keywords
            .Where(keyword => !string.IsNullOrWhiteSpace(keyword))
            .Select(keyword => keyword.Trim())
            .ToArray();
        var queryText = keywords.Length > 0 ? string.Join(' ', keywords) : request.Query;

        var filters = new List<object>();
        AddTermsFilter(filters, "content_type", request.ContentTypes);
        AddTermsFilter(filters, "product_category", request.ProductCategories);
        AddTermsFilter(filters, "detail_category", request.DetailCategories);
        AddTermsFilter(filters, "characteristic", request.Characteristics);

        var boolQuery = new Dictionary<string, object>
        {
            ["must"] = new object[]
            {
                new Dictionary<string, object>
                {
                    ["multi_match"] = new Dictionary<string, object>
                    {
                        ["query"] = queryText,
                        ["fields"] = MultiMatchFields,
                        ["type"] = "best_fields",
                        ["operator"] = "or",
                        ["fuzziness"] = "AUTO",
                    },
                },
            },
        };

        if (filters.Count > 0)
        {
            boolQuery["filter"] = filters;
        }

        var highlight = new Dictionary<string, object>
        {
            ["pre_tags"] = new[] { "<em>" },
            ["post_tags"] = new[] { "</em>" },
            ["fields"] = new Dictionary<string, object>
            {
                ["body"] = new Dictionary<string, object>
                {
                    ["fragment_size"] = 160,
                    ["number_of_fragments"] = 3,
                },
                ["title"] = new Dictionary<string, object> { ["number_of_fragments"] = 0 },
            },
        };

        var aggregations = FacetFields.ToDictionary(
            field => field,
            field => (object)new Dictionary<string, object>
            {
                ["terms"] = new Dictionary<string, object>
                {
                    ["field"] = field,
                    ["size"] = FacetSize,
                },
            });

        var body = new Dictionary<string, object?>
        {
            ["from"] = (request.Page - 1) * request.Size,
            ["size"] = request.Size,
            ["track_total_hits"] = true,
            ["query"] = new Dictionary<string, object> { ["bool"] = boolQuery },
            ["_source"] = SourceFields,
            ["highlight"] = highlight,
            ["aggs"] = aggregations,
        };

        return JsonSerializer.Serialize(body);
    }

    public static string BuildSuggestBody(string query, int size = 5)
    {
        var body = new Dictionary<string, object?>
        {
            ["size"] = size,
            ["_source"] = new[] { "title" },
            ["query"] = new Dictionary<string, object>
            {
                ["match_phrase_prefix"] = new Dictionary<string, object>
                {
                    ["title"] = new Dictionary<string, object>
                    {
                        ["query"] = query,
                        ["max_expansions"] = 10,
                    },
                },
            },
        };

        return JsonSerializer.Serialize(body);
    }

    private static void AddTermsFilter(List<object> filters, string field, IReadOnlyList<string> values)
    {
        var cleaned = values
            .Where(value => !string.IsNullOrWhiteSpace(value))
            .Select(value => value.Trim())
            .Distinct(StringComparer.Ordinal)
            .ToArray();

        if (cleaned.Length == 0)
        {
            return;
        }

        filters.Add(new Dictionary<string, object>
        {
            ["terms"] = new Dictionary<string, object> { [field] = cleaned },
        });
    }
}
