namespace AiSearch.Api.Options;

/// <summary>Bound from the <c>Cors</c> configuration section; origins are comma separated.</summary>
public sealed class CorsOptions
{
    public const string SectionName = "Cors";

    private const string DefaultOrigin = "http://localhost:5173";

    public string AllowedOrigins { get; set; } = DefaultOrigin;

    /// <summary>The Vite dev origin is always allowed so a missing config cannot break local dev.</summary>
    public string[] ResolveOrigins()
    {
        var configured = (AllowedOrigins ?? "")
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        return configured
            .Append(DefaultOrigin)
            .Where(origin => Uri.TryCreate(origin, UriKind.Absolute, out _))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }
}
