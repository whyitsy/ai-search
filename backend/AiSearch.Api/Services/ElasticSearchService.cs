using System.Diagnostics;
using AiSearch.Api.Exceptions;
using AiSearch.Api.Models;
using AiSearch.Api.Options;
using Elasticsearch.Net;
using Microsoft.Extensions.Options;

namespace AiSearch.Api.Services;

/// <summary>Read-only Elasticsearch access: <c>_search</c> only, exactly as the platform allows.</summary>
public sealed class ElasticSearchService
{
    private static readonly TimeSpan HealthProbeBudget = TimeSpan.FromMilliseconds(500);
    private const int SuggestLimit = 5;

    private readonly IElasticLowLevelClient _client;
    private readonly ElasticOptions _options;
    private readonly ILogger<ElasticSearchService> _logger;

    public ElasticSearchService(
        IElasticLowLevelClient client,
        IOptions<ElasticOptions> options,
        ILogger<ElasticSearchService> logger)
    {
        _client = client;
        _options = options.Value;
        _logger = logger;
    }

    public async Task<MappedSearch> SearchAsync(SearchExecutionRequest request, CancellationToken cancellationToken)
    {
        EnsureConfigured();
        var body = ElasticQueryBuilder.BuildSearchBody(request);
        var stopwatch = Stopwatch.StartNew();

        StringResponse response;
        try
        {
            response = await _client.SearchAsync<StringResponse>(
                _options.Index,
                PostData.String(body),
                null,
                cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            _logger.LogWarning(exception, "Elasticsearch search failed for index {Index}", _options.Index);
            throw new ApiException(503, "es_unavailable", "检索服务暂时不可用", exception);
        }

        if (!response.Success)
        {
            _logger.LogWarning(
                "Elasticsearch search returned HTTP {Status}: {Body}",
                response.HttpStatusCode,
                Truncate(response.Body, 500));
            throw new ApiException(503, "es_unavailable", "检索服务暂时不可用");
        }

        stopwatch.Stop();
        var mapped = ElasticResponseMapper.Map(response.Body, stopwatch.ElapsedMilliseconds);
        _logger.LogInformation(
            "Elasticsearch search index={Index} mode={Mode} core={Core} expansions={Expansions} tookMs={TookMs} total={Total} returned={Returned}",
            _options.Index,
            request.Mode,
            string.Join(',', request.Core),
            string.Join(',', request.Expansions),
            mapped.TookMs,
            mapped.Total,
            mapped.Items.Count);

        return mapped;
    }

    public async Task<IReadOnlyList<string>> SuggestAsync(string query, CancellationToken cancellationToken)
    {
        if (!_options.IsConfigured)
        {
            return [];
        }

        var body = ElasticQueryBuilder.BuildSuggestBody(query, SuggestLimit);
        var response = await _client.SearchAsync<StringResponse>(
            _options.Index,
            PostData.String(body),
            null,
            cancellationToken);

        return response.Success ? ElasticResponseMapper.MapTitles(response.Body, SuggestLimit) : [];
    }

    /// <summary>
    /// Non-blocking readiness probe. The serverless cluster only exposes <c>_search</c>,
    /// so "can search the configured index" is the best signal available.
    /// </summary>
    public async Task<bool> ProbeAsync(CancellationToken cancellationToken)
    {
        if (!_options.IsConfigured)
        {
            return false;
        }

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(HealthProbeBudget);
        try
        {
            var response = await _client.SearchAsync<StringResponse>(
                _options.Index,
                PostData.String("{\"size\":0}"),
                null,
                timeout.Token);
            return response.Success;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            _logger.LogDebug(exception, "Elasticsearch health probe failed");
            return false;
        }
    }

    private void EnsureConfigured()
    {
        if (!_options.IsConfigured)
        {
            throw new ApiException(503, "es_unavailable", "检索服务未配置");
        }
    }

    private static string Truncate(string value, int maxLength) =>
        value.Length <= maxLength ? value : value[..maxLength];
}
