using NicaRunner.Domain.Entities;

namespace NicaRunner.Application.Common.Interfaces;

public interface IRaceRepository
{
    Task<Race?> GetByIdAsync(int id, CancellationToken ct = default);
    Task<Race?> GetByJoinCodeAsync(string joinCode, CancellationToken ct = default);

    /// <summary>
    /// Página de carreras ordenadas por FechaCarrera desc (desempate CreatedAt
    /// desc). Si <paramref name="judgeUserIdAcceptedOnly"/> es null trae todas
    /// las carreras; si no, solo las carreras donde ese userId es RaceJudge
    /// con Status == Accepted.
    /// </summary>
    Task<(IReadOnlyList<Race> Items, int Total)> GetPagedAsync(int? judgeUserIdAcceptedOnly, int page, int pageSize, CancellationToken ct = default);

    Task<bool> JoinCodeExistsAsync(string joinCode, CancellationToken ct = default);
    Task AddAsync(Race race, CancellationToken ct = default);
    Task AddJudgeAsync(RaceJudge judge, CancellationToken ct = default);
    Task<bool> IsJudgeAsync(int raceId, int userId, CancellationToken ct = default);

    /// <summary>
    /// True si el usuario es RaceJudge de esta carrera con Status == Accepted.
    /// </summary>
    Task<bool> IsAcceptedJudgeAsync(int raceId, int userId, CancellationToken ct = default);

    /// <summary>RaceJudge de (raceId, userId), cualquier estado, o null si no existe.</summary>
    Task<RaceJudge?> GetJudgeAsync(int raceId, int userId, CancellationToken ct = default);

    /// <summary>RaceJudge por su Id (incluye Race), o null si no existe.</summary>
    Task<RaceJudge?> GetJudgeByIdAsync(int id, CancellationToken ct = default);

    /// <summary>Todos los RaceJudge de una carrera, cualquier estado.</summary>
    Task<IReadOnlyList<RaceJudge>> GetJudgesForRaceAsync(int raceId, CancellationToken ct = default);

    /// <summary>RaceJudge con Status == Invited del usuario (incluye Race).</summary>
    Task<IReadOnlyList<RaceJudge>> GetPendingForUserAsync(int userId, CancellationToken ct = default);

    void Remove(Race race);
    Task SaveChangesAsync(CancellationToken ct = default);
}
