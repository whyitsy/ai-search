using AiSearch.Api.Clients;
using AiSearch.Api.Options;
using Microsoft.Extensions.Options;

namespace AiSearch.Api.Services;

/// <summary>
/// Turns a Chinese or English question into English BM25 keywords. If the model is missing,
/// slow or returns junk, search continues with the original words (never fails the request).
/// </summary>
public sealed class QueryUnderstandingService
{
    private readonly IDeepSeekClient _client;
    private readonly DeepSeekOptions _options;
    private readonly ILogger<QueryUnderstandingService> _logger;

    public QueryUnderstandingService(
        IDeepSeekClient client,
        IOptions<DeepSeekOptions> options,
        ILogger<QueryUnderstandingService> logger)
    {
        _client = client;
        _options = options.Value;
        _logger = logger;
    }

    public async Task<QueryUnderstandingResult> UnderstandAsync(
        string query,
        CancellationToken cancellationToken)
    {
        var fallback = BuildFallback(query);
        if (!_client.IsConfigured)
        {
            _logger.LogInformation(
                "Query understanding skipped (DeepSeek not configured); original={Query} keywords={Keywords} mode={Mode}",
                query,
                string.Join(',', fallback.Keywords),
                fallback.Mode);
            return fallback;
        }

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(_options.QueryTimeout);

        try
        {
            var completion = await _client.CompleteJsonAsync(
                PromptBuilder.QueryUnderstandingMessages(query),
                timeout.Token);
            var parsed = QueryUnderstandingParser.Parse(completion.Content, query);
            if (parsed is null)
            {
                _logger.LogWarning(
                    "Query understanding returned unusable JSON; falling back. original={Query}",
                    query);
                return fallback;
            }

            _logger.LogInformation(
                "Query understanding original={Query} language={Language} keywords={Keywords} mode={Mode}",
                query,
                parsed.DetectedLanguage,
                string.Join(',', parsed.Keywords),
                parsed.Mode);
            return parsed;
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            _logger.LogWarning(
                "Query understanding timed out after {TimeoutMs}ms; falling back. original={Query}",
                _options.QueryTimeout.TotalMilliseconds,
                query);
            return fallback;
        }
        catch (Exception exception)
        {
            _logger.LogWarning(
                exception,
                "Query understanding failed; falling back. original={Query}",
                query);
            return fallback;
        }
    }

    /// <summary>Degraded mode: the original query plus whitespace splitting, exactly as specified.</summary>
    public static QueryUnderstandingResult BuildFallback(string query)
    {
        var keywords = query
            .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(token => token.Trim('"', '\'', ',', '.', ';', ':', '，', '。', '、', '？', '！', '?', '!'))
            .Where(token => token.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Take(QueryUnderstandingParser.MaxKeywords)
            .ToArray();

        if (keywords.Length == 0)
        {
            keywords = [query.Trim()];
        }

        return new QueryUnderstandingResult(LanguageDetector.Detect(query), keywords, QueryModes.Fallback);
    }
}
