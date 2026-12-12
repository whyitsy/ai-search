using System.Text.Json;

namespace AiSearch.Api.Clients;

/// <summary>Builds the OpenAI-compatible chat-completions payload DeepSeek expects.</summary>
public static class DeepSeekPayloadBuilder
{
    public static string Build(
        IReadOnlyList<ChatMessage> messages,
        string model,
        bool stream,
        bool jsonMode,
        bool thinkingDisabled)
    {
        var payload = new Dictionary<string, object?>
        {
            ["model"] = model,
            ["messages"] = messages
                .Select(message => new Dictionary<string, object?>
                {
                    ["role"] = message.Role,
                    ["content"] = message.Content,
                })
                .ToArray(),
            ["stream"] = stream,
            ["temperature"] = 0,
        };

        if (jsonMode)
        {
            payload["response_format"] = new Dictionary<string, object?> { ["type"] = "json_object" };
        }

        if (thinkingDisabled)
        {
            // deepseek-flash enables thinking by default; it must be switched off explicitly
            // so reasoning tokens do not inflate latency and cost.
            payload["thinking"] = new Dictionary<string, object?> { ["type"] = "disabled" };
        }

        return JsonSerializer.Serialize(payload);
    }
}
