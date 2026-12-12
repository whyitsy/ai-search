using System.Text.Json;
using AiSearch.Api.Models;
using AiSearch.Api.Services;

namespace AiSearch.Api.Tests;

public sealed class ElasticQueryBuilderTests
{
    private const string ExpansionQuery = "panax ginseng asian ginseng";

    private static SearchExecutionRequest BuildRequest(string mode = SearchModes.Balanced) => new(
        Query: "ginseng",
        Core: ["ginseng"],
        Expansions: ["panax ginseng", "asian ginseng"],
        Mode: mode,
        Page: 2,
        Size: 5,
        ContentTypes: ["product", "service"],
        ProductCategories: ["Single Herb"],
        DetailCategories: ["Dried roots"],
        Characteristics: ["100% Natural"]);

    [Fact]
    public void Balanced_UsesOrWithFuzzinessAndBoostedExpansionShould()
    {
        using var document = JsonDocument.Parse(
            ElasticQueryBuilder.BuildSearchBody(BuildRequest(SearchModes.Balanced)));
        var boolQuery = document.RootElement.GetProperty("query").GetProperty("bool");
        var must = boolQuery.GetProperty("must")[0].GetProperty("multi_match");

        Assert.Equal("ginseng", must.GetProperty("query").GetString());
        Assert.Equal("or", must.GetProperty("operator").GetString());
        Assert.Equal("1", must.GetProperty("minimum_should_match").GetString());
        Assert.Equal("AUTO", must.GetProperty("fuzziness").GetString());
        Assert.Equal(
            ["title^3", "synonyms^2", "usage^1.5", "body"],
            must.GetProperty("fields").EnumerateArray().Select(field => field.GetString()!).ToArray());

        var shouldClauses = boolQuery.GetProperty("should").EnumerateArray().ToArray();
        Assert.Equal(2, shouldClauses.Length);

        var expansionShould = shouldClauses[0].GetProperty("multi_match");
        Assert.Equal(ExpansionQuery, expansionShould.GetProperty("query").GetString());
        Assert.Equal(0.4, expansionShould.GetProperty("boost").GetDouble(), precision: 3);
        Assert.False(expansionShould.TryGetProperty("fuzziness", out _));

        var phraseShould = shouldClauses[1].GetProperty("match_phrase").GetProperty("title");
        Assert.Equal("ginseng", phraseShould.GetProperty("query").GetString());
        Assert.Equal(2.0, phraseShould.GetProperty("boost").GetDouble(), precision: 3);

        var filters = boolQuery.GetProperty("filter").EnumerateArray().ToArray();
        Assert.Equal(4, filters.Length);
        Assert.Equal(
            ["product", "service"],
            filters[0].GetProperty("terms").GetProperty("content_type")
                .EnumerateArray().Select(value => value.GetString()!).ToArray());
        Assert.Equal(
            "Single Herb",
            filters[1].GetProperty("terms").GetProperty("product_category")[0].GetString());
        Assert.Equal(
            "Dried roots",
            filters[2].GetProperty("terms").GetProperty("detail_category")[0].GetString());
        Assert.Equal(
            "100% Natural",
            filters[3].GetProperty("terms").GetProperty("characteristic")[0].GetString());

        var highlight = document.RootElement.GetProperty("highlight");
        Assert.Equal("<em>", highlight.GetProperty("pre_tags")[0].GetString());
        Assert.Equal("</em>", highlight.GetProperty("post_tags")[0].GetString());
        Assert.True(highlight.GetProperty("fields").TryGetProperty("body", out _));
        Assert.True(highlight.GetProperty("fields").TryGetProperty("title", out _));

        var aggregations = document.RootElement.GetProperty("aggs");
        foreach (var field in new[] { "content_type", "product_category", "detail_category", "characteristic" })
        {
            Assert.Equal(
                10,
                aggregations.GetProperty(field).GetProperty("terms").GetProperty("size").GetInt32());
        }
    }

