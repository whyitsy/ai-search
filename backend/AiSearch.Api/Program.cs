using System.Text.Json;
using AiSearch.Api.Clients;
using AiSearch.Api.Endpoints;
using AiSearch.Api.Middleware;
using AiSearch.Api.Options;
using AiSearch.Api.Services;
using Elasticsearch.Net;
using Microsoft.Extensions.Options;

var builder = WebApplication.CreateBuilder(args);

builder.Services.Configure<ElasticOptions>(
    builder.Configuration.GetSection(ElasticOptions.SectionName));
builder.Services.Configure<DeepSeekOptions>(
    builder.Configuration.GetSection(DeepSeekOptions.SectionName));

builder.Services.AddMemoryCache();
builder.Services.AddSingleton<IElasticLowLevelClient>(services =>
    ElasticClientFactory.Create(services.GetRequiredService<IOptions<ElasticOptions>>().Value));
builder.Services.AddHttpClient<IDeepSeekClient, DeepSeekClient>((_, httpClient) =>
{
    // Streaming responses are bounded by our own 30s/first-byte budgets, not by HttpClient.
    httpClient.Timeout = Timeout.InfiniteTimeSpan;
});

builder.Services.AddSingleton<ElasticSearchService>();
builder.Services.AddSingleton<SearchResultCache>();
builder.Services.AddScoped<QueryUnderstandingService>();
builder.Services.AddScoped<SearchOrchestrator>();
builder.Services.AddScoped<AiAnswerService>();

builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
});

var corsOptions = builder.Configuration
    .GetSection(CorsOptions.SectionName)
    .Get<CorsOptions>() ?? new CorsOptions();
var allowedOrigins = corsOptions.ResolveOrigins();
builder.Services.AddCors(options =>
    options.AddDefaultPolicy(policy =>
        policy.WithOrigins(allowedOrigins).AllowAnyHeader().AllowAnyMethod()));

var app = builder.Build();

app.UseMiddleware<ErrorHandlingMiddleware>();
app.UseCors();

app.MapHealthEndpoints();
app.MapSearchEndpoints();
app.MapAiEndpoints();

app.Run();

public partial class Program
{
}
