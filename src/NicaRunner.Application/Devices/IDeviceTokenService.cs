namespace NicaRunner.Application.Devices;

public interface IDeviceTokenService
{
    /// <summary>
    /// Registra/actualiza el token FCM del dispositivo del usuario autenticado.
    /// Upsert por Token: si ya existe, actualiza UserId (el token pudo haber
    /// quedado asociado a otro usuario en un dispositivo compartido/reseteado)
    /// y LastSeenAt; si no existe, lo inserta.
    /// </summary>
    Task RegisterAsync(int userId, string token, string platform, CancellationToken ct = default);
}
