using FirebaseAdmin;
using FirebaseAdmin.Messaging;
using Google.Apis.Auth.OAuth2;
using Microsoft.Extensions.Options;
using NicaRunner.Application.Common.Interfaces;
using NicaRunner.Domain.Entities;

namespace NicaRunner.Infrastructure.Notifications;

/// <summary>
/// Envía notificaciones push reales vía Firebase Cloud Messaging (FCM). Requiere
/// "Fcm:ServiceAccountJson" configurado (appsettings, user-secrets o variable de
/// entorno FCM__SERVICEACCOUNTJSON) — sin eso, falla honestamente igual que los
/// demás canales sin credenciales.
/// </summary>
public class FcmPushSender(IOptions<FcmOptions> options) : INotificationSender
{
    private readonly FcmOptions _options = options.Value;

    // Guard estático: FirebaseApp.Create solo puede llamarse una vez por
    // proceso para la app por defecto (una segunda llamada lanza excepción).
    // FcmPushSender se resuelve por request (Scoped, igual que los demás
    // senders), así que el guard tiene que sobrevivir a esas instancias.
    private static FirebaseApp? _app;
    private static readonly object InitLock = new();

    public NotificationChannel Channel => NotificationChannel.Push;

    public async Task<NotificationSendResult> SendAsync(
        string destino,
        string mensaje,
        string? subject = null,
        string? html = null,
        CancellationToken ct = default)
    {
        // Corta antes de tocar Firebase: sin token no hay a quién enviarle,
        // y así el caso "sin destino" no depende de tener credenciales.
        if (string.IsNullOrWhiteSpace(destino))
        {
            return new NotificationSendResult(false, "Falta el token del dispositivo destino.");
        }

        if (string.IsNullOrWhiteSpace(_options.ServiceAccountJson))
        {
            return new NotificationSendResult(
                false,
                "Falta configurar Fcm:ServiceAccountJson (ver appsettings.Development.json o user-secrets).");
        }

        try
        {
            EnsureAppInitialized();

            var message = new Message
            {
                // "Token" está marcado obsoleto en el SDK a favor de "Fid"
                // (Firebase Installation ID), pero DeviceToken.Token guarda
                // el registration token clásico de FCM (ver DeviceToken.cs),
                // no un installation ID — este es el campo correcto para eso.
                Token = destino,
                Notification = new Notification
                {
                    Title = subject,
                    Body = mensaje
                },
                Data = new Dictionary<string, string>
                {
                    ["title"] = subject ?? string.Empty,
                    ["body"] = mensaje
                }
            };

            await FirebaseMessaging.DefaultInstance.SendAsync(message, ct);
            return new NotificationSendResult(true, null);
        }
        catch (Exception ex)
        {
            return new NotificationSendResult(false, $"No se pudo enviar la notificación push: {ex.Message}");
        }
    }

    private void EnsureAppInitialized()
    {
        if (_app is not null)
            return;

        lock (InitLock)
        {
            _app ??= FirebaseApp.Create(new AppOptions
            {
                Credential = GoogleCredential.FromJson(_options.ServiceAccountJson)
            });
        }
    }
}
