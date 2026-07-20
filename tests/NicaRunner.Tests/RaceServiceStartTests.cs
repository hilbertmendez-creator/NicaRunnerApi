using Moq;
using NicaRunner.Application.Common.Exceptions;
using NicaRunner.Application.Common.Interfaces;
using NicaRunner.Application.Races;
using NicaRunner.Domain.Entities;

namespace NicaRunner.Tests;

public class RaceServiceStartTests
{
    private readonly Mock<IRaceRepository> _races = new();
    private readonly Mock<IRaceCategoryRepository> _raceCategories = new();
    private readonly Mock<ICategoryRepository> _categories = new();

    private RaceService BuildService() =>
        new(_races.Object, _raceCategories.Object, _categories.Object);

    private static Race SomeRace(int id = 1, int adminId = 10) => new()
    {
        Id = id,
        Nombre = "Carrera",
        JoinCode = "ABC123",
        AdminId = adminId,
        Estado = RaceStatus.Planeada
    };

    [Fact]
    public async Task StartAsync_AdminDuenoDeLaCarrera_LaInicia()
    {
        var race = SomeRace(adminId: 10);
        _races.Setup(r => r.GetByIdAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync(race);

        var dto = await BuildService().StartAsync(1, userId: 10);

        Assert.Equal(RaceStatus.EnCurso, dto.Estado);
        _races.Verify(r => r.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task StartAsync_CapturistaConStatusAccepted_LaInicia()
    {
        var race = SomeRace(adminId: 10);
        _races.Setup(r => r.GetByIdAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync(race);
        _races.Setup(r => r.IsAcceptedJudgeAsync(1, 20, It.IsAny<CancellationToken>())).ReturnsAsync(true);

        var dto = await BuildService().StartAsync(1, userId: 20);

        Assert.Equal(RaceStatus.EnCurso, dto.Estado);
        _races.Verify(r => r.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task StartAsync_CapturistaConStatusInvited_LanzaForbidden()
    {
        var race = SomeRace(adminId: 10);
        _races.Setup(r => r.GetByIdAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync(race);
        _races.Setup(r => r.IsAcceptedJudgeAsync(1, 20, It.IsAny<CancellationToken>())).ReturnsAsync(false);

        await Assert.ThrowsAsync<ForbiddenException>(() => BuildService().StartAsync(1, userId: 20));

        _races.Verify(r => r.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task StartAsync_CapturistaConStatusDeclined_LanzaForbidden()
    {
        var race = SomeRace(adminId: 10);
        _races.Setup(r => r.GetByIdAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync(race);
        _races.Setup(r => r.IsAcceptedJudgeAsync(1, 20, It.IsAny<CancellationToken>())).ReturnsAsync(false);

        await Assert.ThrowsAsync<ForbiddenException>(() => BuildService().StartAsync(1, userId: 20));

        _races.Verify(r => r.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task StartAsync_UsuarioSinRelacionConLaCarrera_LanzaForbidden()
    {
        var race = SomeRace(adminId: 10);
        _races.Setup(r => r.GetByIdAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync(race);
        _races.Setup(r => r.IsAcceptedJudgeAsync(1, 99, It.IsAny<CancellationToken>())).ReturnsAsync(false);

        await Assert.ThrowsAsync<ForbiddenException>(() => BuildService().StartAsync(1, userId: 99));

        _races.Verify(r => r.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task StartAsync_CarreraInexistente_LanzaNotFound()
    {
        _races.Setup(r => r.GetByIdAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync((Race?)null);

        await Assert.ThrowsAsync<NotFoundException>(() => BuildService().StartAsync(1, userId: 10));
    }
}
