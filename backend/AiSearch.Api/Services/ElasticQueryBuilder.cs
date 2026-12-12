using System.Text.Json;
using AiSearch.Api.Models;

namespace AiSearch.Api.Services;

/// <summary>
/// Hand-written Elasticsearch 7.x query DSL. Kept pure so it can be asserted in unit tests
/// without a live cluster.
///
/// Retrieval strictness:
/// <list type="bullet">
/// <item><c>strict</c>: core terms must all match (operator=and, no fuzziness); expansions only boost.</item>
/// <item><c>balanced</c>: core terms match optionally (operator=or + fuzziness AUTO); expansions boost.</item>
/// <item><c>broad</c>: legacy behaviour, core + expansions merged into one OR query.</item>
/// </list>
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

    private const double StrictExpansionBoost = 0.3;
    private const double BalancedExpansionBoost = 0.4;
    private const double BalancedPhraseBoost = 2.0;

    public static string BuildSearchBody(SearchExecutionRequest request)
    {
        var core = Clean(request.Core);
        var expansions = Clean(request.Expansions);
        var fallbackQuery = string.IsNullOrWhiteSpace(request.Query) ? "" : request.Query.Trim();

        var boolQuery = new Dictionary<string, object>();
        if (request.Mode == SearchModes.Broad)
        {
            // Legacy: one broad OR over core + expansions (kept as an opt-in escape hatch).
            var merged = core
                .Concat(expansions)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToArray();
            var mergedText = merged.Length > 0 ? string.Join(' ', merged) : fallbackQuery;
            boolQuery["must"] = new object[] { MultiMatch(mergedText, fuzziness: "AUTO") };
        }
        else
        {
            var isStrict = request.Mode == SearchModes.Strict;
            var coreText = core.Length > 0 ? string.Join(' ', core) : fallbackQuery;
            boolQuery["must"] = new object[]
            {
                MultiMatch(
                    coreText,
                    @operator: isStrict ? "and" : "or",
                    minimumShouldMatch: isStrict ? null : "1",
                    fuzziness: "AUTO"),
            };

            var should = new List<object>();
            if (expansions.Length > 0)
            {
                should.Add(
                    MultiMatch(
                        string.Join(' ', expansions),
                        boost: isStrict ? StrictExpansionBoost : BalancedExpansionBoost));
            }

            if (!isStrict && coreText.Length > 0)
            {
                // Whole-phrase hits are a strong relevance signal, so balanced mode gives them
                // an extra 2.0 boost. It is only a should-clause: missing the phrase never filters.
                should.Add(MatchPhrase("title", coreText, BalancedPhraseBoost));
            }

            if (should.Count > 0)
            {
                boolQuery["should"] = should;
            }
        }

        var filters = new List<object>();
        AddTermsFilter(filters, "content_type", request.ContentTypes);
        AddTermsFilter(filters, "product_category", request.ProductCategories);
        AddTermsFilter(filters, "detail_category", request.DetailCategories);
        AddTermsFilter(filters, "characteristic", request.Characteristics);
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

    private static object MultiMatch(
        string query,
        string @operator = "or",
        string? minimumShouldMatch = null,
        string? fuzziness = null,
        double? boost = null)
    {
        var multiMatch = new Dictionary<string, object>
        {
            ["query"] = query,
            ["fields"] = MultiMatchFields,
            ["type"] = "best_fields",
            ["operator"] = @operator,
        };

        if (minimumShouldMatch is not null)
        {
            multiMatch["minimum_should_match"] = minimumShouldMatch;
        }

        if (fuzziness is not null)
        {
            multiMatch["fuzziness"] = fuzziness;
        }

        if (boost is not null)
        {
            multiMatch["boost"] = boost.Value;
        }

        return new Dictionary<string, object> { ["multi_match"] = multiMatch };
    }

    private static object MatchPhrase(string field, string query, double boost) =>
        new Dictionary<string, object>
        {
            ["match_phrase"] = new Dictionary<string, object>
            {
                [field] = new Dictionary<string, object>
                {
                    ["query"] = query,
                    ["boost"] = boost,
                },
            },
        };

    private static string[] Clean(IReadOnlyList<string> values) =>
        values
            .Where(value => !string.IsNullOrWhiteSpace(value))
            .Select(value => value.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();

    private static void AddTermsFilter(List<object> filters, string field, IReadOnlyList<string> values)
    {
        var cleaned = Clean(values);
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
