using AiSearch.Api.Models;
using AiSearch.Api.Services;

namespace AiSearch.Api.Endpoints;

public static class HealthEndpoints
{
    public static IEndpointRouteBuilder MapHealthEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/health", async (ElasticSearchService elastic, CancellationToken cancellationToken) =>
        {
            var elasticStatus = await elastic.ProbeAsync(cancellationToken) ? "green" : "unknown";
            return Results.Ok(new HealthResponse("ok", ApiInfo.Version, elasticStatus));
        });

        return app;
    }
}
