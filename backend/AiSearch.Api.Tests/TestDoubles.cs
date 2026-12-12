using System.Runtime.CompilerServices;
using AiSearch.Api.Clients;

namespace AiSearch.Api.Tests;

internal sealed class FakeDeepSeekClient : IDeepSeekClient
{
    public bool IsConfigured { get; init; } = true;

    public int CompletionCalls { get; private set; }

    public Func<CancellationToken, Task<ChatCompletionResult>> CompletionHandler { get; init; } =
        _ => Task.FromResult(new ChatCompletionResult("{}", 0, 0));

    public Task<ChatCompletionResult> CompleteJsonAsync(
        IReadOnlyList<ChatMessage> messages,
        CancellationToken cancellationToken)
    {
        CompletionCalls++;
        return CompletionHandler(cancellationToken);
    }

    public async IAsyncEnumerable<ChatStreamUpdate> StreamAsync(
        IReadOnlyList<ChatMessage> messages,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        await Task.CompletedTask;
        yield break;
    }
}
