namespace AiSearch.Api.Services;

public sealed record QueryUnderstandingResult(
    string DetectedLanguage,
    IReadOnlyList<string> Keywords,
    string Mode);

public static class QueryModes
{
    public const string LlmExpanded = "bm25+llm-expansion";
    public const string Fallback = "bm25-only";
}
