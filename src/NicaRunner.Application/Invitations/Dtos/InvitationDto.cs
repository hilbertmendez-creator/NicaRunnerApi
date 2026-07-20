namespace NicaRunner.Application.Invitations.Dtos;

public record InvitationDto(
    int Id, int RaceId, string RaceNombre, DateTime FechaCarrera,
    int UserId, string Status, DateTime InvitedAt, DateTime? RespondedAt);
