using Microsoft.EntityFrameworkCore;
using NicaRunner.Application.Common.Interfaces;
using NicaRunner.Domain.Entities;
using NicaRunner.Infrastructure.Data;

namespace NicaRunner.Infrastructure.Repositories;

public class RaceRepository(NicaRunnerDbContext context) : IRaceRepository
{
    public Task<Race?> GetByIdAsync(int id, CancellationToken ct = default) =>
        context.Races.FirstOrDefaultAsync(r => r.Id == id, ct);

    public Task<Race?> GetByJoinCodeAsync(string joinCode, CancellationToken ct = default) =>
        context.Races.FirstOrDefaultAsync(r => r.JoinCode == joinCode, ct);

    public async Task<(IReadOnlyList<Race> Items, int Total)> GetPagedAsync(
        int? judgeUserIdAcceptedOnly, int page, int pageSize, CancellationToken ct = default)
    {
        var query = context.Races.AsQueryable();

        if (judgeUserIdAcceptedOnly is int uid)
        {
            query = query.Where(r => r.Judges.Any(j => j.UserId == uid && j.Status == RaceJudgeStatus.Accepted));
        }

        var total = await query.CountAsync(ct);

        var items = await query
            .OrderByDescending(r => r.FechaCarrera)
            .ThenByDescending(r => r.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return (items, total);
    }

    public Task<bool> JoinCodeExistsAsync(string joinCode, CancellationToken ct = default) =>
        context.Races.AnyAsync(r => r.JoinCode == joinCode, ct);

    public async Task AddAsync(Race race, CancellationToken ct = default) =>
        await context.Races.AddAsync(race, ct);

    public async Task AddJudgeAsync(RaceJudge judge, CancellationToken ct = default) =>
        await context.RaceJudges.AddAsync(judge, ct);

    public Task<bool> IsJudgeAsync(int raceId, int userId, CancellationToken ct = default) =>
        context.RaceJudges.AnyAsync(j => j.RaceId == raceId && j.UserId == userId, ct);

    public Task<bool> IsAcceptedJudgeAsync(int raceId, int userId, CancellationToken ct = default) =>
        context.RaceJudges.AnyAsync(j => j.RaceId == raceId && j.UserId == userId && j.Status == RaceJudgeStatus.Accepted, ct);

    public void Remove(Race race) => context.Races.Remove(race);

    public Task SaveChangesAsync(CancellationToken ct = default) =>
        context.SaveChangesAsync(ct);
}
