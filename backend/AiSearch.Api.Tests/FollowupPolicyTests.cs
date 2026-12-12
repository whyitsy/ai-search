using AiSearch.Api.Models;
using AiSearch.Api.Services;

namespace AiSearch.Api.Tests;

public sealed class FollowupPolicyTests
{
    [Fact]
    public void ThirdRound_IsAllowed()
    {
        var history = BuildHistory(assistantTurns: 2);

        Assert.False(FollowupPolicy.ExceedsTurnLimit(history));
        Assert.Equal(2, FollowupPolicy.CountCompletedTurns(history));
    }

    [Fact]
    public void FourthRound_IsRejected()
    {
        var history = BuildHistory(assistantTurns: 3);

        Assert.True(FollowupPolicy.ExceedsTurnLimit(history));
    }

    [Fact]
    public void FirstRound_WithNullHistory_IsAllowed()
    {
        Assert.False(FollowupPolicy.ExceedsTurnLimit(null));
        Assert.Equal(0, FollowupPolicy.CountCompletedTurns(null));
    }

    private static IReadOnlyList<HistoryMessageDto> BuildHistory(int assistantTurns)
    {
        var messages = new List<HistoryMessageDto>();
        for (var index = 0; index < assistantTurns; index++)
        {
            messages.Add(new HistoryMessageDto("user", $"question {index}"));
            messages.Add(new HistoryMessageDto("assistant", $"answer {index}"));
        }

        return messages;
    }
}
