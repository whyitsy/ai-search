using System.Text.Json;
using AiSearch.Api.Models;
using AiSearch.Api.Services;

namespace AiSearch.Api.Tests;

public sealed class ElasticQueryBuilderTests
{
    private static SearchExecutionRequest BuildRequest() => new(
        "人参 检测",
        ["ginseng", "testing"],
        Page: 2,
        Size: 5,
        ContentTypes: ["product", "service"],
        ProductCategories: ["Single Herb"],
        DetailCategories: ["Dried roots"],
        Characteristics: ["100% Natural"]);

    [Fact]
    public void BuildSearchBody_ContainsMultiMatchFiltersPagingHighlightAndAggregations()
    {
        using var document = JsonDocument.Parse(ElasticQueryBuilder.BuildSearchBody(BuildRequest()));
        var root = document.RootElement;

        Assert.Equal(5, root.GetProperty("from").GetInt32());
        Assert.Equal(5, root.GetProperty("size").GetInt32());
        Assert.True(root.GetProperty("track_total_hits").GetBoolean());

        var boolQuery = root.GetProperty("query").GetProperty("bool");
        var multiMatch = boolQuery.GetProperty("must")[0].GetProperty("multi_match");
        Assert.Equal("ginseng testing", multiMatch.GetProperty("query").GetString());
        Assert.Equal("best_fields", multiMatch.GetProperty("type").GetString());
        Assert.Equal("or", multiMatch.GetProperty("operator").GetString());
        Assert.Equal("AUTO", multiMatch.GetProperty("fuzziness").GetString());
        Assert.Equal(
            ["title^3", "synonyms^2", "usage^1.5", "body"],
            multiMatch.GetProperty("fields").EnumerateArray().Select(field => field.GetString()!).ToArray());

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

        var highlight = root.GetProperty("highlight");
        Assert.Equal("<em>", highlight.GetProperty("pre_tags")[0].GetString());
        Assert.Equal("</em>", highlight.GetProperty("post_tags")[0].GetString());
        Assert.True(highlight.GetProperty("fields").TryGetProperty("body", out _));
        Assert.True(highlight.GetProperty("fields").TryGetProperty("title", out _));

        var aggregations = root.GetProperty("aggs");
        foreach (var field in new[] { "content_type", "product_category", "detail_category", "characteristic" })
        {
            Assert.Equal(
                10,
                aggregations.GetProperty(field).GetProperty("terms").GetProperty("size").GetInt32());
        }
    }

    [Fact]
    public void BuildSearchBody_WithoutFilters_OmitsFilterClause()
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
    public void BuildSearchBody_WithoutKeywords_FallsBackToOriginalQuery()
    {
        var request = BuildRequest() with { Keywords = [] };

        using var document = JsonDocument.Parse(ElasticQueryBuilder.BuildSearchBody(request));
        var multiMatch = document.RootElement
            .GetProperty("query")
            .GetProperty("bool")
            .GetProperty("must")[0]
            .GetProperty("multi_match");

        Assert.Equal("人参 检测", multiMatch.GetProperty("query").GetString());
    }

    [Fact]
    public void BuildSearchBody_UsesKeywordJoinAndRequestedPageSize()
    {
        using var document = JsonDocument.Parse(ElasticQueryBuilder.BuildSearchBody(BuildRequest()));
        var root = document.RootElement;
        var multiMatch = root.GetProperty("query").GetProperty("bool").GetProperty("must")[0]
            .GetProperty("multi_match");

        Assert.Equal(5, root.GetProperty("from").GetInt32());
        Assert.Equal("ginseng testing", multiMatch.GetProperty("query").GetString());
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
}
