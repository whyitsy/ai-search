using System.Diagnostics;
using System.Text;
using AiSearch.Api.Clients;
using AiSearch.Api.Models;

namespace AiSearch.Api.Services;

/// <summary>
/// Streams overview and follow-up answers over SSE. A failed or timed-out model call
/// always emits <c>error</c> followed by <c>done{fallback:true}</c>, never a broken stream.
/// </summary>
public sealed class AiAnswerService
{
    private static readonly TimeSpan FirstByteTimeout = TimeSpan.FromSeconds(8);
    private static readonly TimeSpan TotalTimeout = TimeSpan.FromSeconds(30);

    private readonly IDeepSeekClient _client;
    private readonly ILogger<AiAnswerService> _logger;

    public AiAnswerService(IDeepSeekClient client, ILogger<AiAnswerService> logger)
    {
        _client = client;
        _logger = logger;
    }

    public async Task StreamOverviewAsync(
        CachedSearchResult entry,
        HttpResponse response,
        CancellationToken requestAborted)
    {
        SseWriter.PrepareResponse(response);
        await SseWriter.WriteEventAsync(response, "meta", new MetaEventDto(entry.Citations), requestAborted);

        if (!_client.IsConfigured)
        {
            _logger.LogWarning(
                "DeepSeek is not configured; overview falls back. searchId={SearchId}",
                entry.SearchId);
            await WriteFallbackAsync(
                response,
                "ai_unavailable",
                "AI 概述暂不可用（未配置 DeepSeek API Key）",
                requestAborted);
            return;
        }

        await StreamAnswerAsync(
            response,
            PromptBuilder.OverviewMessages(entry),
            entry.Citations.Count,
            "overview",
            requestAborted);
    }

    public async Task StreamFollowupAsync(
        CachedSearchResult entry,
        string question,
        IReadOnlyList<HistoryMessageDto>? history,
        HttpResponse response,
        CancellationToken requestAborted)
    {
        SseWriter.PrepareResponse(response);
        await SseWriter.WriteEventAsync(response, "meta", new MetaEventDto(entry.Citations), requestAborted);

        if (!_client.IsConfigured)
        {
            _logger.LogWarning(
                "DeepSeek is not configured; follow-up falls back. searchId={SearchId}",
                entry.SearchId);
            await WriteFallbackAsync(
                response,
                "ai_unavailable",
                "AI 追问暂不可用（未配置 DeepSeek API Key）",
                requestAborted);
            return;
        }

        await StreamAnswerAsync(
            response,
            PromptBuilder.FollowupMessages(entry, question, history),
            entry.Citations.Count,
            "followup",
            requestAborted);
    }

    private async Task StreamAnswerAsync(
        HttpResponse response,
        IReadOnlyList<ChatMessage> messages,
        int citationCount,
        string kind,
        CancellationToken requestAborted)
    {
        using var totalTimeout = CancellationTokenSource.CreateLinkedTokenSource(requestAborted);
        totalTimeout.CancelAfter(TotalTimeout);

        var answer = new StringBuilder();
        var usage = new UsageDto(0, 0);
        var stopwatch = Stopwatch.StartNew();
        long firstTokenMs = 0;
        var hasContent = false;

        try
        {
            await using var enumerator = _client
                .StreamAsync(messages, totalTimeout.Token)
                .GetAsyncEnumerator(totalTimeout.Token);

            while (true)
            {
                bool hasNext;
                if (hasContent)
                {
                    hasNext = await enumerator.MoveNextAsync();
                }
                else
                {
                    // Until the first token arrives, every read shares the 8s first-byte budget.
                    hasNext = await enumerator.MoveNextAsync().AsTask()
                        .WaitAsync(FirstByteTimeout, totalTimeout.Token);
                }

                if (!hasNext)
                {
                    break;
                }

                var update = enumerator.Current;
                if (update.PromptTokens is { } promptTokens &&
                    update.CompletionTokens is { } completionTokens)
                {
                    usage = new UsageDto(promptTokens, completionTokens);
                }

                if (string.IsNullOrEmpty(update.Text))
                {
                    continue;
                }

                if (!hasContent)
                {
                    hasContent = true;
                    firstTokenMs = stopwatch.ElapsedMilliseconds;
                }

                answer.Append(update.Text);
                await SseWriter.WriteEventAsync(
                    response,
                    "delta",
                    new DeltaEventDto(update.Text),
                    requestAborted);
            }

            if (!hasContent)
            {
                throw new DeepSeekException("DeepSeek stream returned no content.");
            }

            var citations = CitationParser.ExtractValid(answer.ToString(), citationCount);
            _logger.LogInformation(
                "AI {Kind} completed: firstTokenMs={FirstTokenMs} totalMs={TotalMs} promptTokens={PromptTokens} completionTokens={CompletionTokens} citations={Citations}",
                kind,
                firstTokenMs,
                stopwatch.ElapsedMilliseconds,
                usage.Prompt,
                usage.Completion,
                string.Join(',', citations));

            await SseWriter.WriteEventAsync(
                response,
                "done",
                new DoneEventDto(usage, false),
                requestAborted);
        }
        catch (OperationCanceledException) when (requestAborted.IsCancellationRequested)
        {
            _logger.LogInformation("AI {Kind} aborted by client", kind);
        }
        catch (TimeoutException)
        {
            totalTimeout.Cancel();
            _logger.LogWarning(
                "AI {Kind} first-byte timeout after {Seconds}s",
                kind,
                FirstByteTimeout.TotalSeconds);
            await WriteFallbackAsync(response, "ai_timeout", "AI 首字节超时", requestAborted);
        }
        catch (OperationCanceledException) when (totalTimeout.IsCancellationRequested)
        {
            _logger.LogWarning(
                "AI {Kind} exceeded the {Seconds}s total timeout",
                kind,
                TotalTimeout.TotalSeconds);
            await WriteFallbackAsync(response, "ai_timeout", "AI 回答超时", requestAborted);
        }
        catch (Exception exception)
        {
            _logger.LogWarning(exception, "AI {Kind} failed", kind);
            await WriteFallbackAsync(response, "ai_error", "AI 概述暂不可用", requestAborted);
        }
    }

    private static async Task WriteFallbackAsync(
        HttpResponse response,
        string code,
        string message,
        CancellationToken cancellationToken)
    {
        try
        {
            await SseWriter.WriteEventAsync(
                response,
                "error",
                new ErrorEventDto(code, message),
                cancellationToken);
            await SseWriter.WriteEventAsync(
                response,
                "done",
                new DoneEventDto(new UsageDto(0, 0), true),
                cancellationToken);
        }
        catch (OperationCanceledException)
        {
            // Client disconnected; nothing left to tell it.
        }
        catch (IOException)
        {
            // Same as above, transport already gone.
        }
        catch (ObjectDisposedException)
        {
            // Response aborted while writing the fallback.
        }
    }
}
