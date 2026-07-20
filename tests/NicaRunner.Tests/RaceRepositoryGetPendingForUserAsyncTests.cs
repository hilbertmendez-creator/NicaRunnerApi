using Microsoft.EntityFrameworkCore;
using NicaRunner.Domain.Entities;
using NicaRunner.Infrastructure.Data;
using NicaRunner.Infrastructure.Repositories;

namespace NicaRunner.Tests;

/// <summary>
/// Tests a nivel RaceRepository sobre Sqlite in-memory (mismo criterio que
/// RaceRepositoryIsAcceptedJudgeAsyncTests): GetPendingForUserAsync es una
/// consulta EF nueva (A5) que combina un filtro por Status == Invited con un
/// Include(Race) -- los tests de InvitationServiceTests solo mockean
/// IRaceRepository, así que no prueban que el filtro y el join realmente se
/// traduzcan a SQL y se evalúen en el servidor (y no vía client-eval).
/// </summary>
public class RaceRepositoryGetPendingForUserAsyncTests : IDisposable
{
    private readonly Microsoft.Data.Sqlite.SqliteConnection _connection;
    private readonly NicaRunnerDbContext _db;
    private readonly RaceRepository _repository;

    public RaceRepositoryGetPendingForUserAsyncTests()
    {
        _connection = new Microsoft.Data.Sqlite.SqliteConnection("Data Source=:memory:");
        _connection.Open();
        var options = new DbContextOptionsBuilder<NicaRunnerDbContext>()
            .UseSqlite(_connection)
            .Options;
        _db = new NicaRunnerDbContext(options);
        _db.Database.EnsureCreated();
        _repository = new RaceRepository(_db);

        _db.Users.Add(new User { Id = 1, Email = "admin@x.com", Nombre = "Admin", Role = UserRole.Administrador });
        _db.Users.Add(new User { Id = 2, Email = "capturista@x.com", Nombre = "Capturista", Role = UserRole.Capturista });
        _db.Races.Add(new Race { Id = 1, Nombre = "Carrera 1", JoinCode = "AAA111", AdminId = 1, FechaCarrera = new DateTime(2026, 8, 1) });
        _db.Races.Add(new Race { Id = 2, Nombre = "Carrera 2", JoinCode = "BBB222", AdminId = 1, FechaCarrera = new DateTime(2026, 9, 1) });
        _db.SaveChanges();
    }

    public void Dispose()
    {
        _db.Dispose();
        _connection.Dispose();
    }

    [Fact]
    public async Task GetPendingForUserAsync_JuezConInvitedEnUnaCarrera_LaDevuelveConDatosDeCarrera()
    {
        _db.RaceJudges.Add(new RaceJudge { RaceId = 1, UserId = 2, Status = RaceJudgeStatus.Invited });
        await _db.SaveChangesAsync();

        var result = await _repository.GetPendingForUserAsync(2, CancellationToken.None);

        var pending = Assert.Single(result);
        Assert.Equal(1, pending.RaceId);
        Assert.Equal("Carrera 1", pending.Race.Nombre);
    }

    [Fact]
    public async Task GetPendingForUserAsync_ExcluyeAcceptedYDeclined()
    {
        _db.RaceJudges.Add(new RaceJudge { RaceId = 1, UserId = 2, Status = RaceJudgeStatus.Accepted });
        _db.RaceJudges.Add(new RaceJudge { RaceId = 2, UserId = 2, Status = RaceJudgeStatus.Declined });
        await _db.SaveChangesAsync();

        var result = await _repository.GetPendingForUserAsync(2, CancellationToken.None);

        Assert.Empty(result);
    }

    [Fact]
    public async Task GetPendingForUserAsync_ExcluyeInvitacionesDeOtroUsuario()
    {
        _db.Users.Add(new User { Id = 3, Email = "otro@x.com", Nombre = "Otro", Role = UserRole.Capturista });
        _db.RaceJudges.Add(new RaceJudge { RaceId = 1, UserId = 3, Status = RaceJudgeStatus.Invited });
        await _db.SaveChangesAsync();

        var result = await _repository.GetPendingForUserAsync(2, CancellationToken.None);

        Assert.Empty(result);
    }

    [Fact]
    public void GetPendingForUserAsync_QueryEquivalente_SeTraduceASqlDelServidorNoAClienteEval()
    {
        // Mismo enfoque que RaceRepositoryIsAcceptedJudgeAsyncTests: si el
        // Include+Where no fuera traducible al proveedor, ToQueryString()
        // lanzaría en vez de producir SQL válido con el JOIN esperado.
        const int userId = 2;
        var query = _db.RaceJudges
            .Include(j => j.Race)
            .Where(j => j.UserId == userId && j.Status == RaceJudgeStatus.Invited);

        var sql = query.ToQueryString();

        Assert.Contains("SELECT", sql, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("FROM", sql, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("WHERE", sql, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("RaceJudges", sql);
        Assert.Contains("Races", sql);
    }
}
