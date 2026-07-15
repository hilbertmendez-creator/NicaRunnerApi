using NicaRunner.Domain.Entities;
using Xunit;

namespace NicaRunner.Tests;

public class RaceJudgeInvitationTests
{
    [Fact]
    public void NewJudge_DefaultsToInvited()
    {
        var judge = new RaceJudge { RaceId = 1, UserId = 2 };
        Assert.Equal(RaceJudgeStatus.Invited, judge.Status);
        Assert.Null(judge.RespondedAt);
    }

    [Fact]
    public void Accept_SetsAcceptedAndTimestamp()
    {
        var judge = new RaceJudge { RaceId = 1, UserId = 2 };
        judge.Accept();
        Assert.Equal(RaceJudgeStatus.Accepted, judge.Status);
        Assert.NotNull(judge.RespondedAt);
    }

    [Fact]
    public void Decline_SetsDeclined_AndCanReinvite()
    {
        var judge = new RaceJudge { RaceId = 1, UserId = 2 };
        judge.Decline();
        Assert.Equal(RaceJudgeStatus.Declined, judge.Status);
        judge.Reinvite();
        Assert.Equal(RaceJudgeStatus.Invited, judge.Status);
        Assert.Null(judge.RespondedAt);
    }
}
