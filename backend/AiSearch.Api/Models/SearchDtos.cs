namespace AiSearch.Api.Models;

public sealed record QueryInfoDto(
    string Original,
    string DetectedLanguage,
    IReadOnlyList<string> Keywords,
    IReadOnlyList<string> Core,
    IReadOnlyList<string> Expansions,
    string Mode);

public sealed record SearchItemDto(
    string Id,
    string Title,
    string? Url,
    string ContentType,
    string? CatNo,
    string? ProductCategory,
    string? DetailCategory,
    string? Characteristic,
    string Snippet,
    IReadOnlyList<string> Highlights);

public sealed record FacetValueDto(string Key, long Count);

public sealed record FacetsDto(
    IReadOnlyList<FacetValueDto> ContentType,
    IReadOnlyList<FacetValueDto> ProductCategory,
    IReadOnlyList<FacetValueDto> DetailCategory,
    IReadOnlyList<FacetValueDto> Characteristic);

public sealed record SearchResponseDto(
    string SearchId,
    QueryInfoDto Query,
    long Total,
    long TookMs,
    int Page,
    int Size,
    IReadOnlyList<SearchItemDto> Items,
    FacetsDto Facets);

/// <summary>Validated shape of the <c>GET /api/search</c> query string.</summary>
public sealed record SearchRequestInput(
    string Query,
    int Page,
    int Size,
    string Mode,
    IReadOnlyList<string> ContentTypes,
    IReadOnlyList<string> ProductCategories,
    IReadOnlyList<string> DetailCategories,
    IReadOnlyList<string> Characteristics);

/// <summary>Everything needed to build the Elasticsearch request after query understanding.</summary>
public sealed record SearchExecutionRequest(
    string Query,
    IReadOnlyList<string> Core,
    IReadOnlyList<string> Expansions,
    string Mode,
    int Page,
    int Size,
    IReadOnlyList<string> ContentTypes,
    IReadOnlyList<string> ProductCategories,
    IReadOnlyList<string> DetailCategories,
    IReadOnlyList<string> Characteristics);
