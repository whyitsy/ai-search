namespace AiSearch.Api.Options;

/// <summary>Bound from the <c>DeepSeek</c> configuration section (env: <c>DeepSeek__*</c>).</summary>
public sealed class DeepSeekOptions
{
    public const string SectionName = "DeepSeek";
    public const int DefaultQueryTimeoutMs = 3000;

    public string ApiKey { get; set; } = "";
    public string BaseUrl { get; set; } = "https://api.deepseek.com";
    public string Model { get; set; } = "deepseek-flash";

    /// <summary>Query-understanding call budget; search never waits longer than this for the LLM.</summary>
    public int QueryTimeoutMs { get; set; } = DefaultQueryTimeoutMs;

    public bool IsConfigured => !string.IsNullOrWhiteSpace(ApiKey);

    public TimeSpan QueryTimeout =>
        TimeSpan.FromMilliseconds(QueryTimeoutMs > 0 ? QueryTimeoutMs : DefaultQueryTimeoutMs);
}
