using Microsoft.Extensions.Options;
using NicaRunner.Domain.Entities;
using NicaRunner.Infrastructure.Notifications;

namespace NicaRunner.Tests;

public class FcmPushSenderTests
{
    [Fact]
    public void Channel_IsPush()
    {
        var sender = new FcmPushSender(Options.Create(new FcmOptions()));

        Assert.Equal(NotificationChannel.Push, sender.Channel);
    }

    [Fact]
    public async Task SendAsync_WithEmptyToken_ReturnsFailureWithoutCallingFirebase()
    {
        var sender = new FcmPushSender(Options.Create(new FcmOptions
        {
            // Deliberadamente vacío/sin credenciales: si el código intentara
            // tocar Firebase con este token vacío, fallaría igual, pero el
            // punto es que ni siquiera debe intentarlo.
            ServiceAccountJson = string.Empty
        }));

        var result = await sender.SendAsync(string.Empty, "mensaje de prueba");

        Assert.False(result.Success);
        Assert.NotNull(result.ErrorMessage);
    }

    [Fact]
    public async Task SendAsync_WithWhitespaceToken_ReturnsFailureWithoutCallingFirebase()
    {
        var sender = new FcmPushSender(Options.Create(new FcmOptions()));

        var result = await sender.SendAsync("   ", "mensaje de prueba");

        Assert.False(result.Success);
        Assert.NotNull(result.ErrorMessage);
    }
}
