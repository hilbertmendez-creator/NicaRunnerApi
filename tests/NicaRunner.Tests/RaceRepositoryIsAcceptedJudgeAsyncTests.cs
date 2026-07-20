using Microsoft.EntityFrameworkCore;
using NicaRunner.Domain.Entities;
using NicaRunner.Infrastructure.Data;
using NicaRunner.Infrastructure.Repositories;

namespace NicaRunner.Tests;

/// <summary>
/// Tests a nivel RaceRepository sobre Sqlite in-memory (mismo criterio que
/// RaceRepositoryPagingTests): IsAcceptedJudgeAsync es una consulta EF nueva
/// (A3) que nunca se había ejecutado contra un proveedor real -- los tests de
/// RaceServiceStartTests solo mockean IRaceRepository, así que no prueban que
/// el filtro Status == Accepted realmente se traduzca a SQL y se evalúe en el
/// servidor.
/// </summary>
public class RaceRepositoryIsAcceptedJudgeAsyncTests : IDisposable
{
    private readonly Microsoft.Data.Sqlite.SqliteConnection _connection;
    private readonly NicaRunnerDbContext _db;
    private readonly RaceRepository _repository;

    public RaceRepositoryIsAcceptedJudgeAsyncTests()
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
        _db.Races.Add(new Race { Id = 1, Nombre = "Carrera", JoinCode = "FFF111", AdminId = 1 });
        _db.SaveChanges();
    }

    public void Dispose()
    {
        _db.Dispose();
        _connection.Dispose();
    }

    [Fact]
    public async Task IsAcceptedJudgeAsync_JuezAccepted_DevuelveTrue()
    {
        _db.RaceJudges.Add(new RaceJudge { RaceId = 1, UserId = 2, Status = RaceJudgeStatus.Accepted });
        await _db.SaveChangesAsync();

        Assert.True(await _repository.IsAcceptedJudgeAsync(1, 2, CancellationToken.None));
    }

    [Fact]
    public async Task IsAcceptedJudgeAsync_JuezInvited_DevuelveFalse()
    {
        _db.RaceJudges.Add(new RaceJudge { RaceId = 1, UserId = 2, Status = RaceJudgeStatus.Invited });
        await _db.SaveChangesAsync();

        Assert.False(await _repository.IsAcceptedJudgeAsync(1, 2, CancellationToken.None));
    }

    [Fact]
    public async Task IsAcceptedJudgeAsync_JuezDeclined_DevuelveFalse()
    {
        _db.RaceJudges.Add(new RaceJudge { RaceId = 1, UserId = 2, Status = RaceJudgeStatus.Declined });
        await _db.SaveChangesAsync();

        Assert.False(await _repository.IsAcceptedJudgeAsync(1, 2, CancellationToken.None));
    }

    [Fact]
    public async Task IsAcceptedJudgeAsync_SinFilaRaceJudge_DevuelveFalse()
    {
        Assert.False(await _repository.IsAcceptedJudgeAsync(1, 2, CancellationToken.None));
    }

    [Fact]
    public void IsAcceptedJudgeAsync_QueryEquivalente_SeTraduceASqlDelServidorNoAClienteEval()
    {
        // AnyAsync() ejecuta directo, así que para inspeccionar el SQL generado
        // se reconstruye la misma expresión como IQueryable y se vuelca con
        // ToQueryString(). Si la expresión no fuera traducible al proveedor,
        // EF Core lanzaría InvalidOperationException al construir el query (o
        // haría client-eval con un warning) en vez de producir SQL válido.
        const int raceId = 1;
        const int userId = 2;
        var query = _db.RaceJudges.Where(j => j.RaceId == raceId && j.UserId == userId && j.Status == RaceJudgeStatus.Accepted);

        var sql = query.ToQueryString();

        Assert.Contains("SELECT", sql, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("FROM", sql, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("WHERE", sql, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("RaceJudges", sql);
    }
}
