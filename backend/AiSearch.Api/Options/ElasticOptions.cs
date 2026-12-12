namespace AiSearch.Api.Options;

/// <summary>Bound from the <c>Elastic</c> configuration section (env: <c>Elastic__*</c>).</summary>
public sealed class ElasticOptions
{
    public const string SectionName = "Elastic";

    public string Url { get; set; } = "";
    public string Username { get; set; } = "elastic";
    public string Password { get; set; } = "";
    public string Index { get; set; } = "";

    public bool IsConfigured =>
        !string.IsNullOrWhiteSpace(Index) &&
        Uri.TryCreate(Url?.Trim(), UriKind.Absolute, out _);
}
