using AiSearch.Api.Exceptions;
using AiSearch.Api.Models;
using AiSearch.Api.Services;

namespace AiSearch.Api.Endpoints;

public static class AiEndpoints
{
    public static IEndpointRouteBuilder MapAiEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/ai/overview", async (
            string? searchId,
            SearchResultCache cache,
            AiAnswerService ai,
            HttpContext httpContext) =>
        {
            if (!cache.TryGet(searchId, out var entry))
            {
                throw new ApiException(404, "search_not_found", "searchId 不存在或已过期");
            }

            await ai.StreamOverviewAsync(entry!, httpContext.Response, httpContext.RequestAborted);
            return Results.Empty;
        });

        app.MapPost("/api/ai/followup", async (
            FollowupRequest? body,
            SearchResultCache cache,
            AiAnswerService ai,
            HttpContext httpContext) =>
        {
            if (body is null || string.IsNullOrWhiteSpace(body.SearchId))
            {
                throw new ApiException(400, "invalid_request", "searchId 不能为空");
            }

            if (string.IsNullOrWhiteSpace(body.Question))
            {
                throw new ApiException(400, "invalid_question", "question 不能为空");
            }

            if (FollowupPolicy.ExceedsTurnLimit(body.History))
            {
                throw new ApiException(400, "too_many_turns", "最多支持 3 轮追问");
            }

            if (!cache.TryGet(body.SearchId, out var entry))
            {
                throw new ApiException(404, "search_not_found", "searchId 不存在或已过期");
            }

            await ai.StreamFollowupAsync(
                entry!,
                body.Question!.Trim(),
                body.History,
                httpContext.Response,
                httpContext.RequestAborted);
            return Results.Empty;
        });

        return app;
    }
}
