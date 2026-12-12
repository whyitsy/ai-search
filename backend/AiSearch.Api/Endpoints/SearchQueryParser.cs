using AiSearch.Api.Models;

namespace AiSearch.Api.Endpoints;

public static class SearchQueryParser
{
    public const int DefaultSize = 10;
    public const int MaxSize = 50;
    public const int MaxQueryLength = 200;

    public static bool TryParse(
        IQueryCollection query,
        out SearchRequestInput? input,
        out ErrorResponse? error)
    {
        input = null;
        error = null;

        var q = query["q"].ToString().Trim();
        if (q.Length == 0)
        {
            error = new ErrorResponse("invalid_query", "查询参数 q 不能为空");
            return false;
        }

        if (q.Length > MaxQueryLength)
        {
            error = new ErrorResponse("invalid_query", $"查询参数 q 长度不能超过 {MaxQueryLength}");
            return false;
        }

        var page = ParseInt(query["page"], 1);
        if (page < 1)
        {
            page = 1;
        }

        if (!SearchModes.TryNormalize(query["mode"].ToString(), out var mode))
        {
            error = new ErrorResponse("invalid_mode", "mode 仅支持 strict、balanced、broad");
            return false;
        }

        var size = Math.Clamp(ParseInt(query["size"], DefaultSize), 1, MaxSize);
        input = new SearchRequestInput(
            q,
            page,
            size,
            mode,
            ParseList(query["content_type"]),
            ParseList(query["product_category"]),
            ParseList(query["detail_category"]),
            ParseList(query["characteristic"]));
        return true;
    }

    private static int ParseInt(string? raw, int fallback) =>
        int.TryParse(raw, out var value) ? value : fallback;

    private static IReadOnlyList<string> ParseList(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return [];
        }

        return raw
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Distinct(StringComparer.Ordinal)
            .ToArray();
    }
}
