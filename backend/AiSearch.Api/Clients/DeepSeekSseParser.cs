using System.Text.Json;

namespace AiSearch.Api.Clients;

public enum DeepSeekSseKind
{
    Ignore,
    Data,
    Done,
}

public sealed record DeepSeekSseEvent(DeepSeekSseKind Kind, ChatStreamUpdate? Update)
{
    public static DeepSeekSseEvent Ignore { get; } = new(DeepSeekSseKind.Ignore, null);

    public static DeepSeekSseEvent Completed { get; } = new(DeepSeekSseKind.Done, null);
}

/// <summary>
/// Parses one line of a DeepSeek streaming response. Keep-alive comments
/// (<c>: keep-alive</c>), blank lines and non-data lines are ignored on purpose.
/// </summary>
public static class DeepSeekSseParser
{
    public static DeepSeekSseEvent ParseLine(string? line)
    {
        if (string.IsNullOrWhiteSpace(line))
        {
            return DeepSeekSseEvent.Ignore;
        }

        var trimmed = line.Trim();
        if (trimmed.StartsWith(':'))
        {
            return DeepSeekSseEvent.Ignore;
        }

        if (!trimmed.StartsWith("data:", StringComparison.Ordinal))
        {
            return DeepSeekSseEvent.Ignore;
        }

        var payload = trimmed[5..].Trim();
        if (payload.Length == 0)
        {
            return DeepSeekSseEvent.Ignore;
        }

        if (payload == "[DONE]")
        {
            return DeepSeekSseEvent.Completed;
        }

        try
        {
            using var document = JsonDocument.Parse(payload);
            var root = document.RootElement;

            string? text = null;
            if (root.TryGetProperty("choices", out var choices) &&
                choices.ValueKind == JsonValueKind.Array &&
                choices.GetArrayLength() > 0 &&
                choices[0].TryGetProperty("delta", out var delta) &&
                delta.ValueKind == JsonValueKind.Object &&
                delta.TryGetProperty("content", out var content) &&
                content.ValueKind == JsonValueKind.String)
            {
                var value = content.GetString();
                text = string.IsNullOrEmpty(value) ? null : value;
            }

            int? promptTokens = null;
            int? completionTokens = null;
            if (root.TryGetProperty("usage", out var usage) && usage.ValueKind == JsonValueKind.Object)
            {
                promptTokens = ReadInt32(usage, "prompt_tokens");
                completionTokens = ReadInt32(usage, "completion_tokens");
            }

            if (text is null && promptTokens is null && completionTokens is null)
            {
                return DeepSeekSseEvent.Ignore;
            }

            return new DeepSeekSseEvent(
                DeepSeekSseKind.Data,
                new ChatStreamUpdate(text, promptTokens, completionTokens));
        }
        catch (JsonException)
        {
            return DeepSeekSseEvent.Ignore;
        }
    }

    private static int? ReadInt32(JsonElement element, string propertyName) =>
        element.TryGetProperty(propertyName, out var value) && value.TryGetInt32(out var parsed)
            ? parsed
            : null;
}
