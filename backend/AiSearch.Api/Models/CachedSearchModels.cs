namespace AiSearch.Api.Models;

/// <summary>Compact hit kept in memory so AI overview/follow-up can cite it later.</summary>
public sealed record CachedHit(
    string Id,
    string Title,
    string? Url,
    string? CatNo,
    string? Body);

public sealed record CachedSearchResult(
    string SearchId,
    string OriginalQuery,
    IReadOnlyList<CachedHit> Hits,
    IReadOnlyList<CitationDto> Citations);

public sealed record SearchExecutionResult(
    SearchResponseDto Response,
    IReadOnlyList<CachedHit> CacheHits);
