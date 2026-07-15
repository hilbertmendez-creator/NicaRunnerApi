namespace NicaRunner.Domain.Entities;

public enum RaceJudgeStatus
{
    Invited,
    Accepted,
    Declined
}

public class RaceJudge
{
    public int Id { get; set; }
    public int RaceId { get; set; }
    public int UserId { get; set; }
    public RaceJudgeStatus Status { get; set; } = RaceJudgeStatus.Invited;
    public int? InvitedByUserId { get; set; }
    public DateTime InvitedAt { get; set; } = DateTime.UtcNow;
    public DateTime? RespondedAt { get; set; }
    public DateTime JoinedAt { get; set; } = DateTime.UtcNow;

    public Race Race { get; set; } = null!;
    public User User { get; set; } = null!;

    public void Accept() { Status = RaceJudgeStatus.Accepted; RespondedAt = DateTime.UtcNow; JoinedAt = DateTime.UtcNow; }
    public void Decline() { Status = RaceJudgeStatus.Declined; RespondedAt = DateTime.UtcNow; }
    public void Reinvite() { Status = RaceJudgeStatus.Invited; RespondedAt = null; InvitedAt = DateTime.UtcNow; }
}
