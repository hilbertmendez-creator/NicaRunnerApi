using Microsoft.EntityFrameworkCore;
using NicaRunner.Application.Devices;
using NicaRunner.Domain.Entities;
using NicaRunner.Infrastructure.Data;
using NicaRunner.Infrastructure.Repositories;

namespace NicaRunner.Tests;

/// <summary>
/// Tests a nivel DeviceTokenRepository + DeviceTokenService sobre Sqlite
/// in-memory (mismo criterio que RaceRepositoryIsAcceptedJudgeAsyncTests):
/// el upsert por Token es una operación EF nueva que nunca se había
/// ejecutado contra un proveedor real. Los tests Moq de
/// DeviceTokenServiceTests solo prueban la lógica en memoria contra un
/// repositorio fake -- no prueban que el índice único sobre Token realmente
/// exista y prevenga filas duplicadas a nivel SQL bajo concurrencia.
/// </summary>
public class DeviceTokenRepositoryUpsertTests : IDisposable
{
    private readonly Microsoft.Data.Sqlite.SqliteConnection _connection;
    private readonly NicaRunnerDbContext _db;
    private readonly DeviceTokenRepository _repository;
    private readonly DeviceTokenService _service;

    public DeviceTokenRepositoryUpsertTests()
    {
        _connection = new Microsoft.Data.Sqlite.SqliteConnection("Data Source=:memory:");
        _connection.Open();
        var options = new DbContextOptionsBuilder<NicaRunnerDbContext>()
            .UseSqlite(_connection)
            .Options;
        _db = new NicaRunnerDbContext(options);
        _db.Database.EnsureCreated();
        _repository = new DeviceTokenRepository(_db);
        _service = new DeviceTokenService(_repository);

        _db.Users.Add(new User { Id = 1, Email = "a@x.com", Nombre = "A", Role = UserRole.Capturista });
        _db.Users.Add(new User { Id = 2, Email = "b@x.com", Nombre = "B", Role = UserRole.Capturista });
        _db.SaveChanges();
    }

    public void Dispose()
    {
        _db.Dispose();
        _connection.Dispose();
    }

    [Fact]
    public async Task RegisterAsync_MismoTokenDosVeces_NoDuplicaFila()
    {
        await _service.RegisterAsync(1, "tok-abc", "android");
        await _service.RegisterAsync(1, "tok-abc", "android");

        Assert.Equal(1, await _db.DeviceTokens.CountAsync());
    }

    [Fact]
    public async Task RegisterAsync_MismoTokenOtroUsuario_ReasignaUserIdSinDuplicar()
    {
        await _service.RegisterAsync(1, "tok-abc", "android");
        await _service.RegisterAsync(2, "tok-abc", "android");

        Assert.Equal(1, await _db.DeviceTokens.CountAsync());
        var row = await _db.DeviceTokens.SingleAsync();
        Assert.Equal(2, row.UserId);
    }

    [Fact]
    public async Task RegisterAsync_TokenExistente_ActualizaLastSeenAt()
    {
        await _service.RegisterAsync(1, "tok-abc", "android");
        var firstSeen = (await _db.DeviceTokens.SingleAsync()).LastSeenAt;

        await Task.Delay(10);
        await _service.RegisterAsync(1, "tok-abc", "android");

        var second = await _db.DeviceTokens.SingleAsync();
        Assert.True(second.LastSeenAt > firstSeen);
    }

    [Fact]
    public async Task GetTokensForUserAsync_UsuarioConVariosTokens_DevuelveSoloLosDeEseUsuario()
    {
        await _service.RegisterAsync(1, "tok-a", "android");
        await _service.RegisterAsync(1, "tok-b", "ios");
        await _service.RegisterAsync(2, "tok-c", "android");

        var tokens = await _repository.GetTokensForUserAsync(1);

        Assert.Equal(2, tokens.Count);
        Assert.All(tokens, t => Assert.Equal(1, t.UserId));
        Assert.Contains(tokens, t => t.Token == "tok-a");
        Assert.Contains(tokens, t => t.Token == "tok-b");
    }

    [Fact]
    public async Task GetTokensForUserAsync_UsuarioSinTokens_DevuelveListaVacia()
    {
        var tokens = await _repository.GetTokensForUserAsync(1);

        Assert.Empty(tokens);
    }

    [Fact]
    public void GetTokensForUserAsync_QueryEquivalente_SeTraduceASqlDelServidorNoAClienteEval()
    {
        // Mismo criterio que RaceRepositoryIsAcceptedJudgeAsyncTests: reconstruye
        // la misma expresión Where(...) como IQueryable y vuelca el SQL generado
        // con ToQueryString() -- si el filtro por UserId no fuera traducible al
        // proveedor, EF Core lanzaría o haría client-eval en vez de producir un
        // WHERE real. Esto prueba que GetTokensForUserAsync filtra en el
        // servidor, no que trae todos los DeviceToken y filtra en memoria.
        const int userId = 1;
        var query = _db.DeviceTokens.Where(t => t.UserId == userId);

        var sql = query.ToQueryString();

        Assert.Contains("SELECT", sql, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("FROM", sql, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("WHERE", sql, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("DeviceTokens", sql);
        Assert.Contains("UserId", sql);
    }

    [Fact]
    public void Token_TieneIndiceUnico_InsertarDuplicadoDirectoFallaEnBD()
    {
        // Bypasea el repositorio/servicio a propósito para probar que la
        // garantía de "no duplica" no depende solo del GetByTokenAsync previo
        // (con ventana de carrera), sino de un índice único real en la tabla.
        _db.DeviceTokens.Add(new DeviceToken { UserId = 1, Token = "dup-tok", Platform = "android" });
        _db.SaveChanges();

        _db.DeviceTokens.Add(new DeviceToken { UserId = 2, Token = "dup-tok", Platform = "android" });

        Assert.Throws<DbUpdateException>(() => _db.SaveChanges());
    }
}
