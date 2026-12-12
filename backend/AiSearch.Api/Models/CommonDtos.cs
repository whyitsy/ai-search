namespace AiSearch.Api.Models;

public sealed record HealthResponse(string Status, string Version, string Es);

public sealed record SuggestResponse(IReadOnlyList<string> Items);

public sealed record ErrorResponse(string Code, string Message);

internal static class ApiInfo
{
    public const string Version = "0.1.0";
}
