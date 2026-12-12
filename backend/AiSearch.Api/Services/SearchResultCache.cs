using AiSearch.Api.Models;
using Microsoft.Extensions.Caching.Memory;

namespace AiSearch.Api.Services;

/// <summary>Per-search context cache: 10 minutes, at most 12 hits, citations come from the top 8.</summary>
public sealed class SearchResultCache
{
    public const int MaxCachedHits = 12;
    public const int MaxCitations = 8;
    public const int TtlMinutes = 10;

    private readonly IMemoryCache _cache;
    private readonly ILogger<SearchResultCache> _logger;

    public SearchResultCache(IMemoryCache cache, ILogger<SearchResultCache> logger)
    {
        _cache = cache;
        _logger = logger;
    }

    public string Store(string originalQuery, IReadOnlyList<CachedHit> hits)
    {
        var searchId = Guid.NewGuid().ToString("N");
        var cachedHits = hits.Take(MaxCachedHits).ToArray();
        var citations = cachedHits
            .Take(MaxCitations)
            .Select((hit, index) => new CitationDto(index + 1, hit.Id, hit.Title, hit.Url))
            .ToArray();
        var entry = new CachedSearchResult(searchId, originalQuery, cachedHits, citations);

        _cache.Set(Key(searchId), entry, TimeSpan.FromMinutes(TtlMinutes));
        _logger.LogInformation(
            "Cached search context searchId={SearchId} hits={Hits} citations={Citations} ttlMinutes={TtlMinutes}",
            searchId,
            cachedHits.Length,
            citations.Length,
            TtlMinutes);

        return searchId;
    }

    public bool TryGet(string? searchId, out CachedSearchResult? entry)
    {
        if (string.IsNullOrWhiteSpace(searchId))
        {
            entry = null;
            return false;
        }

        return _cache.TryGetValue(Key(searchId), out entry) && entry is not null;
    }

    private static string Key(string searchId) => $"search:{searchId}";
}
