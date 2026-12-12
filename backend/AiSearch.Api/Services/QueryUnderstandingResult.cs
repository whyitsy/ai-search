namespace AiSearch.Api.Services;

public sealed record QueryUnderstandingResult(
    string DetectedLanguage,
    IReadOnlyList<string> Core,
    IReadOnlyList<string> Expansions)
{
    /// <summary>Kept for API compatibility: the union of core and expansions.</summary>
    public IReadOnlyList<string> Keywords { get; } = Core.Concat(Expansions).ToArray();
}
