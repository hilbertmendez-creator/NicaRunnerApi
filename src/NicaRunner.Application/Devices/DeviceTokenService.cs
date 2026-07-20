using NicaRunner.Application.Common.Interfaces;
using NicaRunner.Domain.Entities;

namespace NicaRunner.Application.Devices;

public class DeviceTokenService(IDeviceTokenRepository deviceTokenRepository) : IDeviceTokenService
{
    public async Task RegisterAsync(int userId, string token, string platform, CancellationToken ct = default)
    {
        var existing = await deviceTokenRepository.GetByTokenAsync(token, ct);
        if (existing is not null)
        {
            // Reasigna UserId por si el token quedó de otro usuario (dispositivo
            // compartido/reseteado) -- upsert por Token, nunca duplica fila.
            existing.UserId = userId;
            existing.LastSeenAt = DateTime.UtcNow;
        }
        else
        {
            await deviceTokenRepository.AddAsync(new DeviceToken
            {
                UserId = userId,
                Token = token,
                Platform = platform,
                CreatedAt = DateTime.UtcNow,
                LastSeenAt = DateTime.UtcNow
            }, ct);
        }

        await deviceTokenRepository.SaveChangesAsync(ct);
    }
}
