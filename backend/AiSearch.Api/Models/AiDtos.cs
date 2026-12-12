namespace AiSearch.Api.Models;

public sealed record CitationDto(int N, string Id, string Title, string? Url);

public sealed record MetaEventDto(IReadOnlyList<CitationDto> Citations);

public sealed record DeltaEventDto(string Text);

public sealed record UsageDto(int Prompt, int Completion);

public sealed record DoneEventDto(UsageDto Usage, bool Fallback);

public sealed record ErrorEventDto(string Code, string Message);

public sealed record FollowupRequest(
    string? SearchId,
    string? Question,
    IReadOnlyList<HistoryMessageDto>? History);

public sealed record HistoryMessageDto(string? Role, string? Content);
