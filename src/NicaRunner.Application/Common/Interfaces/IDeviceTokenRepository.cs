using NicaRunner.Domain.Entities;

namespace NicaRunner.Application.Common.Interfaces;

// Tokens FCM registrados por dispositivo, usados para push (A6/A7).
public interface IDeviceTokenRepository
{
    Task<DeviceToken?> GetByTokenAsync(string token, CancellationToken ct = default);
    Task<IReadOnlyList<DeviceToken>> GetTokensForUserAsync(int userId, CancellationToken ct = default);
    Task AddAsync(DeviceToken deviceToken, CancellationToken ct = default);
    Task SaveChangesAsync(CancellationToken ct = default);
}
