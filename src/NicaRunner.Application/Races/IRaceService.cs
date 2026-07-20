using NicaRunner.Application.Common;
using NicaRunner.Application.Races.Dtos;
using NicaRunner.Domain.Entities;

namespace NicaRunner.Application.Races;

public interface IRaceService
{
    Task<RaceDto> CreateAsync(CreateRaceRequest request, int adminId, CancellationToken ct = default);

    /// <summary>
    /// Lista paginada de carreras, filtrada por rol: Administrador ve todas;
    /// Capturista solo ve aquellas donde figura como RaceJudge con
    /// Status == Accepted.
    /// </summary>
    Task<PagedResult<RaceDto>> GetPagedForUserAsync(int userId, UserRole role, int page, int pageSize, CancellationToken ct = default);

    Task<RaceDto> GetByIdAsync(int raceId, CancellationToken ct = default);
    Task<RaceDto> UpdateAsync(int raceId, UpdateRaceRequest request, CancellationToken ct = default);
    Task DeleteAsync(int raceId, CancellationToken ct = default);
    Task<RaceDto> StartAsync(int raceId, int userId, CancellationToken ct = default);
    Task<RaceDto> JoinByCodeAsync(JoinByCodeRequest request, int userId, CancellationToken ct = default);
}
