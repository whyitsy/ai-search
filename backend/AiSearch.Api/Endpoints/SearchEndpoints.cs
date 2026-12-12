using AiSearch.Api.Models;
using AiSearch.Api.Services;

namespace AiSearch.Api.Endpoints;

public static class SearchEndpoints
{
    public static IEndpointRouteBuilder MapSearchEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/search", async (
            HttpRequest request,
            SearchOrchestrator orchestrator,
            CancellationToken cancellationToken) =>
        {
            if (!SearchQueryParser.TryParse(request.Query, out var input, out var error))
            {
                return Results.BadRequest(error);
            }

            var response = await orchestrator.SearchAsync(input!, cancellationToken);
            return Results.Ok(response);
        });

        app.MapGet("/api/search/suggest", async (
            string? q,
            ElasticSearchService elastic,
            ILoggerFactory loggerFactory,
            CancellationToken cancellationToken) =>
        {
            if (string.IsNullOrWhiteSpace(q))
            {
                return Results.Ok(new SuggestResponse([]));
            }

            try
            {
                var items = await elastic.SuggestAsync(q.Trim(), cancellationToken);
                return Results.Ok(new SuggestResponse(items));
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception exception)
            {
                loggerFactory
                    .CreateLogger("AiSearch.Api.Suggest")
                    .LogWarning(exception, "Suggest failed for q={Query}", q);
                return Results.Ok(new SuggestResponse([]));
            }
        });

        return app;
    }
}
