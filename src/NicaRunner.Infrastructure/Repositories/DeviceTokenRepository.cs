using Microsoft.EntityFrameworkCore;
using NicaRunner.Application.Common.Interfaces;
using NicaRunner.Domain.Entities;
using NicaRunner.Infrastructure.Data;

namespace NicaRunner.Infrastructure.Repositories;

public class DeviceTokenRepository(NicaRunnerDbContext db) : IDeviceTokenRepository
{
    public Task<DeviceToken?> GetByTokenAsync(string token, CancellationToken ct = default) =>
        db.DeviceTokens.FirstOrDefaultAsync(t => t.Token == token, ct);

    public async Task<IReadOnlyList<DeviceToken>> GetTokensForUserAsync(int userId, CancellationToken ct = default) =>
        await db.DeviceTokens.Where(t => t.UserId == userId).ToListAsync(ct);

    public async Task AddAsync(DeviceToken deviceToken, CancellationToken ct = default) =>
        await db.DeviceTokens.AddAsync(deviceToken, ct);

    public Task SaveChangesAsync(CancellationToken ct = default) => db.SaveChangesAsync(ct);
}
