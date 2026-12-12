using AiSearch.Api.Clients;
using AiSearch.Api.Options;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;

namespace AiSearch.Api.Services;

/// <summary>
/// Turns a Chinese or English question into structured English BM25 terms
/// (<c>core</c> + <c>expansions</c>). If the model is missing, slow or returns junk,
/// search continues with the original words (never fails the request).
/// </summary>
public sealed class QueryUnderstandingService
{
    public static readonly TimeSpan CacheTtl = TimeSpan.FromMinutes(10);
    private const string CacheKeyPrefix = "query-understanding:";

    private readonly IDeepSeekClient _client;
    private readonly IMemoryCache _cache;
    private readonly DeepSeekOptions _options;
    private readonly ILogger<QueryUnderstandingService> _logger;

    public QueryUnderstandingService(
        IDeepSeekClient client,
        IMemoryCache cache,
        IOptions<DeepSeekOptions> options,
        ILogger<QueryUnderstandingService> logger)
    {
        _client = client;
        _cache = cache;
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
                "Query understanding skipped (DeepSeek not configured); original={Query} core={Core}",
                query,
                string.Join(',', fallback.Core));
            return fallback;
        }

        // Cache key is the normalized query only: the strictness mode must not trigger
        // a second, possibly different, LLM rewrite for the same query.
        var cacheKey = BuildCacheKey(query);
        if (_cache.TryGetValue(cacheKey, out QueryUnderstandingResult? cached) && cached is not null)
        {
            _logger.LogInformation(
                "Query understanding cache hit; original={Query} core={Core} expansions={Expansions}",
                query,
                string.Join(',', cached.Core),
                string.Join(',', cached.Expansions));
            return cached;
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
                "Query understanding original={Query} language={Language} core={Core} expansions={Expansions}",
                query,
                parsed.DetectedLanguage,
                string.Join(',', parsed.Core),
                string.Join(',', parsed.Expansions));

            _cache.Set(cacheKey, parsed, CacheTtl);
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
        var core = query
            .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(token => token.Trim('"', '\'', ',', '.', ';', ':', '，', '。', '、', '？', '！', '?', '!'))
            .Where(token => token.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Take(QueryUnderstandingParser.MaxCore)
            .ToArray();

        if (core.Length == 0)
        {
            core = [query.Trim()];
        }

        return new QueryUnderstandingResult(LanguageDetector.Detect(query), core, []);
    }

    private static string BuildCacheKey(string query) =>
        CacheKeyPrefix + string
            .Join(' ', query.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
            .ToLowerInvariant();
}
