using AiSearch.Api.Models;

namespace AiSearch.Api.Services;

/// <summary>
/// A search supports at most three Q&amp;A rounds: the current question plus at most two rounds
/// supplied in <c>history</c>. A fourth round is rejected with <c>too_many_turns</c>.
/// </summary>
public static class FollowupPolicy
{
    public const int MaxRounds = 3;

    public static int CountCompletedTurns(IReadOnlyList<HistoryMessageDto>? history) =>
        history?.Count(message =>
            string.Equals(message.Role?.Trim(), "assistant", StringComparison.OrdinalIgnoreCase)) ?? 0;

    public static bool ExceedsTurnLimit(IReadOnlyList<HistoryMessageDto>? history) =>
        CountCompletedTurns(history) >= MaxRounds;
}
