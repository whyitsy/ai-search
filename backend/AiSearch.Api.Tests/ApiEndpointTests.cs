using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;

namespace AiSearch.Api.Tests;

public sealed class ApiEndpointTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;

    public ApiEndpointTests(WebApplicationFactory<Program> factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Health_ReturnsOkAndUnknownElastic_WhenElasticIsNotConfigured()
    {
        using var client = _factory.CreateClient();
        using var response = await client.GetAsync("/api/health");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var root = document.RootElement;
        Assert.Equal("ok", root.GetProperty("status").GetString());
        Assert.Equal("0.1.0", root.GetProperty("version").GetString());
        Assert.Equal("unknown", root.GetProperty("es").GetString());
    }

    [Fact]
    public async Task Search_WithoutQuery_ReturnsInvalidQueryError()
    {
        using var client = _factory.CreateClient();
        using var response = await client.GetAsync("/api/search");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("invalid_query", document.RootElement.GetProperty("code").GetString());
    }

    [Fact]
    public async Task Search_WhenElasticsearchIsUnavailable_Returns503EsUnavailable()
    {
        using var factory = _factory.WithWebHostBuilder(builder =>
            builder.ConfigureAppConfiguration((_, configuration) =>
                configuration.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["DeepSeek:ApiKey"] = "",
                    ["Elastic:Url"] = "",
                    ["Elastic:Index"] = "",
                })));
        using var client = factory.CreateClient();
        using var response = await client.GetAsync("/api/search?q=ginseng");

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);

        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("es_unavailable", document.RootElement.GetProperty("code").GetString());
    }

    [Fact]
    public async Task Search_WithUnknownMode_ReturnsInvalidModeError()
    {
        using var client = _factory.CreateClient();
        using var response = await client.GetAsync("/api/search?q=ginseng&mode=turbo");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("invalid_mode", document.RootElement.GetProperty("code").GetString());
    }

    [Fact]
    public async Task Followup_WithFourRounds_ReturnsTooManyTurns()
    {
        using var client = _factory.CreateClient();
        var payload = new
        {
            searchId = "missing",
            question = "还有吗？",
            history = BuildHistory(assistantTurns: 3),
        };

        using var response = await client.PostAsJsonAsync("/api/ai/followup", payload);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("too_many_turns", document.RootElement.GetProperty("code").GetString());
    }

    [Fact]
    public async Task Followup_WithThreeRounds_PassesTurnCheckAndReportsUnknownSearch()
    {
        using var client = _factory.CreateClient();
        var payload = new
        {
            searchId = "missing",
            question = "还有吗？",
            history = BuildHistory(assistantTurns: 2),
        };

        using var response = await client.PostAsJsonAsync("/api/ai/followup", payload);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);

        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("search_not_found", document.RootElement.GetProperty("code").GetString());
    }

    [Fact]
    public async Task Overview_WithUnknownSearchId_ReturnsNotFound()
    {
        using var client = _factory.CreateClient();
        using var response = await client.GetAsync("/api/ai/overview?searchId=missing");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    private static object[] BuildHistory(int assistantTurns)
    {
        var messages = new List<object>();
        for (var index = 0; index < assistantTurns; index++)
        {
            messages.Add(new { role = "user", content = $"question {index}" });
            messages.Add(new { role = "assistant", content = $"answer {index}" });
        }

        return messages.ToArray();
    }
}
