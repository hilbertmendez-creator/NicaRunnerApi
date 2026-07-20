using Moq;
using NicaRunner.Application.Common.Interfaces;
using NicaRunner.Application.Invitations;
using NicaRunner.Domain.Entities;

namespace NicaRunner.Tests;

public class InvitationNotifierTests
{
    private readonly Mock<IDeviceTokenRepository> _deviceTokens = new();
    private readonly Mock<INotificationSender> _pushSender = new();
    private readonly Mock<INotificationSender> _emailSender = new();

    public InvitationNotifierTests()
    {
        _pushSender.Setup(s => s.Channel).Returns(NotificationChannel.Push);
        _emailSender.Setup(s => s.Channel).Returns(NotificationChannel.Email);
    }

    private InvitationNotifier BuildNotifier(params INotificationSender[] extraSenders)
    {
        var senders = new List<INotificationSender> { _pushSender.Object };
        senders.AddRange(extraSenders);
        return new InvitationNotifier(_deviceTokens.Object, senders);
    }

    private static DeviceToken Token(string token, int userId = 20) =>
        new() { UserId = userId, Token = token, Platform = "android" };

    [Fact]
    public async Task NotifyInvitedAsync_UsuarioConUnToken_LlamaAlPushSenderUnaVezConElPayload()
    {
        _deviceTokens.Setup(r => r.GetTokensForUserAsync(20, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<DeviceToken> { Token("tok-1") });
        _pushSender.Setup(s => s.SendAsync(
                It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string?>(), It.IsAny<string?>(),
                It.IsAny<CancellationToken>(), It.IsAny<IReadOnlyDictionary<string, string>?>()))
            .ReturnsAsync(new NotificationSendResult(true, null));

        await BuildNotifier().NotifyInvitedAsync(userId: 20, invitationId: 5, raceId: 7, raceNombre: "Maratón CDMX");

        _pushSender.Verify(s => s.SendAsync(
            "tok-1",
            It.Is<string>(m => m.Contains("Maratón CDMX")),
            It.IsAny<string?>(),
            It.IsAny<string?>(),
            It.IsAny<CancellationToken>(),
            It.Is<IReadOnlyDictionary<string, string>>(d =>
                d["type"] == "invitation" && d["invitationId"] == "5" && d["raceId"] == "7")),
            Times.Once);
    }

    [Fact]
    public async Task NotifyInvitedAsync_UsuarioConVariosTokens_LlamaAlPushSenderUnaVezPorToken()
    {
        _deviceTokens.Setup(r => r.GetTokensForUserAsync(20, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<DeviceToken> { Token("tok-1"), Token("tok-2"), Token("tok-3") });
        _pushSender.Setup(s => s.SendAsync(
                It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string?>(), It.IsAny<string?>(),
                It.IsAny<CancellationToken>(), It.IsAny<IReadOnlyDictionary<string, string>?>()))
            .ReturnsAsync(new NotificationSendResult(true, null));

        await BuildNotifier().NotifyInvitedAsync(userId: 20, invitationId: 5, raceId: 7, raceNombre: "Maratón CDMX");

        _pushSender.Verify(s => s.SendAsync(
            It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string?>(), It.IsAny<string?>(),
            It.IsAny<CancellationToken>(), It.IsAny<IReadOnlyDictionary<string, string>?>()), Times.Exactly(3));
        _pushSender.Verify(s => s.SendAsync("tok-1", It.IsAny<string>(), It.IsAny<string?>(), It.IsAny<string?>(),
            It.IsAny<CancellationToken>(), It.IsAny<IReadOnlyDictionary<string, string>?>()), Times.Once);
        _pushSender.Verify(s => s.SendAsync("tok-2", It.IsAny<string>(), It.IsAny<string?>(), It.IsAny<string?>(),
            It.IsAny<CancellationToken>(), It.IsAny<IReadOnlyDictionary<string, string>?>()), Times.Once);
        _pushSender.Verify(s => s.SendAsync("tok-3", It.IsAny<string>(), It.IsAny<string?>(), It.IsAny<string?>(),
            It.IsAny<CancellationToken>(), It.IsAny<IReadOnlyDictionary<string, string>?>()), Times.Once);
    }

    [Fact]
    public async Task NotifyInvitedAsync_UsuarioSinTokensRegistrados_NoLlamaAlSenderYNoLanza()
    {
        _deviceTokens.Setup(r => r.GetTokensForUserAsync(20, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<DeviceToken>());

        var exception = await Record.ExceptionAsync(() =>
            BuildNotifier().NotifyInvitedAsync(userId: 20, invitationId: 5, raceId: 7, raceNombre: "Maratón CDMX"));

        Assert.Null(exception);
        _pushSender.Verify(s => s.SendAsync(
            It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string?>(), It.IsAny<string?>(),
            It.IsAny<CancellationToken>(), It.IsAny<IReadOnlyDictionary<string, string>?>()), Times.Never);
    }

    [Fact]
    public async Task NotifyInvitedAsync_UnTokenFalla_SigueEnviandoALosDemasYNoLanza()
    {
        _deviceTokens.Setup(r => r.GetTokensForUserAsync(20, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<DeviceToken> { Token("tok-bad"), Token("tok-good") });

        _pushSender.Setup(s => s.SendAsync(
                "tok-bad", It.IsAny<string>(), It.IsAny<string?>(), It.IsAny<string?>(),
                It.IsAny<CancellationToken>(), It.IsAny<IReadOnlyDictionary<string, string>?>()))
            .ThrowsAsync(new InvalidOperationException("token inválido/expirado"));
        _pushSender.Setup(s => s.SendAsync(
                "tok-good", It.IsAny<string>(), It.IsAny<string?>(), It.IsAny<string?>(),
                It.IsAny<CancellationToken>(), It.IsAny<IReadOnlyDictionary<string, string>?>()))
            .ReturnsAsync(new NotificationSendResult(true, null));

        var exception = await Record.ExceptionAsync(() =>
            BuildNotifier().NotifyInvitedAsync(userId: 20, invitationId: 5, raceId: 7, raceNombre: "Maratón CDMX"));

        Assert.Null(exception);
        // Prueba que tok-bad SÍ se intentó (no se saltó) y que, pese a tirar
        // excepción, el loop siguió hasta tok-good -- no que "algo" mandó un
        // push y no lanzó, que sería trivial.
        _pushSender.Verify(s => s.SendAsync("tok-bad", It.IsAny<string>(), It.IsAny<string?>(), It.IsAny<string?>(),
            It.IsAny<CancellationToken>(), It.IsAny<IReadOnlyDictionary<string, string>?>()), Times.Once);
        _pushSender.Verify(s => s.SendAsync("tok-good", It.IsAny<string>(), It.IsAny<string?>(), It.IsAny<string?>(),
            It.IsAny<CancellationToken>(), It.IsAny<IReadOnlyDictionary<string, string>?>()), Times.Once);
    }

    [Fact]
    public async Task NotifyInvitedAsync_UnTokenDevuelveFalloSinLanzar_SigueEnviandoALosDemas()
    {
        // FcmPushSender real nunca lanza -- modela ese caso (falla vía
        // NotificationSendResult(false, ...), no vía excepción) además del
        // caso de excepción defensivo de arriba.
        _deviceTokens.Setup(r => r.GetTokensForUserAsync(20, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<DeviceToken> { Token("tok-bad"), Token("tok-good") });

        _pushSender.Setup(s => s.SendAsync(
                "tok-bad", It.IsAny<string>(), It.IsAny<string?>(), It.IsAny<string?>(),
                It.IsAny<CancellationToken>(), It.IsAny<IReadOnlyDictionary<string, string>?>()))
            .ReturnsAsync(new NotificationSendResult(false, "token inválido/expirado"));
        _pushSender.Setup(s => s.SendAsync(
                "tok-good", It.IsAny<string>(), It.IsAny<string?>(), It.IsAny<string?>(),
                It.IsAny<CancellationToken>(), It.IsAny<IReadOnlyDictionary<string, string>?>()))
            .ReturnsAsync(new NotificationSendResult(true, null));

        await BuildNotifier().NotifyInvitedAsync(userId: 20, invitationId: 5, raceId: 7, raceNombre: "Maratón CDMX");

        _pushSender.Verify(s => s.SendAsync("tok-bad", It.IsAny<string>(), It.IsAny<string?>(), It.IsAny<string?>(),
            It.IsAny<CancellationToken>(), It.IsAny<IReadOnlyDictionary<string, string>?>()), Times.Once);
        _pushSender.Verify(s => s.SendAsync("tok-good", It.IsAny<string>(), It.IsAny<string?>(), It.IsAny<string?>(),
            It.IsAny<CancellationToken>(), It.IsAny<IReadOnlyDictionary<string, string>?>()), Times.Once);
    }

    [Fact]
    public async Task NotifyInvitedAsync_NoHayPushSenderRegistrado_NoLanzaYNoConsultaTokens()
    {
        var notifier = new InvitationNotifier(_deviceTokens.Object, new List<INotificationSender> { _emailSender.Object });

        var exception = await Record.ExceptionAsync(() =>
            notifier.NotifyInvitedAsync(userId: 20, invitationId: 5, raceId: 7, raceNombre: "Maratón CDMX"));

        Assert.Null(exception);
        _deviceTokens.Verify(r => r.GetTokensForUserAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()), Times.Never);
    }
}