    [Fact]
    public void Strict_RequiresEveryCoreTermButKeepsFuzzyMatchingAndLowBoostExpansionShould()
    {
        using var document = JsonDocument.Parse(
            ElasticQueryBuilder.BuildSearchBody(BuildRequest(SearchModes.Strict)));
        var boolQuery = document.RootElement.GetProperty("query").GetProperty("bool");
        var must = boolQuery.GetProperty("must")[0].GetProperty("multi_match");

        Assert.Equal("ginseng", must.GetProperty("query").GetString());
        Assert.Equal("and", must.GetProperty("operator").GetString());
        Assert.Equal("AUTO", must.GetProperty("fuzziness").GetString());
        Assert.False(must.TryGetProperty("minimum_should_match", out _));

        var shouldClauses = boolQuery.GetProperty("should").EnumerateArray().ToArray();
        Assert.Single(shouldClauses);
        var should = shouldClauses[0].GetProperty("multi_match");
        Assert.Equal(ExpansionQuery, should.GetProperty("query").GetString());
        Assert.Equal(0.3, should.GetProperty("boost").GetDouble(), precision: 3);
    }

    [Fact]
    public void Strict_MultiWordCore_RequiresAllTermsAndStillAllowsFuzzyWordForms()
    {
        var request = BuildRequest(SearchModes.Strict) with
        {
            Query = "pesticide residue",
            Core = ["pesticide", "residue"],
            Expansions = ["pesticide residues"],
        };

        using var document = JsonDocument.Parse(ElasticQueryBuilder.BuildSearchBody(request));
        var boolQuery = document.RootElement.GetProperty("query").GetProperty("bool");
        var must = boolQuery.GetProperty("must")[0].GetProperty("multi_match");

        Assert.Equal("pesticide residue", must.GetProperty("query").GetString());
        Assert.Equal("and", must.GetProperty("operator").GetString());
        Assert.Equal("AUTO", must.GetProperty("fuzziness").GetString());
        var should = boolQuery.GetProperty("should")[0].GetProperty("multi_match");
        Assert.Equal("pesticide residues", should.GetProperty("query").GetString());
        Assert.Equal(0.3, should.GetProperty("boost").GetDouble(), precision: 3);
    }

    [Fact]
    public void Balanced_MultiWordCore_AddsWholePhraseBoost()
    {
        var request = BuildRequest() with
        {
            Query = "pesticide residue",
            Core = ["pesticide", "residue"],
            Expansions = ["pesticide residues"],
        };

        using var document = JsonDocument.Parse(ElasticQueryBuilder.BuildSearchBody(request));
        var shouldClauses = document.RootElement
            .GetProperty("query")
            .GetProperty("bool")
            .GetProperty("should")
            .EnumerateArray()
            .ToArray();

        Assert.Equal(2, shouldClauses.Length);
        var phrase = shouldClauses[1].GetProperty("match_phrase").GetProperty("title");
        Assert.Equal("pesticide residue", phrase.GetProperty("query").GetString());
        Assert.Equal(2.0, phrase.GetProperty("boost").GetDouble(), precision: 3);
    }

    [Fact]
    public void Broad_MergesCoreAndExpansionsIntoOneOrQuery()
    {
        using var document = JsonDocument.Parse(
            ElasticQueryBuilder.BuildSearchBody(BuildRequest(SearchModes.Broad)));
        var boolQuery = document.RootElement.GetProperty("query").GetProperty("bool");
        var must = boolQuery.GetProperty("must")[0].GetProperty("multi_match");

        Assert.Equal("ginseng panax ginseng asian ginseng", must.GetProperty("query").GetString());
        Assert.Equal("or", must.GetProperty("operator").GetString());
        Assert.Equal("AUTO", must.GetProperty("fuzziness").GetString());
        Assert.False(boolQuery.TryGetProperty("should", out _));
    }

