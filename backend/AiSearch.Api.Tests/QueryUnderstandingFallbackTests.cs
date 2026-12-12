using AiSearch.Api.Clients;
using AiSearch.Api.Options;
using AiSearch.Api.Services;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using OptionsFactory = Microsoft.Extensions.Options.Options;

namespace AiSearch.Api.Tests;

public sealed class QueryUnderstandingFallbackTests
{
    [Fact]
    public async Task MissingApiKey_UsesOriginalWordsWithoutCallingTheModel()
    {
        var client = new FakeDeepSeekClient { IsConfigured = false };

        var result = await CreateService(client).UnderstandAsync("人参 检测", CancellationToken.None);

        Assert.Equal("bm25-only", result.Mode);
        Assert.Equal("zh", result.DetectedLanguage);
        Assert.Equal(new[] { "人参", "检测" }, result.Keywords.ToArray());
        Assert.Equal(0, client.CompletionCalls);
    }

    [Fact]
    public async Task LlmFailure_FallsBackToOriginalQuery()
    {
        var client = new FakeDeepSeekClient
        {
            CompletionHandler = _ => throw new HttpRequestException("network down"),
        };

        var result = await CreateService(client).UnderstandAsync("ginseng testing", CancellationToken.None);

        Assert.Equal("bm25-only", result.Mode);
        Assert.Equal("en", result.DetectedLanguage);
        Assert.Equal(new[] { "ginseng", "testing" }, result.Keywords.ToArray());
    }

    [Fact]
    public async Task LlmTimeout_FallsBackToOriginalQuery()
    {
        var client = new FakeDeepSeekClient
        {
            CompletionHandler = async cancellationToken =>
            {
                await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
                return new ChatCompletionResult("{}", 0, 0);
            },
        };

        var result = await CreateService(client, timeoutMs: 50)
            .UnderstandAsync("人参 检测", CancellationToken.None);

        Assert.Equal("bm25-only", result.Mode);
        Assert.Equal(new[] { "人参", "检测" }, result.Keywords.ToArray());
    }

    [Fact]
    public async Task UnparsableResponse_FallsBackToOriginalQuery()
    {
        var client = new FakeDeepSeekClient
        {
            CompletionHandler = _ => Task.FromResult(new ChatCompletionResult("sorry, no json here", 0, 0)),
        };

        var result = await CreateService(client).UnderstandAsync("人参 检测", CancellationToken.None);

        Assert.Equal("bm25-only", result.Mode);
        Assert.Equal(new[] { "人参", "检测" }, result.Keywords.ToArray());
    }

    [Fact]
    public async Task ValidEnglishRewrite_IsReturnedWithLlmMode()
    {
        var client = new FakeDeepSeekClient
        {
            CompletionHandler = _ => Task.FromResult(new ChatCompletionResult(
                """{"language":"zh","keywords":["ginseng","panax ginseng","testing","analysis"]}""",
                12,
                8)),
        };

        var result = await CreateService(client).UnderstandAsync("人参 检测", CancellationToken.None);

        Assert.Equal("bm25+llm-expansion", result.Mode);
        Assert.Equal("zh", result.DetectedLanguage);
        Assert.Equal(
            new[] { "ginseng", "panax ginseng", "testing", "analysis" },
            result.Keywords.ToArray());
    }

    private static QueryUnderstandingService CreateService(
        FakeDeepSeekClient client,
        int timeoutMs = 1000) =>
        new(
            client,
            OptionsFactory.Create(new DeepSeekOptions
            {
                ApiKey = client.IsConfigured ? "test-key" : "",
                QueryTimeoutMs = timeoutMs,
            }),
            NullLogger<QueryUnderstandingService>.Instance);
}
