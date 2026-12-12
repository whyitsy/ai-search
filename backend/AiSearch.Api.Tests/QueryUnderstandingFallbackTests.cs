using AiSearch.Api.Clients;
using AiSearch.Api.Options;
using AiSearch.Api.Services;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using OptionsFactory = Microsoft.Extensions.Options.Options;

namespace AiSearch.Api.Tests;

public sealed class QueryUnderstandingFallbackTests
{
    [Fact]
    public async Task MissingApiKey_UsesOriginalWordsWithoutCallingTheModel()
    {
        var client = new FakeDeepSeekClient { IsConfigured = false };

        var result = await CreateService(client).UnderstandAsync("人参 检测", CancellationToken.None);

        Assert.Equal("zh", result.DetectedLanguage);
        Assert.Equal(new[] { "人参", "检测" }, result.Core.ToArray());
        Assert.Empty(result.Expansions);
        Assert.Equal(result.Core, result.Keywords.ToArray());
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

        Assert.Equal("en", result.DetectedLanguage);
        Assert.Equal(new[] { "ginseng", "testing" }, result.Core.ToArray());
        Assert.Empty(result.Expansions);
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

        Assert.Equal(new[] { "人参", "检测" }, result.Core.ToArray());
        Assert.Empty(result.Expansions);
    }

    [Fact]
    public async Task UnparsableResponse_FallsBackToOriginalQuery()
    {
        var client = new FakeDeepSeekClient
        {
            CompletionHandler = _ => Task.FromResult(new ChatCompletionResult("sorry, no json here", 0, 0)),
        };

        var result = await CreateService(client).UnderstandAsync("人参 检测", CancellationToken.None);

        Assert.Equal(new[] { "人参", "检测" }, result.Core.ToArray());
        Assert.Empty(result.Expansions);
    }

    [Fact]
    public async Task ValidStructuredRewrite_IsReturnedWithCoreAndExpansions()
    {
        var client = new FakeDeepSeekClient
        {
            CompletionHandler = _ => Task.FromResult(new ChatCompletionResult(
                """{"language":"zh","core":["ginseng"],"expansions":["panax ginseng","asian ginseng"]}""",
                12,
                8)),
        };

        var result = await CreateService(client).UnderstandAsync("人参 检测", CancellationToken.None);

        Assert.Equal("zh", result.DetectedLanguage);
        Assert.Equal(new[] { "ginseng" }, result.Core.ToArray());
        Assert.Equal(new[] { "panax ginseng", "asian ginseng" }, result.Expansions.ToArray());
        Assert.Equal(new[] { "ginseng", "panax ginseng", "asian ginseng" }, result.Keywords.ToArray());
    }

    [Fact]
    public async Task SameNormalizedQuery_IsServedFromCacheAndCallsTheModelOnce()
    {
        var client = new FakeDeepSeekClient
        {
            CompletionHandler = _ => Task.FromResult(new ChatCompletionResult(
                """{"language":"en","core":["ginseng"],"expansions":["panax ginseng"]}""",
                1,
                1)),
        };
        var service = CreateService(client, cache: new MemoryCache(new MemoryCacheOptions()));

        var first = await service.UnderstandAsync("ginseng", CancellationToken.None);
        var second = await service.UnderstandAsync("  Ginseng  ", CancellationToken.None);

        Assert.Equal(1, client.CompletionCalls);
        Assert.Equal(first.Core, second.Core);
        Assert.Equal(first.Expansions, second.Expansions);
    }

    [Fact]
    public async Task FailureFallback_IsNotCached()
    {
        var attempts = 0;
        var client = new FakeDeepSeekClient
        {
            CompletionHandler = _ =>
            {
                if (Interlocked.Increment(ref attempts) == 1)
                {
                    throw new HttpRequestException("temporary failure");
                }

                return Task.FromResult(new ChatCompletionResult(
                    """{"language":"en","core":["ginseng"],"expansions":["panax ginseng"]}""",
                    1,
                    1));
            },
        };
        var service = CreateService(client, cache: new MemoryCache(new MemoryCacheOptions()));

        var first = await service.UnderstandAsync("ginseng", CancellationToken.None);
        var second = await service.UnderstandAsync("ginseng", CancellationToken.None);

        Assert.Empty(first.Expansions);
        Assert.Equal(new[] { "panax ginseng" }, second.Expansions.ToArray());
        Assert.Equal(2, client.CompletionCalls);
    }

    private static QueryUnderstandingService CreateService(
        FakeDeepSeekClient client,
        int timeoutMs = 1000,
        IMemoryCache? cache = null) =>
        new(
            client,
            cache ?? new MemoryCache(new MemoryCacheOptions()),
            OptionsFactory.Create(new DeepSeekOptions
            {
                ApiKey = client.IsConfigured ? "test-key" : "",
                QueryTimeoutMs = timeoutMs,
            }),
            NullLogger<QueryUnderstandingService>.Instance);
}