    [Fact]
    public void Balanced_WithoutFilters_OmitsFilterClause()
    {
        var request = BuildRequest() with
        {
            ContentTypes = [],
            ProductCategories = [],
            DetailCategories = [],
            Characteristics = [],
        };

        using var document = JsonDocument.Parse(ElasticQueryBuilder.BuildSearchBody(request));
        var boolQuery = document.RootElement.GetProperty("query").GetProperty("bool");

        Assert.False(boolQuery.TryGetProperty("filter", out _));
    }

    [Fact]
    public void Balanced_WithoutCore_FallsBackToOriginalQuery()
    {
        var request = BuildRequest() with { Core = [], Expansions = [] };

        using var document = JsonDocument.Parse(ElasticQueryBuilder.BuildSearchBody(request));
        var boolQuery = document.RootElement.GetProperty("query").GetProperty("bool");
        var must = boolQuery.GetProperty("must")[0].GetProperty("multi_match");

        Assert.Equal("ginseng", must.GetProperty("query").GetString());
        var shouldClauses = boolQuery.GetProperty("should").EnumerateArray().ToArray();
        Assert.Single(shouldClauses);
        var phrase = shouldClauses[0].GetProperty("match_phrase").GetProperty("title");
        Assert.Equal("ginseng", phrase.GetProperty("query").GetString());
        Assert.Equal(2.0, phrase.GetProperty("boost").GetDouble(), precision: 3);
    }

    [Fact]
    public void BuildSuggestBody_UsesTitlePrefixMatchAndLimit()
    {
        using var document = JsonDocument.Parse(ElasticQueryBuilder.BuildSuggestBody("gin"));
        var root = document.RootElement;
        var title = root.GetProperty("query").GetProperty("match_phrase_prefix").GetProperty("title");

        Assert.Equal(5, root.GetProperty("size").GetInt32());
        Assert.Equal("gin", title.GetProperty("query").GetString());
        Assert.Equal(
            ["title"],
            root.GetProperty("_source").EnumerateArray().Select(value => value.GetString()!).ToArray());
    }

    [Theory]
    [InlineData("hbp-010", true)]
    [InlineData("SDE-006", true)]
    [InlineData("SHB-001", true)]
    [InlineData("ginseng", false)]
    [InlineData("pesticide residue", false)]
    [InlineData("panax ginseng", false)]
    public void IsCatalogLike_DetectsCatalogNumbersOnly(string query, bool expected)
    {
        Assert.Equal(expected, ElasticQueryBuilder.IsCatalogLike(query));
    }

    [Fact]
    public void CatalogNumberQuery_AddsCaseInsensitiveTermOnCatNo()
    {
        var request = BuildRequest() with
        {
            Query = "hbp-010",
            Core = ["hbp-010"],
            Expansions = [],
        };

        using var document = JsonDocument.Parse(ElasticQueryBuilder.BuildSearchBody(request));
        var boolQuery = document.RootElement.GetProperty("query").GetProperty("bool");
        var wrapper = boolQuery.GetProperty("must")[0].GetProperty("bool");
        Assert.Equal(1, wrapper.GetProperty("minimum_should_match").GetInt32());

        var shouldClauses = wrapper.GetProperty("should").EnumerateArray().ToArray();
        Assert.Equal(2, shouldClauses.Length);

        var term = shouldClauses[0].GetProperty("term").GetProperty("cat_no");
        Assert.Equal("hbp-010", term.GetProperty("value").GetString());
        Assert.True(term.GetProperty("case_insensitive").GetBoolean());
        Assert.Equal(20.0, term.GetProperty("boost").GetDouble(), precision: 3);

        // 文本兜底仍然保留，但必须是严格 AND、不带 fuzziness（否则货号查询会被放大）
        var fallback = shouldClauses[1].GetProperty("multi_match");
        Assert.Equal("hbp-010", fallback.GetProperty("query").GetString());
        Assert.Equal("and", fallback.GetProperty("operator").GetString());
        Assert.False(fallback.TryGetProperty("fuzziness", out _));
    }
}
