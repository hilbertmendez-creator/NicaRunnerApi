namespace NicaRunner.Application.Invitations;

/// <summary>
/// Notifica (best-effort, vía push) a un usuario que fue invitado como juez.
/// Nunca lanza: la invitación ya quedó persistida en RaceJudge cuando esto se
/// llama (ver InvitationService.InviteAsync) -- que el push falle o que el
/// usuario no tenga ningún dispositivo registrado no debe deshacer ni ocultar
/// esa invitación, que de todos modos queda visible en el inbox in-app.
/// </summary>
public interface IInvitationNotifier
{
    Task NotifyInvitedAsync(int userId, int invitationId, int raceId, string raceNombre, CancellationToken ct = default);
}
