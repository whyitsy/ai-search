namespace AiSearch.Api.Models;

/// <summary>Search strictness. The client picks one per request; the server defaults to balanced.</summary>
public static class SearchModes
{
    public const string Strict = "strict";
    public const string Balanced = "balanced";
    public const string Broad = "broad";

    public const string Default = Balanced;

    public static bool TryNormalize(string? raw, out string mode)
    {
        mode = Default;
        if (string.IsNullOrWhiteSpace(raw))
        {
            return true;
        }

        var normalized = raw.Trim().ToLowerInvariant();
        if (normalized is Strict or Balanced or Broad)
        {
            mode = normalized;
            return true;
        }

        return false;
    }
}
