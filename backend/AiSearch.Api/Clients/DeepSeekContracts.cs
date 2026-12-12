namespace AiSearch.Api.Clients;

public sealed record ChatMessage(string Role, string Content);

public sealed record ChatCompletionResult(string Content, int PromptTokens, int CompletionTokens);

public sealed record ChatStreamUpdate(string? Text, int? PromptTokens, int? CompletionTokens);

public interface IDeepSeekClient
{
    bool IsConfigured { get; }

    Task<ChatCompletionResult> CompleteJsonAsync(
        IReadOnlyList<ChatMessage> messages,
        CancellationToken cancellationToken);

    IAsyncEnumerable<ChatStreamUpdate> StreamAsync(
        IReadOnlyList<ChatMessage> messages,
        CancellationToken cancellationToken);
}

public sealed class DeepSeekException : Exception
{
    public DeepSeekException(string message, int? statusCode = null, Exception? innerException = null)
        : base(message, innerException)
    {
        StatusCode = statusCode;
    }

    public int? StatusCode { get; }
}
