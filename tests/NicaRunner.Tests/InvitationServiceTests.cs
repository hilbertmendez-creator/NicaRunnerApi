using Moq;
using NicaRunner.Application.Common.Exceptions;
using NicaRunner.Application.Common.Interfaces;
using NicaRunner.Application.Invitations;
using NicaRunner.Domain.Entities;

namespace NicaRunner.Tests;

public class InvitationServiceTests
{
    private readonly Mock<IRaceRepository> _races = new();
    private readonly Mock<IInvitationNotifier> _notifier = new();

    private InvitationService BuildService() => new(_races.Object, _notifier.Object);

    private static Race SomeRace(int id = 1, int adminId = 10) => new()
    {
        Id = id,
        Nombre = "Carrera",
        JoinCode = "ABC123",
        AdminId = adminId,
        FechaCarrera = new DateTime(2026, 8, 1)
    };

    private static RaceJudge SomeJudge(
        int id = 1, int raceId = 1, int userId = 20,
        RaceJudgeStatus status = RaceJudgeStatus.Invited, Race? race = null) => new()
    {
        Id = id,
        RaceId = raceId,
        UserId = userId,
        Status = status,
        Race = race ?? SomeRace(raceId)
    };

    // ---------- InviteAsync ----------

    [Fact]
    public async Task InviteAsync_AdminDuenoInvitaUsuarioSinRaceJudgePrevio_CreaInvitedYLoAgrega()
    {
        var race = SomeRace(adminId: 10);
        _races.Setup(r => r.GetByIdAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync(race);
        _races.Setup(r => r.GetJudgeAsync(1, 20, It.IsAny<CancellationToken>())).ReturnsAsync((RaceJudge?)null);

        RaceJudge? added = null;
        _races.Setup(r => r.AddJudgeAsync(It.IsAny<RaceJudge>(), It.IsAny<CancellationToken>()))
            .Callback<RaceJudge, CancellationToken>((j, _) => added = j)
            .Returns(Task.CompletedTask);

        var dto = await BuildService().InviteAsync(raceId: 1, invitedByUserId: 10, targetUserId: 20);

        Assert.Equal("Invited", dto.Status);
        Assert.Equal(20, dto.UserId);
        Assert.Equal(1, dto.RaceId);
        Assert.NotNull(added);
        Assert.Equal(RaceJudgeStatus.Invited, added!.Status);
        Assert.Equal(10, added.InvitedByUserId);
        _races.Verify(r => r.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
        _notifier.Verify(n => n.NotifyInvitedAsync(20, dto.Id, 1, race.Nombre, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task InviteAsync_UsuarioConInvitacionDeclinedPrevia_LaRelanzaAInvited()
    {
        var race = SomeRace(adminId: 10);
        var judge = SomeJudge(raceId: 1, userId: 20, status: RaceJudgeStatus.Declined, race: race);
        judge.RespondedAt = DateTime.UtcNow.AddDays(-1);

        _races.Setup(r => r.GetByIdAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync(race);
        _races.Setup(r => r.GetJudgeAsync(1, 20, It.IsAny<CancellationToken>())).ReturnsAsync(judge);

        var dto = await BuildService().InviteAsync(raceId: 1, invitedByUserId: 10, targetUserId: 20);

        Assert.Equal("Invited", dto.Status);
        Assert.Null(judge.RespondedAt);
        Assert.Equal(RaceJudgeStatus.Invited, judge.Status);
        _races.Verify(r => r.AddJudgeAsync(It.IsAny<RaceJudge>(), It.IsAny<CancellationToken>()), Times.Never);
        _races.Verify(r => r.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
        _notifier.Verify(n => n.NotifyInvitedAsync(20, judge.Id, 1, race.Nombre, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task InviteAsync_UsuarioNoEsAdminDuenoDeLaCarrera_LanzaForbidden()
    {
        var race = SomeRace(adminId: 10);
        _races.Setup(r => r.GetByIdAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync(race);

        await Assert.ThrowsAsync<ForbiddenException>(
            () => BuildService().InviteAsync(raceId: 1, invitedByUserId: 999, targetUserId: 20));

        _races.Verify(r => r.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
        _notifier.Verify(n => n.NotifyInvitedAsync(
            It.IsAny<int>(), It.IsAny<int>(), It.IsAny<int>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task InviteAsync_CarreraInexistente_LanzaNotFound()
    {
        _races.Setup(r => r.GetByIdAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync((Race?)null);

        await Assert.ThrowsAsync<NotFoundException>(
            () => BuildService().InviteAsync(raceId: 1, invitedByUserId: 10, targetUserId: 20));
    }

    [Fact]
    public async Task InviteAsync_UsuarioYaInvitedPendiente_EsIdempotenteYNoReiniciaInvitedAt()
    {
        var race = SomeRace(adminId: 10);
        var originalInvitedAt = DateTime.UtcNow.AddDays(-2);
        var judge = SomeJudge(raceId: 1, userId: 20, status: RaceJudgeStatus.Invited, race: race);
        judge.InvitedAt = originalInvitedAt;

        _races.Setup(r => r.GetByIdAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync(race);
        _races.Setup(r => r.GetJudgeAsync(1, 20, It.IsAny<CancellationToken>())).ReturnsAsync(judge);

        var dto = await BuildService().InviteAsync(raceId: 1, invitedByUserId: 10, targetUserId: 20);

        Assert.Equal("Invited", dto.Status);
        Assert.Equal(originalInvitedAt, judge.InvitedAt);
        _races.Verify(r => r.AddJudgeAsync(It.IsAny<RaceJudge>(), It.IsAny<CancellationToken>()), Times.Never);
        // No hubo transición de estado real (ya estaba Invited) -- no se renotifica.
        _notifier.Verify(n => n.NotifyInvitedAsync(
            It.IsAny<int>(), It.IsAny<int>(), It.IsAny<int>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task InviteAsync_UsuarioYaAccepted_NoLoDegradaAInvitedNiTocaTimestamps()
    {
        var race = SomeRace(adminId: 10);
        var judge = SomeJudge(raceId: 1, userId: 20, status: RaceJudgeStatus.Accepted, race: race);
        // Simula un aceptado real: InvitedAt/RespondedAt ya tienen valores de
        // la aceptación original -- si InviteAsync los tocara (aunque sea sin
        // cambiar Status), esta invitación "ya resuelta" perdería su historial.
        var originalInvitedAt = DateTime.UtcNow.AddDays(-5);
        var originalRespondedAt = DateTime.UtcNow.AddDays(-4);
        judge.InvitedAt = originalInvitedAt;
        judge.RespondedAt = originalRespondedAt;

        _races.Setup(r => r.GetByIdAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync(race);
        _races.Setup(r => r.GetJudgeAsync(1, 20, It.IsAny<CancellationToken>())).ReturnsAsync(judge);

        var dto = await BuildService().InviteAsync(raceId: 1, invitedByUserId: 10, targetUserId: 20);

        Assert.Equal("Accepted", dto.Status);
        Assert.Equal(RaceJudgeStatus.Accepted, judge.Status);
        Assert.Equal(originalInvitedAt, judge.InvitedAt);
        Assert.Equal(originalRespondedAt, judge.RespondedAt);
        Assert.Equal(originalRespondedAt, dto.RespondedAt);
        _races.Verify(r => r.AddJudgeAsync(It.IsAny<RaceJudge>(), It.IsAny<CancellationToken>()), Times.Never);
        // Ya estaba Accepted -- no hubo transición a Invited, no se notifica.
        _notifier.Verify(n => n.NotifyInvitedAsync(
            It.IsAny<int>(), It.IsAny<int>(), It.IsAny<int>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    // ---------- GetJudgesForRaceAsync ----------

    [Fact]
    public async Task GetJudgesForRaceAsync_AdminDueno_DevuelveTodosLosEstados()
    {
        var race = SomeRace(adminId: 10);
        var judges = new List<RaceJudge>
        {
            SomeJudge(id: 1, raceId: 1, userId: 20, status: RaceJudgeStatus.Invited, race: race),
            SomeJudge(id: 2, raceId: 1, userId: 21, status: RaceJudgeStatus.Accepted, race: race),
            SomeJudge(id: 3, raceId: 1, userId: 22, status: RaceJudgeStatus.Declined, race: race),
        };
        _races.Setup(r => r.GetByIdAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync(race);
        _races.Setup(r => r.GetJudgesForRaceAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync(judges);

        var result = await BuildService().GetJudgesForRaceAsync(1, callerUserId: 10);

        Assert.Equal(3, result.Count);
        Assert.Contains(result, d => d.Status == "Invited");
        Assert.Contains(result, d => d.Status == "Accepted");
        Assert.Contains(result, d => d.Status == "Declined");
    }

    [Fact]
    public async Task GetJudgesForRaceAsync_NoEsAdminDueno_LanzaForbidden()
    {
        var race = SomeRace(adminId: 10);
        _races.Setup(r => r.GetByIdAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync(race);

        await Assert.ThrowsAsync<ForbiddenException>(
            () => BuildService().GetJudgesForRaceAsync(1, callerUserId: 999));
    }

    [Fact]
    public async Task GetJudgesForRaceAsync_CarreraInexistente_LanzaNotFound()
    {
        _races.Setup(r => r.GetByIdAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync((Race?)null);

        await Assert.ThrowsAsync<NotFoundException>(
            () => BuildService().GetJudgesForRaceAsync(1, callerUserId: 10));
    }

    // ---------- GetPendingForUserAsync ----------

    [Fact]
    public async Task GetPendingForUserAsync_FiltraPorUsuarioYPorStatusInvited()
    {
        var race = SomeRace(id: 1, adminId: 10);
        var pending = new List<RaceJudge>
        {
            SomeJudge(id: 5, raceId: 1, userId: 20, status: RaceJudgeStatus.Invited, race: race),
        };
        _races.Setup(r => r.GetPendingForUserAsync(20, It.IsAny<CancellationToken>())).ReturnsAsync(pending);

        var result = await BuildService().GetPendingForUserAsync(20);

        Assert.Single(result);
        Assert.Equal(20, result[0].UserId);
        Assert.Equal("Invited", result[0].Status);
        Assert.Equal(race.Nombre, result[0].RaceNombre);
    }

    [Fact]
    public async Task GetPendingForUserAsync_SinPendientes_DevuelveListaVacia()
    {
        _races.Setup(r => r.GetPendingForUserAsync(20, It.IsAny<CancellationToken>())).ReturnsAsync(new List<RaceJudge>());

        var result = await BuildService().GetPendingForUserAsync(20);

        Assert.Empty(result);
    }

    // ---------- AcceptAsync ----------

    [Fact]
    public async Task AcceptAsync_DuenoDeLaInvitacion_LaAcepta()
    {
        var judge = SomeJudge(id: 1, raceId: 1, userId: 20, status: RaceJudgeStatus.Invited);
        _races.Setup(r => r.GetJudgeByIdAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync(judge);

        var dto = await BuildService().AcceptAsync(1, userId: 20);

        Assert.Equal("Accepted", dto.Status);
        Assert.NotNull(judge.RespondedAt);
        _races.Verify(r => r.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task AcceptAsync_OtroUsuarioIntentaAceptarInvitacionAjena_LanzaForbidden()
    {
        var judge = SomeJudge(id: 1, raceId: 1, userId: 20, status: RaceJudgeStatus.Invited);
        _races.Setup(r => r.GetJudgeByIdAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync(judge);

        await Assert.ThrowsAsync<ForbiddenException>(() => BuildService().AcceptAsync(1, userId: 999));

        Assert.Equal(RaceJudgeStatus.Invited, judge.Status);
        _races.Verify(r => r.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task AcceptAsync_InvitacionInexistente_LanzaNotFound()
    {
        _races.Setup(r => r.GetJudgeByIdAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync((RaceJudge?)null);

        await Assert.ThrowsAsync<NotFoundException>(() => BuildService().AcceptAsync(1, userId: 20));
    }

    // ---------- DeclineAsync ----------

    [Fact]
    public async Task DeclineAsync_DuenoDeLaInvitacion_LaDeclina()
    {
        var judge = SomeJudge(id: 1, raceId: 1, userId: 20, status: RaceJudgeStatus.Invited);
        _races.Setup(r => r.GetJudgeByIdAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync(judge);

        var dto = await BuildService().DeclineAsync(1, userId: 20);

        Assert.Equal("Declined", dto.Status);
        Assert.NotNull(judge.RespondedAt);
    }

    [Fact]
    public async Task DeclineAsync_OtroUsuarioIntentaDeclinarInvitacionAjena_LanzaForbidden()
    {
        var judge = SomeJudge(id: 1, raceId: 1, userId: 20, status: RaceJudgeStatus.Invited);
        _races.Setup(r => r.GetJudgeByIdAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync(judge);

        await Assert.ThrowsAsync<ForbiddenException>(() => BuildService().DeclineAsync(1, userId: 999));

        Assert.Equal(RaceJudgeStatus.Invited, judge.Status);
        _races.Verify(r => r.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task DeclineAsync_InvitacionInexistente_LanzaNotFound()
    {
        _races.Setup(r => r.GetJudgeByIdAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync((RaceJudge?)null);

        await Assert.ThrowsAsync<NotFoundException>(() => BuildService().DeclineAsync(1, userId: 20));
    }

    [Fact]
    public async Task DeclineAsync_LuegoInviteAsync_VuelveAInvited_FlujoIntegracion()
    {
        // Integration-style: decline y luego una nueva invitación del mismo
        // admin deben relanzar la MISMA fila de RaceJudge a Invited (Reinvite),
        // no crear una segunda -- el índice único (RaceId, UserId) de la BD
        // real exige exactamente este comportamiento.
        var race = SomeRace(id: 1, adminId: 10);
        var judge = SomeJudge(id: 1, raceId: 1, userId: 20, status: RaceJudgeStatus.Invited, race: race);
        _races.Setup(r => r.GetJudgeByIdAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync(judge);
        _races.Setup(r => r.GetByIdAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync(race);
        _races.Setup(r => r.GetJudgeAsync(1, 20, It.IsAny<CancellationToken>())).ReturnsAsync(judge);

        var service = BuildService();

        var declined = await service.DeclineAsync(1, userId: 20);
        Assert.Equal("Declined", declined.Status);

        var reinvited = await service.InviteAsync(raceId: 1, invitedByUserId: 10, targetUserId: 20);

        Assert.Equal("Invited", reinvited.Status);
        Assert.Null(judge.RespondedAt);
        _races.Verify(r => r.AddJudgeAsync(It.IsAny<RaceJudge>(), It.IsAny<CancellationToken>()), Times.Never);
        _notifier.Verify(n => n.NotifyInvitedAsync(20, judge.Id, 1, race.Nombre, It.IsAny<CancellationToken>()), Times.Once);
    }
}
