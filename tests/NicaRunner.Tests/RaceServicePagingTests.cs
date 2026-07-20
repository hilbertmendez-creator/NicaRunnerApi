using Microsoft.EntityFrameworkCore;
using Moq;
using NicaRunner.Application.Common.Interfaces;
using NicaRunner.Application.Races;
using NicaRunner.Domain.Entities;
using NicaRunner.Infrastructure.Data;
using NicaRunner.Infrastructure.Repositories;

namespace NicaRunner.Tests;

/// <summary>
/// Tests a nivel RaceService (mock de IRaceRepository, mismo estilo que
/// RaceCategoryServiceTests): verifica que GetPagedForUserAsync arma el
/// filtro correcto según el rol (null para Administrador, userId para
/// Capturista) y mapea el resultado del repositorio a PagedResult&lt;RaceDto&gt;.
/// </summary>
public class RaceServicePagingTests
{
    private readonly Mock<IRaceRepository> _races = new();
    private readonly Mock<IRaceCategoryRepository> _raceCategories = new();
    private readonly Mock<ICategoryRepository> _categories = new();

    private RaceService BuildService() =>
        new(_races.Object, _raceCategories.Object, _categories.Object);

    private static Race SomeRace(int id) => new()
    {
        Id = id,
        Nombre = $"Carrera {id}",
        JoinCode = $"ABC{id:000}",
        FechaCarrera = new DateTime(2026, 1, 1).AddDays(id),
        AdminId = 1
    };

