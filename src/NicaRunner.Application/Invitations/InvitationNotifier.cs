using NicaRunner.Application.Common.Interfaces;
using NicaRunner.Domain.Entities;

namespace NicaRunner.Application.Invitations;

public class InvitationNotifier(
    IDeviceTokenRepository deviceTokenRepository,
    IEnumerable<INotificationSender> notificationSenders) : IInvitationNotifier
{
    public async Task NotifyInvitedAsync(int userId, int invitationId, int raceId, string raceNombre, CancellationToken ct = default)
    {
        // Mismo patrón de selección que AuthService/UserManagementService:
        // resolver el sender del canal por Channel, no un DI key nuevo.
        var pushSender = notificationSenders.FirstOrDefault(s => s.Channel == NotificationChannel.Push);
        if (pushSender is null)
            return;

        var tokens = await deviceTokenRepository.GetTokensForUserAsync(userId, ct);
        if (tokens.Count == 0)
            // Caso normal, no un error: el usuario todavía no registró ningún
            // dispositivo. Verá la invitación en su inbox in-app (Track D)
            // igual -- no hay nada que reintentar ni loguear acá.
            return;

        var mensaje = $"Fuiste invitado como juez a {raceNombre}";
        var data = new Dictionary<string, string>
        {
            ["type"] = "invitation",
            ["invitationId"] = invitationId.ToString(),
            ["raceId"] = raceId.ToString()
        };

        foreach (var token in tokens)
        {
            try
            {
                await pushSender.SendAsync(token.Token, mensaje, ct: ct, data: data);
            }
            catch
            {
                // Un token roto (de red, inválido, expirado) no debe impedir
                // intentar los demás tokens del usuario, ni burbujear hacia
                // InviteAsync -- un push fallido nunca bloquea la invitación.
                // (FcmPushSender hoy ya nunca lanza y siempre devuelve
                // NotificationSendResult(false, ...); este catch es defensivo
                // por si algún sender futuro lo hace.)
            }
        }
    }
}
