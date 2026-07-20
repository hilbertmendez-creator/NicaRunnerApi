using NicaRunner.Application.Invitations.Dtos;

namespace NicaRunner.Application.Invitations;

public interface IInvitationService
{
    /// <summary>
    /// Invita a <paramref name="targetUserId"/> como juez de la carrera. Solo
    /// puede invitar el Administrador dueño de la carrera. Si el usuario ya
    /// tenía una invitación Declined, la relanza a Invited (Reinvite). Si ya
    /// está Invited o Accepted, no hace nada (operación idempotente).
    /// </summary>
    Task<InvitationDto> InviteAsync(int raceId, int invitedByUserId, int targetUserId, CancellationToken ct = default);

    /// <summary>
    /// Todos los RaceJudge de la carrera (cualquier estado). Solo el
    /// Administrador dueño de la carrera puede consultarla.
    /// </summary>
    Task<IReadOnlyList<InvitationDto>> GetJudgesForRaceAsync(int raceId, int callerUserId, CancellationToken ct = default);

    /// <summary>Invitaciones pendientes (Status == Invited) del usuario.</summary>
    Task<IReadOnlyList<InvitationDto>> GetPendingForUserAsync(int userId, CancellationToken ct = default);

    /// <summary>Acepta una invitación propia. Lanza Forbidden si no es del usuario.</summary>
    Task<InvitationDto> AcceptAsync(int invitationId, int userId, CancellationToken ct = default);

    /// <summary>Declina una invitación propia. Lanza Forbidden si no es del usuario.</summary>
    Task<InvitationDto> DeclineAsync(int invitationId, int userId, CancellationToken ct = default);
}