    [Fact]
    public async Task GetPagedForUserAsync_Administrador_PideTodasLasCarrerasSinFiltroDeJuez()
    {
        _races.Setup(r => r.GetPagedAsync(null, 1, 2, It.IsAny<CancellationToken>()))
            .ReturnsAsync((new List<Race> { SomeRace(1), SomeRace(2) }, 3));

        var result = await BuildService().GetPagedForUserAsync(99, UserRole.Administrador, 1, 2, CancellationToken.None);

        Assert.Equal(2, result.Items.Count);
        Assert.Equal(1, result.Page);
        Assert.Equal(2, result.PageSize);
        Assert.Equal(3, result.Total);
        Assert.True(result.HasMore);
        _races.Verify(r => r.GetPagedAsync(null, 1, 2, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task GetPagedForUserAsync_Capturista_PideSoloSusCarrerasFiltrandoPorSuUserId()
    {
        _races.Setup(r => r.GetPagedAsync(42, 1, 10, It.IsAny<CancellationToken>()))
            .ReturnsAsync((new List<Race>(), 0));

        var result = await BuildService().GetPagedForUserAsync(42, UserRole.Capturista, 1, 10, CancellationToken.None);

        Assert.Empty(result.Items);
        Assert.False(result.HasMore);
        _races.Verify(r => r.GetPagedAsync(42, 1, 10, It.IsAny<CancellationToken>()), Times.Once);
    }

    // Lector no está en el alcance formal de la tarea (Admin/Capturista), pero
    // GetAll no restringe roles más allá de [Authorize] de clase, así que un
    // Lector puede pegarle a este endpoint hoy. Confirma que cae por la misma
    // rama que Capturista (filtro por su propio userId) sin lanzar — lista
    // vacía en vez de un 500, ya que un Lector normalmente no tiene filas
    // RaceJudge.
    [Fact]
    public async Task GetPagedForUserAsync_Lector_NoLanzaYDevuelveListaVaciaComoCapturista()
    {
        _races.Setup(r => r.GetPagedAsync(7, 1, 10, It.IsAny<CancellationToken>()))
            .ReturnsAsync((new List<Race>(), 0));

        var result = await BuildService().GetPagedForUserAsync(7, UserRole.Lector, 1, 10, CancellationToken.None);

        Assert.Empty(result.Items);
        Assert.Equal(0, result.Total);
        Assert.False(result.HasMore);
        _races.Verify(r => r.GetPagedAsync(7, 1, 10, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task GetPagedForUserAsync_UltimaPagina_HasMoreEsFalse()
    {
        _races.Setup(r => r.GetPagedAsync(null, 2, 2, It.IsAny<CancellationToken>()))
            .ReturnsAsync((new List<Race> { SomeRace(3) }, 3));

        var result = await BuildService().GetPagedForUserAsync(1, UserRole.Administrador, 2, 2, CancellationToken.None);

        Assert.Single(result.Items);
        Assert.False(result.HasMore);
    }

    [Fact]
    public async Task GetPagedForUserAsync_PaginaMasAllaDelUltimaPagina_ItemsVaciosYHasMoreFalse()
    {
        // El repo (real o mock) responde vacío cuando el offset excede el
        // universo filtrado; el service no debe lanzar ni inventar HasMore.
        _races.Setup(r => r.GetPagedAsync(null, 5, 10, It.IsAny<CancellationToken>()))
            .ReturnsAsync((new List<Race>(), 3));

        var result = await BuildService().GetPagedForUserAsync(1, UserRole.Administrador, 5, 10, CancellationToken.None);

        Assert.Empty(result.Items);
        Assert.Equal(3, result.Total);
        Assert.False(result.HasMore);
    }

    [Fact]
    public async Task GetPagedForUserAsync_MapeaCamposDeRaceDtoDesdeElRepositorio()
    {
        var race = SomeRace(7);
        _races.Setup(r => r.GetPagedAsync(null, 1, 10, It.IsAny<CancellationToken>()))
            .ReturnsAsync((new List<Race> { race }, 1));

        var result = await BuildService().GetPagedForUserAsync(1, UserRole.Administrador, 1, 10, CancellationToken.None);

        var dto = Assert.Single(result.Items);
        Assert.Equal(race.Id, dto.Id);
        Assert.Equal(race.Nombre, dto.Nombre);
        Assert.Equal(race.FechaCarrera, dto.FechaCarrera);
        Assert.Equal(race.JoinCode, dto.JoinCode);
        Assert.Equal(race.AdminId, dto.AdminId);
    }
}

/// <summary>
/// Tests a nivel RaceRepository sobre Sqlite in-memory (mismo criterio que
/// RefreshTokenCleanupServiceTests): el filtro por rol (RaceJudge.Status ==
/// Accepted) y el orden real (FechaCarrera desc, CreatedAt desc) viven en la
/// consulta EF de GetPagedAsync, así que un mock del repositorio no probaría
/// lo que importa.
/// </summary>
public class RaceRepositoryPagingTests : IDisposable
{
    private readonly Microsoft.Data.Sqlite.SqliteConnection _connection;
    private readonly NicaRunnerDbContext _db;
    private readonly RaceRepository _repository;

    public RaceRepositoryPagingTests()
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
        _db.SaveChanges();
    }

    public void Dispose()
    {
        _db.Dispose();
        _connection.Dispose();
    }

    private static Race NewRace(int id, string joinCode, DateTime fechaCarrera, DateTime createdAt) => new()
    {
        Id = id,
        Nombre = $"Carrera {id}",
        JoinCode = joinCode,
        FechaCarrera = fechaCarrera,
        CreatedAt = createdAt,
        UpdatedAt = createdAt,
        AdminId = 1
    };

    [Fact]
    public async Task GetPagedAsync_SinFiltroDeJuez_DevuelveTodasLasCarrerasPaginadas()
    {
        _db.Races.AddRange(
            NewRace(1, "AAA111", new DateTime(2026, 1, 1), new DateTime(2026, 1, 1)),
            NewRace(2, "AAA222", new DateTime(2026, 1, 2), new DateTime(2026, 1, 2)),
            NewRace(3, "AAA333", new DateTime(2026, 1, 3), new DateTime(2026, 1, 3)));
        await _db.SaveChangesAsync();

        var (items, total) = await _repository.GetPagedAsync(null, 1, 2, CancellationToken.None);

        Assert.Equal(2, items.Count);
        Assert.Equal(3, total);
    }

    [Fact]
    public async Task GetPagedAsync_ConFiltroDeJuez_SoloDevuelveCarrerasDondeElJuezEstaAccepted()
    {
        _db.Races.AddRange(
            NewRace(1, "BBB111", new DateTime(2026, 1, 1), new DateTime(2026, 1, 1)),  // Accepted -> visible
            NewRace(2, "BBB222", new DateTime(2026, 1, 2), new DateTime(2026, 1, 2)),  // Invited -> oculta
            NewRace(3, "BBB333", new DateTime(2026, 1, 3), new DateTime(2026, 1, 3))); // Declined -> oculta
        await _db.SaveChangesAsync();

        _db.RaceJudges.AddRange(
            new RaceJudge { RaceId = 1, UserId = 2, Status = RaceJudgeStatus.Accepted },
            new RaceJudge { RaceId = 2, UserId = 2, Status = RaceJudgeStatus.Invited },
            new RaceJudge { RaceId = 3, UserId = 2, Status = RaceJudgeStatus.Declined });
        await _db.SaveChangesAsync();

        var (items, total) = await _repository.GetPagedAsync(2, 1, 10, CancellationToken.None);

        Assert.Equal(1, total);
        var only = Assert.Single(items);
        Assert.Equal(1, only.Id);
    }

    [Fact]
    public async Task GetPagedAsync_Orden_PorFechaCarreraDescYCreatedAtDescComoDesempate()
    {
        // Dos carreras con la MISMA FechaCarrera pero distinto CreatedAt: debe
        // ganar (ir primero) la de CreatedAt más reciente. Una tercera con
        // FechaCarrera posterior debe ir primero de todas.
        var fecha = new DateTime(2026, 3, 1);
        _db.Races.AddRange(
            NewRace(1, "CCC111", fecha, new DateTime(2026, 1, 1)),
            NewRace(2, "CCC222", fecha, new DateTime(2026, 1, 5)),
            NewRace(3, "CCC333", new DateTime(2026, 3, 10), new DateTime(2026, 1, 1)));
        await _db.SaveChangesAsync();

        var (items, total) = await _repository.GetPagedAsync(null, 1, 10, CancellationToken.None);

        Assert.Equal(3, total);
        Assert.Equal(new[] { 3, 2, 1 }, items.Select(r => r.Id).ToArray());
    }

    [Fact]
    public async Task GetPagedAsync_PaginaMasAllaDelUltimaPagina_DevuelveItemsVaciosSinLanzar()
    {
        _db.Races.AddRange(
            NewRace(1, "DDD111", new DateTime(2026, 1, 1), new DateTime(2026, 1, 1)),
            NewRace(2, "DDD222", new DateTime(2026, 1, 2), new DateTime(2026, 1, 2)),
            NewRace(3, "DDD333", new DateTime(2026, 1, 3), new DateTime(2026, 1, 3)));
        await _db.SaveChangesAsync();

        // Solo hay 3 carreras (1 página de tamaño 10); pedir la página 5 no
        // debe lanzar (Skip/Take con offset fuera de rango es válido en SQL).
        var (items, total) = await _repository.GetPagedAsync(null, 5, 10, CancellationToken.None);

        Assert.Empty(items);
        Assert.Equal(3, total); // Total sigue reflejando el universo filtrado, no 0.
    }

    [Fact]
    public async Task GetPagedAsync_ConFiltroDeJuez_TotalReflejaElConteoFiltradoNoElGlobal()
    {
        _db.Races.AddRange(
            NewRace(1, "EEE111", new DateTime(2026, 1, 1), new DateTime(2026, 1, 1)),  // Accepted -> cuenta
            NewRace(2, "EEE222", new DateTime(2026, 1, 2), new DateTime(2026, 1, 2)),  // sin juez -> no cuenta
            NewRace(3, "EEE333", new DateTime(2026, 1, 3), new DateTime(2026, 1, 3))); // Invited -> no cuenta
        await _db.SaveChangesAsync();

        _db.RaceJudges.AddRange(
            new RaceJudge { RaceId = 1, UserId = 2, Status = RaceJudgeStatus.Accepted },
            new RaceJudge { RaceId = 3, UserId = 2, Status = RaceJudgeStatus.Invited });
        await _db.SaveChangesAsync();

        // Página fuera de rango del universo FILTRADO (1 carrera visible), no
        // del universo global (3 carreras): Total debe ser 1, no 3.
        var (items, total) = await _repository.GetPagedAsync(2, 2, 10, CancellationToken.None);

        Assert.Empty(items);
        Assert.Equal(1, total);
    }
}
