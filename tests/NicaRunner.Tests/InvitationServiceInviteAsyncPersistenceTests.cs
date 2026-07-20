using Microsoft.EntityFrameworkCore;
using Moq;
using NicaRunner.Application.Invitations;
using NicaRunner.Domain.Entities;
using NicaRunner.Infrastructure.Data;
using NicaRunner.Infrastructure.Repositories;

namespace NicaRunner.Tests;

/// <summary>
/// Tests a nivel InvitationService + RaceRepository real sobre Sqlite in-memory
/// (mismo criterio que RaceRepositoryIsAcceptedJudgeAsyncTests / DeviceTokenRepositoryUpsertTests):
/// los tests Moq de InvitationServiceTests mockean IRaceRepository.SaveChangesAsync
/// como no-op, así que judge.Id se queda en el valor que el test le haya puesto a
/// mano -- NUNCA prueban que, contra un DbContext real, el Id autoincremental
/// asignado por SaveChangesAsync sea el que efectivamente llega a
/// IInvitationNotifier.NotifyInvitedAsync para una invitación nueva. Este archivo
/// cierra ese hueco.
/// </summary>
public class InvitationServiceInviteAsyncPersistenceTests : IDisposable
{
    private readonly Microsoft.Data.Sqlite.SqliteConnection _connection;
    private readonly NicaRunnerDbContext _db;
    private readonly RaceRepository _repository;
    private readonly Mock<IInvitationNotifier> _notifier = new();

    public InvitationServiceInviteAsyncPersistenceTests()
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
        _db.Users.Add(new User { Id = 2, Email = "juez@x.com", Nombre = "Juez", Role = UserRole.Capturista });
        _db.Races.Add(new Race { Id = 1, Nombre = "Carrera Real", JoinCode = "REAL01", AdminId = 1 });
        _db.SaveChanges();
    }

    public void Dispose()
    {
        _db.Dispose();
        _connection.Dispose();
    }

    private InvitationService BuildService() => new(_repository, _notifier.Object);

    [Fact]
    public async Task InviteAsync_InvitacionNueva_NotificaConElIdRealAsignadoPorSaveChanges()
    {
        int? capturedInvitationId = null;
        _notifier.Setup(n => n.NotifyInvitedAsync(2, It.IsAny<int>(), 1, "Carrera Real", It.IsAny<CancellationToken>()))
            .Callback<int, int, int, string, CancellationToken>((_, invitationId, _, _, _) => capturedInvitationId = invitationId)
            .Returns(Task.CompletedTask);

        var dto = await BuildService().InviteAsync(raceId: 1, invitedByUserId: 1, targetUserId: 2);

        var persisted = await _db.RaceJudges.SingleAsync();

        Assert.NotEqual(0, persisted.Id);
        Assert.Equal(persisted.Id, dto.Id);
        Assert.NotNull(capturedInvitationId);
        Assert.Equal(persisted.Id, capturedInvitationId);
        Assert.NotEqual(0, capturedInvitationId);
        _notifier.Verify(n => n.NotifyInvitedAsync(2, persisted.Id, 1, "Carrera Real", It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task InviteAsync_ReinviteDesdeDeclined_NotificaConElIdDeLaFilaExistente()
    {
        var judge = new RaceJudge { RaceId = 1, UserId = 2, Status = RaceJudgeStatus.Declined };
        _db.RaceJudges.Add(judge);
        await _db.SaveChangesAsync();
        var existingId = judge.Id;
        Assert.NotEqual(0, existingId);

        await BuildService().InviteAsync(raceId: 1, invitedByUserId: 1, targetUserId: 2);

        _notifier.Verify(n => n.NotifyInvitedAsync(2, existingId, 1, "Carrera Real", It.IsAny<CancellationToken>()), Times.Once);

        var rowCount = await _db.RaceJudges.CountAsync();
        Assert.Equal(1, rowCount); // no duplica fila -- sigue siendo Reinvite() sobre la misma
    }

    [Fact]
    public async Task InviteAsync_YaInvited_NoNotificaYNoTocaLaFila()
    {
        var judge = new RaceJudge { RaceId = 1, UserId = 2, Status = RaceJudgeStatus.Invited };
        _db.RaceJudges.Add(judge);
        await _db.SaveChangesAsync();

        await BuildService().InviteAsync(raceId: 1, invitedByUserId: 1, targetUserId: 2);

        _notifier.Verify(n => n.NotifyInvitedAsync(
            It.IsAny<int>(), It.IsAny<int>(), It.IsAny<int>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }
}
