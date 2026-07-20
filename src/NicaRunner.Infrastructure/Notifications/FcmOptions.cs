namespace NicaRunner.Infrastructure.Notifications;

public class FcmOptions
{
    /// <summary>
    /// JSON completo de la service account de Firebase (Project Settings →
    /// Service accounts → Generate new private key), tal cual — sin escapar
    /// a mano. Se carga desde appsettings, user-secrets o variable de entorno
    /// FCM__SERVICEACCOUNTJSON.
    /// </summary>
    public string ServiceAccountJson { get; set; } = string.Empty;
}
