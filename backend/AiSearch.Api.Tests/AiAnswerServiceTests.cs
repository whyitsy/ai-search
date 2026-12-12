using System.Runtime.CompilerServices;
using System.Text;
using AiSearch.Api.Clients;
using AiSearch.Api.Models;
using AiSearch.Api.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;

namespace AiSearch.Api.Tests;

public sealed class AiAnswerServiceTests
{
    private static readonly CachedSearchResult Entry = new(
        "search-1",
        "人参 检测",
        [new CachedHit("p1", "Panax Ginseng", "https://example.test/p1", "SHB-001", "Ginseng root for testing.")],
        [new CitationDto(1, "p1", "Panax Ginseng", "https://example.test/p1")]);

    [Fact]
    public async Task Overview_EmitsMetaDeltasAndDone()
    {
        var client = new ScriptedClient(
            [new ChatStreamUpdate("人参", null, null), new ChatStreamUpdate("可用于检测 [1]", 10, 2)]);
        var context = new DefaultHttpContext();
        context.Response.Body = new MemoryStream();
        var service = new AiAnswerService(client, NullLogger<AiAnswerService>.Instance);

        await service.StreamOverviewAsync(Entry, context.Response, CancellationToken.None);

        var sse = ReadResponseBody(context);
        Assert.Equal("text/event-stream; charset=utf-8", context.Response.ContentType);
        Assert.Contains("event: meta", sse);
        Assert.Contains("\"n\":1", sse);
        Assert.Equal(2, CountOccurrences(sse, "event: delta"));
        Assert.Contains("event: done", sse);
        Assert.Contains("\"fallback\":false", sse);
        Assert.Contains("\"completion\":2", sse);
    }

    [Fact]
    public async Task Overview_WhenModelFails_EmitsErrorThenDoneFallback()
    {
        var client = new ScriptedClient([], new HttpRequestException("boom"));
        var context = new DefaultHttpContext();
        context.Response.Body = new MemoryStream();
        var service = new AiAnswerService(client, NullLogger<AiAnswerService>.Instance);

        await service.StreamOverviewAsync(Entry, context.Response, CancellationToken.None);

        var sse = ReadResponseBody(context);
        Assert.Contains("event: error", sse);
        Assert.Contains("event: done", sse);
        Assert.Contains("\"fallback\":true", sse);
        Assert.DoesNotContain("\"fallback\":false", sse);
        Assert.DoesNotContain("event: delta", sse);
    }

    [Fact]
    public async Task Overview_WhenApiKeyMissing_EmitsFallbackWithoutCallingTheModel()
    {
        var client = new ScriptedClient([], configured: false);
        var context = new DefaultHttpContext();
        context.Response.Body = new MemoryStream();
        var service = new AiAnswerService(client, NullLogger<AiAnswerService>.Instance);

        await service.StreamOverviewAsync(Entry, context.Response, CancellationToken.None);

        var sse = ReadResponseBody(context);
        Assert.Contains("event: meta", sse);
        Assert.Contains("\"code\":\"ai_unavailable\"", sse);
        Assert.Contains("\"fallback\":true", sse);
        Assert.Equal(0, client.StreamCalls);
    }

    private static string ReadResponseBody(DefaultHttpContext context)
    {
        context.Response.Body.Position = 0;
        using var reader = new StreamReader(
            context.Response.Body,
            Encoding.UTF8,
            detectEncodingFromByteOrderMarks: false,
            leaveOpen: true);
        return reader.ReadToEnd();
    }

    private static int CountOccurrences(string haystack, string needle)
    {
        var count = 0;
        var index = 0;
        while ((index = haystack.IndexOf(needle, index, StringComparison.Ordinal)) >= 0)
        {
            count++;
            index += needle.Length;
        }

        return count;
    }

    private sealed class ScriptedClient : IDeepSeekClient
    {
        private readonly IReadOnlyList<ChatStreamUpdate> _updates;
        private readonly Exception? _failure;

        public ScriptedClient(
            IReadOnlyList<ChatStreamUpdate> updates,
            Exception? failure = null,
            bool configured = true)
        {
            _updates = updates;
            _failure = failure;
            IsConfigured = configured;
        }

        public bool IsConfigured { get; }

        public int StreamCalls { get; private set; }

        public Task<ChatCompletionResult> CompleteJsonAsync(
            IReadOnlyList<ChatMessage> messages,
            CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public async IAsyncEnumerable<ChatStreamUpdate> StreamAsync(
            IReadOnlyList<ChatMessage> messages,
            [EnumeratorCancellation] CancellationToken cancellationToken)
        {
            StreamCalls++;
            await Task.CompletedTask;

            if (_failure is not null)
            {
                throw _failure;
            }

            foreach (var update in _updates)
            {
                cancellationToken.ThrowIfCancellationRequested();
                yield return update;
            }
        }
    }
}
