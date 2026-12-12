using AiSearch.Api.Options;
using Elasticsearch.Net;

namespace AiSearch.Api.Clients;

public static class ElasticClientFactory
{
    private static readonly Uri FallbackUri = new("http://127.0.0.1:9200");

    /// <summary>Builds a low-level client so the DSL stays hand-written and unit-testable.</summary>
    public static IElasticLowLevelClient Create(ElasticOptions options)
    {
        var uri = Uri.TryCreate(options.Url?.Trim(), UriKind.Absolute, out var parsed)
            ? parsed
            : FallbackUri;

        var configuration = new ConnectionConfiguration(uri)
            .RequestTimeout(TimeSpan.FromSeconds(10))
            .MaximumRetries(0)
            .EnableHttpCompression();

        if (!string.IsNullOrWhiteSpace(options.Username))
        {
            configuration = configuration.BasicAuthentication(options.Username, options.Password);
        }

        return new ElasticLowLevelClient(configuration);
    }
}
