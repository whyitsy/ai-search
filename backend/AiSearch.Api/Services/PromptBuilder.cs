using System.Text;
using AiSearch.Api.Clients;
using AiSearch.Api.Models;

namespace AiSearch.Api.Services;

/// <summary>All model prompts in one place so wording can be reviewed and tested for contract compliance.</summary>
public static class PromptBuilder
{
    private const int ContextHits = 8;
    private const int BodyExcerptLength = 500;
    private const int HistoryMessageLimit = 6;
    private const int HistoryContentLength = 2000;

    private const string QueryUnderstandingSystemPrompt = """
        You rewrite user search queries for an English-only product index of botanical/herbal products, extracts and testing services.
        The user may type Chinese or English. Return ONLY a JSON object (no markdown fences, no comments) shaped exactly like:
        {"language":"zh","keywords":["ginseng","panax ginseng","testing","analysis"]}
        Rules:
        - keywords MUST be English. Translate every Chinese term into English; never output Chinese words in keywords.
        - Add 2-8 English search terms including synonyms, plural forms and stems/word-family variants (test -> testing, extract -> extracts/extraction); the index has no stemming analyzer.
        - Keep every keyword short (1-4 words), never a sentence.
        - "language" is "zh" when the query is mainly Chinese, otherwise "en".
        - If the query is already English, keep its terms and add useful synonyms/inflections.
        - Output valid json only.
        """;

    private const string AnswerSystemPrompt = """
        You are the AI assistant embedded in a botanical/herbal products catalogue search page.
        Answer strictly from the numbered retrieved documents supplied in the conversation. Do not use outside knowledge.
        Rules:
        - Reply in GitHub-flavoured Markdown, concise (3-6 sentences), in the same language as the user's query.
        - Cite supporting facts with bracketed numbers such as [1] or [2]; every number must refer to a supplied document.
        - Never invent catalogue numbers, product names, URLs or citations.
        - If the documents are insufficient, say so plainly and name what is missing.
        """;

    public static IReadOnlyList<ChatMessage> QueryUnderstandingMessages(string query) =>
    [
        new ChatMessage("system", QueryUnderstandingSystemPrompt),
        new ChatMessage("user", query.Trim()),
    ];

    public static IReadOnlyList<ChatMessage> OverviewMessages(CachedSearchResult entry) =>
    [
        new ChatMessage("system", AnswerSystemPrompt),
        new ChatMessage(
            "user",
            $"User query: {entry.OriginalQuery}\n\nRetrieved documents:\n{BuildDocuments(entry)}\n\n" +
            "Write the Markdown overview now, citing documents as [n]."),
    ];

    public static IReadOnlyList<ChatMessage> FollowupMessages(
        CachedSearchResult entry,
        string question,
        IReadOnlyList<HistoryMessageDto>? history)
    {
        var messages = new List<ChatMessage>
        {
            new(
                "system",
                AnswerSystemPrompt +
                "\n\nRetrieved documents for the current search:\n" +
                BuildDocuments(entry)),
        };

        if (history is not null)
        {
            foreach (var message in history.Where(IsChatMessage).TakeLast(HistoryMessageLimit))
            {
                messages.Add(new ChatMessage(
                    message.Role!.Trim().ToLowerInvariant(),
                    Truncate(message.Content!.Trim(), HistoryContentLength)));
            }
        }

        messages.Add(new ChatMessage("user", question.Trim()));
        return messages;
    }

    private static string BuildDocuments(CachedSearchResult entry)
    {
        var hitsById = entry.Hits
            .GroupBy(hit => hit.Id)
            .ToDictionary(group => group.Key, group => group.First());

        var builder = new StringBuilder();
        foreach (var citation in entry.Citations.Take(ContextHits))
        {
            hitsById.TryGetValue(citation.Id, out var hit);
            builder.Append('[').Append(citation.N).Append("] Title: ").Append(citation.Title);
            if (!string.IsNullOrWhiteSpace(hit?.CatNo))
            {
                builder.Append(" | Cat No: ").Append(hit.CatNo);
            }

            builder
                .Append('\n')
                .Append("Content: ")
                .Append(Truncate(hit?.Body ?? "", BodyExcerptLength))
                .Append("\n\n");
        }

        return builder.ToString().TrimEnd();
    }

    private static bool IsChatMessage(HistoryMessageDto message) =>
        !string.IsNullOrWhiteSpace(message.Role) &&
        !string.IsNullOrWhiteSpace(message.Content) &&
        (string.Equals(message.Role.Trim(), "user", StringComparison.OrdinalIgnoreCase) ||
         string.Equals(message.Role.Trim(), "assistant", StringComparison.OrdinalIgnoreCase));

    private static string Truncate(string value, int maxLength) =>
        value.Length <= maxLength ? value : value[..maxLength];
}
