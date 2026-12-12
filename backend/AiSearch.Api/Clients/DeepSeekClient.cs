using System.Net;
using System.Net.Http.Headers;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using AiSearch.Api.Options;
using Microsoft.Extensions.Options;

namespace AiSearch.Api.Clients;

/// <summary>
/// Thin HttpClient-based DeepSeek client (the vendor ships no .NET SDK).
/// Thinking is disabled explicitly; a rejected <c>thinking</c> field is retried once without it.
/// </summary>
public sealed class DeepSeekClient : IDeepSeekClient
{
    private const int ErrorBodySnippetLength = 500;

    private readonly HttpClient _httpClient;
    private readonly DeepSeekOptions _options;
    private readonly ILogger<DeepSeekClient> _logger;

    public DeepSeekClient(
        HttpClient httpClient,
        IOptions<DeepSeekOptions> options,
        ILogger<DeepSeekClient> logger)
    {
        _httpClient = httpClient;
        _options = options.Value;
        _logger = logger;
    }

    public bool IsConfigured => _options.IsConfigured;

    public async Task<ChatCompletionResult> CompleteJsonAsync(
        IReadOnlyList<ChatMessage> messages,
        CancellationToken cancellationToken)
    {
        EnsureConfigured();

        using var response = await SendWithThinkingFallbackAsync(
            thinkingDisabled => DeepSeekPayloadBuilder.Build(
                messages,
                _options.Model,
                stream: false,
                jsonMode: true,
                thinkingDisabled),
            stream: false,
            cancellationToken);

        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        try
        {
            using var document = JsonDocument.Parse(body);
            var root = document.RootElement;
            var content = root.GetProperty("choices")[0].GetProperty("message").GetProperty("content").GetString();
            if (string.IsNullOrWhiteSpace(content))
            {
                throw new DeepSeekException("DeepSeek returned an empty JSON completion.");
            }

            var promptTokens = ReadUsage(root, "prompt_tokens");
            var completionTokens = ReadUsage(root, "completion_tokens");
            _logger.LogInformation(
                "DeepSeek JSON completion finished: promptTokens={PromptTokens} completionTokens={CompletionTokens}",
                promptTokens,
                completionTokens);

            return new ChatCompletionResult(content, promptTokens, completionTokens);
        }
        catch (JsonException exception)
        {
            throw new DeepSeekException("DeepSeek returned an unparsable completion.", null, exception);
        }
    }

    public async IAsyncEnumerable<ChatStreamUpdate> StreamAsync(
        IReadOnlyList<ChatMessage> messages,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        EnsureConfigured();

        using var response = await SendWithThinkingFallbackAsync(
            thinkingDisabled => DeepSeekPayloadBuilder.Build(
                messages,
                _options.Model,
                stream: true,
                jsonMode: false,
                thinkingDisabled),
            stream: true,
            cancellationToken);

        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        using var reader = new StreamReader(stream, Encoding.UTF8);

        while (true)
        {
            var line = await reader.ReadLineAsync(cancellationToken);
            if (line is null)
            {
                yield break;
            }

            var parsed = DeepSeekSseParser.ParseLine(line);
            if (parsed.Kind == DeepSeekSseKind.Done)
            {
                yield break;
            }

            if (parsed.Kind == DeepSeekSseKind.Data && parsed.Update is { } update)
            {
                yield return update;
            }
        }
    }

    private async Task<HttpResponseMessage> SendWithThinkingFallbackAsync(
        Func<bool, string> payloadFactory,
        bool stream,
        CancellationToken cancellationToken)
    {
        var response = await PostAsync(payloadFactory(true), stream, cancellationToken);

        if (response.StatusCode == HttpStatusCode.BadRequest)
        {
            var rejectedBody = await ReadBodySnippetAsync(response, cancellationToken);
            response.Dispose();
            _logger.LogWarning(
                "DeepSeek rejected the request with HTTP 400; retrying once without the thinking field. Response: {Response}",
                rejectedBody);
            response = await PostAsync(payloadFactory(false), stream, cancellationToken);
        }

        if (!response.IsSuccessStatusCode)
        {
            var status = (int)response.StatusCode;
            var failureBody = await ReadBodySnippetAsync(response, cancellationToken);
            response.Dispose();
            throw new DeepSeekException(
                $"DeepSeek request failed with HTTP {status}: {failureBody}",
                status);
        }

        return response;
    }

    private async Task<HttpResponseMessage> PostAsync(
        string payload,
        bool stream,
        CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, BuildEndpointUri());
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _options.ApiKey);
        request.Content = new StringContent(payload, Encoding.UTF8, "application/json");

        var completionOption = stream
            ? HttpCompletionOption.ResponseHeadersRead
            : HttpCompletionOption.ResponseContentRead;

        return await _httpClient.SendAsync(request, completionOption, cancellationToken);
    }

    private Uri BuildEndpointUri()
    {
        var baseUrl = string.IsNullOrWhiteSpace(_options.BaseUrl)
            ? "https://api.deepseek.com"
            : _options.BaseUrl.TrimEnd('/');
        return new Uri($"{baseUrl}/chat/completions");
    }

    private void EnsureConfigured()
    {
        if (!_options.IsConfigured)
        {
            throw new DeepSeekException("DeepSeek API key is not configured.");
        }
    }

    private static int ReadUsage(JsonElement root, string propertyName) =>
        root.TryGetProperty("usage", out var usage) &&
        usage.ValueKind == JsonValueKind.Object &&
        usage.TryGetProperty(propertyName, out var value) &&
        value.TryGetInt32(out var parsed)
            ? parsed
            : 0;

    private static async Task<string> ReadBodySnippetAsync(
        HttpResponseMessage response,
        CancellationToken cancellationToken)
    {
        try
        {
            var body = await response.Content.ReadAsStringAsync(cancellationToken);
            return body.Length <= ErrorBodySnippetLength ? body : body[..ErrorBodySnippetLength];
        }
        catch (HttpRequestException)
        {
            return "";
        }
        catch (IOException)
        {
            return "";
        }
    }
}
