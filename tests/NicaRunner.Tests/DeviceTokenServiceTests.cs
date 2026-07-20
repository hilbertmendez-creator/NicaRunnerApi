using Moq;
using NicaRunner.Application.Common.Interfaces;
using NicaRunner.Application.Devices;
using NicaRunner.Domain.Entities;

namespace NicaRunner.Tests;

public class DeviceTokenServiceTests
{
    private readonly Mock<IDeviceTokenRepository> _repository = new();

    private DeviceTokenService BuildService() => new(_repository.Object);

    [Fact]
    public async Task RegisterAsync_TokenNuevo_LoInserta()
    {
        _repository.Setup(r => r.GetByTokenAsync("tok-1", It.IsAny<CancellationToken>())).ReturnsAsync((DeviceToken?)null);

        await BuildService().RegisterAsync(7, "tok-1", "android");

        _repository.Verify(r => r.AddAsync(It.Is<DeviceToken>(t =>
            t.UserId == 7 && t.Token == "tok-1" && t.Platform == "android"), It.IsAny<CancellationToken>()), Times.Once);
        _repository.Verify(r => r.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task RegisterAsync_TokenExistenteMismoUsuario_ActualizaLastSeenAtSinDuplicar()
    {
        var existing = new DeviceToken
        {
            Id = 1,
            UserId = 7,
            Token = "tok-1",
            Platform = "android",
            LastSeenAt = DateTime.UtcNow.AddDays(-1)
        };
        _repository.Setup(r => r.GetByTokenAsync("tok-1", It.IsAny<CancellationToken>())).ReturnsAsync(existing);

        var before = existing.LastSeenAt;
        await BuildService().RegisterAsync(7, "tok-1", "android");

        Assert.True(existing.LastSeenAt > before);
        _repository.Verify(r => r.AddAsync(It.IsAny<DeviceToken>(), It.IsAny<CancellationToken>()), Times.Never);
        _repository.Verify(r => r.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task RegisterAsync_TokenExistenteDeOtroUsuario_ReasignaUserIdSinDuplicar()
    {
        // Caso típico: dispositivo compartido/reseteado, otro usuario inicia sesión
        // con el mismo token FCM que antes apuntaba a otro UserId.
        var existing = new DeviceToken { Id = 1, UserId = 3, Token = "tok-1", Platform = "android" };
        _repository.Setup(r => r.GetByTokenAsync("tok-1", It.IsAny<CancellationToken>())).ReturnsAsync(existing);

        await BuildService().RegisterAsync(9, "tok-1", "android");

        Assert.Equal(9, existing.UserId);
        _repository.Verify(r => r.AddAsync(It.IsAny<DeviceToken>(), It.IsAny<CancellationToken>()), Times.Never);
        _repository.Verify(r => r.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }
}
