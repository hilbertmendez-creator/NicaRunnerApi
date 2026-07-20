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
        CancellationToken ct = default,
        IReadOnlyDictionary<string, string>? data = null)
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
                Data = BuildData(subject, mensaje, data)
            };

            await FirebaseMessaging.DefaultInstance.SendAsync(message, ct);
            return new NotificationSendResult(true, null);
        }
        catch (Exception ex)
        {
            return new NotificationSendResult(false, $"No se pudo enviar la notificación push: {ex.Message}");
        }
    }

    // title/body van siempre (los consume la bandeja de notificaciones del SO);
    // lo que venga en "data" (p.ej. type/invitationId/raceId para deep-linking)
    // se agrega encima -- si algún día colisiona una clave, el payload del
    // llamador gana, porque es más específico que el título/cuerpo genéricos.
    private static Dictionary<string, string> BuildData(
        string? subject, string mensaje, IReadOnlyDictionary<string, string>? data)
    {
        var result = new Dictionary<string, string>
        {
            ["title"] = subject ?? string.Empty,
            ["body"] = mensaje
        };

        if (data is not null)
        {
            foreach (var (key, value) in data)
                result[key] = value;
        }

        return result;
    }

    // Sin fast-path sin lock a propósito: SendAsync no es un hot loop (como
    // mucho, unos pocos envíos por minuto), así que el costo de un lock
    // no contendido en cada llamada es despreciable frente a la llamada de
    // red real. A cambio, TODO acceso a _app queda dentro del lock — sin
    // eso, quedaría un double-checked-locking clásico, donde la lectura sin
    // lock del fast-path depende de garantías del memory model de .NET que,
    // aunque en la práctica sostienen esto, no son la garantía formal que
    // uno quiere para un recurso compartido en un path de producción.
    private void EnsureAppInitialized()
    {
        lock (InitLock)
        {
            _app ??= FirebaseApp.Create(new AppOptions
            {
                Credential = GoogleCredential.FromJson(_options.ServiceAccountJson)
            });
        }
    }
}
