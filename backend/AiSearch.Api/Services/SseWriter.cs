using System.Text.Json;

namespace AiSearch.Api.Services;

/// <summary>Writes <c>text/event-stream</c> events in the shape the frontend contract expects.</summary>
public static class SseWriter
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public static void PrepareResponse(HttpResponse response)
    {
        response.ContentType = "text/event-stream; charset=utf-8";
        response.Headers["Cache-Control"] = "no-cache";
        response.Headers["X-Accel-Buffering"] = "no";
    }

    public static Task WriteEventAsync(
        HttpResponse response,
        string eventName,
        object data,
        CancellationToken cancellationToken) =>
        WriteRawAsync(
            response,
            $"event: {eventName}\ndata: {JsonSerializer.Serialize(data, JsonOptions)}\n\n",
            cancellationToken);

    private static async Task WriteRawAsync(
        HttpResponse response,
        string payload,
        CancellationToken cancellationToken)
    {
        await response.WriteAsync(payload, cancellationToken);
        await response.Body.FlushAsync(cancellationToken);
    }
}
