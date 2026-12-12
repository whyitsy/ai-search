using AiSearch.Api.Models;

namespace AiSearch.Api.Services;

/// <summary>query understanding -> Elasticsearch -> searchId cache, in that order.</summary>
public sealed class SearchOrchestrator
{
    private readonly QueryUnderstandingService _queryUnderstanding;
    private readonly ElasticSearchService _elastic;
    private readonly SearchResultCache _cache;
    private readonly ILogger<SearchOrchestrator> _logger;

    public SearchOrchestrator(
        QueryUnderstandingService queryUnderstanding,
        ElasticSearchService elastic,
        SearchResultCache cache,
        ILogger<SearchOrchestrator> logger)
    {
        _queryUnderstanding = queryUnderstanding;
        _elastic = elastic;
        _cache = cache;
        _logger = logger;
    }

    public async Task<SearchResponseDto> SearchAsync(
        SearchRequestInput input,
        CancellationToken cancellationToken)
    {
        _logger.LogInformation(
            "Search request q={Query} mode={Mode} page={Page} size={Size}",
            input.Query,
            input.Mode,
            input.Page,
            input.Size);

        var understanding = await _queryUnderstanding.UnderstandAsync(input.Query, cancellationToken);
        var executionRequest = new SearchExecutionRequest(
            input.Query,
            understanding.Core,
            understanding.Expansions,
            input.Mode,
            input.Page,
            input.Size,
            input.ContentTypes,
            input.ProductCategories,
            input.DetailCategories,
            input.Characteristics);

        var mapped = await _elastic.SearchAsync(executionRequest, cancellationToken);
        var searchId = _cache.Store(input.Query, mapped.CacheHits);

        return new SearchResponseDto(
            searchId,
            new QueryInfoDto(
                input.Query,
                understanding.DetectedLanguage,
                understanding.Keywords,
                understanding.Core,
                understanding.Expansions,
                input.Mode),
            mapped.Total,
            mapped.TookMs,
            input.Page,
            input.Size,
            mapped.Items,
            mapped.Facets);
    }
}
