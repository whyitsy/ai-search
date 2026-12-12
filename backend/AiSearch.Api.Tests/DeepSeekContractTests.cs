using System.Text.Json;
using AiSearch.Api.Clients;
using AiSearch.Api.Services;

namespace AiSearch.Api.Tests;

public sealed class DeepSeekContractTests
{
    [Fact]
    public void Payload_DisablesThinkingAndEnablesStreaming()
    {
        var json = DeepSeekPayloadBuilder.Build(
            [new ChatMessage("user", "hi")],
            "deepseek-flash",
            stream: true,
            jsonMode: false,
            thinkingDisabled: true);

        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        Assert.Equal("deepseek-flash", root.GetProperty("model").GetString());
        Assert.True(root.GetProperty("stream").GetBoolean());
        Assert.Equal("disabled", root.GetProperty("thinking").GetProperty("type").GetString());
        Assert.Equal("user", root.GetProperty("messages")[0].GetProperty("role").GetString());
    }

    [Fact]
    public void Payload_JsonModeAddsResponseFormat()
    {
        var json = DeepSeekPayloadBuilder.Build(
            [new ChatMessage("user", "hi")],
            "deepseek-flash",
            stream: false,
            jsonMode: true,
            thinkingDisabled: true);

        using var document = JsonDocument.Parse(json);
        Assert.Equal(
            "json_object",
            document.RootElement.GetProperty("response_format").GetProperty("type").GetString());
    }

    [Fact]
    public void QueryUnderstandingPrompt_DemandsEnglishJsonKeywords()
    {
        var messages = PromptBuilder.QueryUnderstandingMessages("人参 检测");
        var systemPrompt = messages[0].Content;

        Assert.Equal("system", messages[0].Role);
        Assert.Contains("\"core\"", systemPrompt);
        Assert.Contains("\"expansions\"", systemPrompt);
        Assert.Contains("MUST be English", systemPrompt);
        Assert.Contains("Translate every Chinese term into English", systemPrompt);
        Assert.Contains("json", systemPrompt);
        Assert.Contains("stemming analyzer", systemPrompt);
        Assert.Contains("Never treat related topics as expansions", systemPrompt);
        Assert.Contains("ginseng root", systemPrompt);
        Assert.Contains("检测", systemPrompt);
        foreach (var forbidden in new[]
                 {
                     "testing", "analysis", "extract", "powder", "product", "quality", "service",
                     "catalogue", "root",
                 })
        {
            Assert.Contains(forbidden, systemPrompt);
        }

        Assert.Equal("人参 检测", messages[1].Content);
    }

    [Fact]
    public void SseParser_IgnoresKeepAliveAndParsesDeltaAndUsage()
    {
        Assert.Equal(DeepSeekSseKind.Ignore, DeepSeekSseParser.ParseLine(": keep-alive").Kind);
        Assert.Equal(DeepSeekSseKind.Ignore, DeepSeekSseParser.ParseLine("event: message").Kind);

        var delta = DeepSeekSseParser.ParseLine(
            """data: {"choices":[{"delta":{"content":"人参"}}]}""");
        Assert.Equal(DeepSeekSseKind.Data, delta.Kind);
        Assert.Equal("人参", delta.Update!.Text);

        var usage = DeepSeekSseParser.ParseLine(
            """data: {"choices":[{"delta":{}}],"usage":{"prompt_tokens":7,"completion_tokens":11}}""");
        Assert.Equal(7, usage.Update!.PromptTokens);
        Assert.Equal(11, usage.Update.CompletionTokens);

        Assert.Equal(DeepSeekSseKind.Done, DeepSeekSseParser.ParseLine("data: [DONE]").Kind);
    }
}
