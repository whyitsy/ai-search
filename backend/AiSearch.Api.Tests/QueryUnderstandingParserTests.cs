using AiSearch.Api.Services;

namespace AiSearch.Api.Tests;

public sealed class QueryUnderstandingParserTests
{
    [Fact]
    public void Parse_DropsGenericExpansions_ButKeepsSynonymsAndPlantPartPhrase()
    {
        const string content = """
            {"language":"en","core":["ginseng"],"expansions":["panax ginseng","asian ginseng","ginseng root","ginseng extract","testing","root","analysis"]}
            """;

        var result = QueryUnderstandingParser.Parse(content, "ginseng");

        Assert.NotNull(result);
        Assert.Equal(new[] { "ginseng" }, result.Core.ToArray());
        Assert.Equal(
            new[] { "panax ginseng", "asian ginseng", "ginseng root" },
            result.Expansions.ToArray());
    }

    [Fact]
    public void Parse_KeepsGenericWord_WhenTheUserTypedItToo()
    {
        const string content = """
            {"language":"en","core":["ginseng","testing"],"expansions":["ginseng testing"]}
            """;

        var result = QueryUnderstandingParser.Parse(content, "ginseng testing");

        Assert.NotNull(result);
        Assert.Equal(new[] { "ginseng", "testing" }, result.Core.ToArray());
        Assert.Equal(new[] { "ginseng testing" }, result.Expansions.ToArray());
    }

    [Fact]
    public void Parse_DoesNotFilterCore_SoChineseIntentKeepsItsEnglishWord()
    {
        const string content = """
            {"language":"zh","core":["ginseng","testing"],"expansions":["ginseng testing","panax ginseng"]}
            """;

        var result = QueryUnderstandingParser.Parse(content, "人参 检测");

        Assert.NotNull(result);
        Assert.Equal(new[] { "ginseng", "testing" }, result.Core.ToArray());
        Assert.Equal(new[] { "panax ginseng" }, result.Expansions.ToArray());
    }

    [Fact]
    public void Parse_ReturnsNull_WhenCoreIsEmpty()
    {
        const string content = """
            {"language":"en","core":[],"expansions":["panax ginseng"]}
            """;

        Assert.Null(QueryUnderstandingParser.Parse(content, "人参"));
    }

    [Fact]
    public void Parse_NormalizesLanguageAndDeduplicatesTerms()
    {
        const string content = """
            {"language":"fr","core":["Ginseng","ginseng"],"expansions":["Panax ginseng","panax ginseng"]}
            """;

        var result = QueryUnderstandingParser.Parse(content, "ginseng");

        Assert.NotNull(result);
        Assert.Equal("en", result.DetectedLanguage);
        Assert.Equal(new[] { "Ginseng" }, result.Core.ToArray());
        Assert.Equal(new[] { "Panax ginseng" }, result.Expansions.ToArray());
    }

    [Fact]
    public void Parse_AcceptsLegacyKeywordsShapeAsCore()
    {
        const string content = """
            {"language":"zh","keywords":["ginseng","panax ginseng"]}
            """;

        var result = QueryUnderstandingParser.Parse(content, "人参");

        Assert.NotNull(result);
        Assert.Equal(new[] { "ginseng", "panax ginseng" }, result.Core.ToArray());
    }
}
