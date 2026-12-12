using System.Text.Json;
using AiSearch.Api.Models;

namespace AiSearch.Api.Tests;

public sealed class ApiContractTests
{
    [Fact]
    public void QueryInfo_SerializesCoreExpansionsModeAndKeywords()
    {
        var query = new QueryInfoDto(
            "人参 检测",
            "zh",
            ["ginseng", "testing", "panax ginseng"],
            ["ginseng", "testing"],
            ["panax ginseng"],
            SearchModes.Balanced);

        using var document = JsonDocument.Parse(
            JsonSerializer.Serialize(query, new JsonSerializerOptions(JsonSerializerDefaults.Web)));
        var root = document.RootElement;

        Assert.Equal("人参 检测", root.GetProperty("original").GetString());
        Assert.Equal("zh", root.GetProperty("detectedLanguage").GetString());
        Assert.Equal("balanced", root.GetProperty("mode").GetString());
        Assert.Equal(
            ["ginseng", "testing"],
            root.GetProperty("core").EnumerateArray().Select(value => value.GetString()!).ToArray());
        Assert.Equal(
            ["panax ginseng"],
            root.GetProperty("expansions").EnumerateArray().Select(value => value.GetString()!).ToArray());
        Assert.Equal(
            ["ginseng", "testing", "panax ginseng"],
            root.GetProperty("keywords").EnumerateArray().Select(value => value.GetString()!).ToArray());
    }
}
