using AiSearch.Api.Services;

namespace AiSearch.Api.Tests;

public sealed class CitationParserTests
{
    [Fact]
    public void Extract_ReturnsDistinctNumbersInAppearanceOrder()
    {
        var result = CitationParser.Extract("首先 [2]，然后 [1]，再重复 [2]，最后 [5]。");

        Assert.Equal([2, 1, 5], result.ToArray());
    }

    [Fact]
    public void ExtractValid_DropsNumbersOutsideTheCitationRange()
    {
        var result = CitationParser.ExtractValid("[1] [8] [9] [0] [12]", citationCount: 8);

        Assert.Equal([1, 8], result.ToArray());
    }

    [Fact]
    public void Extract_IgnoresMalformedMarkersAndEmptyInput()
    {
        Assert.Empty(CitationParser.Extract("no citations [abc] [12x] []"));
        Assert.Empty(CitationParser.Extract(""));
        Assert.Empty(CitationParser.Extract(null));
    }
}
