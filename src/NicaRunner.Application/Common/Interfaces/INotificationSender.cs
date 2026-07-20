using NicaRunner.Domain.Entities;

namespace NicaRunner.Application.Common.Interfaces;

public record NotificationSendResult(bool Success, string? ErrorMessage);

/// <summary>
/// Punto de extensión por canal. Cuando existan credenciales reales (SendGrid, WhatsApp
/// Business API), se agrega una implementación concreta en Infrastructure y se reemplaza
/// el registro del stub correspondiente en Program.cs — Application y Api no cambian.
/// </summary>
public interface INotificationSender
{
    NotificationChannel Channel { get; }

    /// <summary>
    /// <paramref name="data"/> es un payload opcional de pares clave-valor (p.ej.
    /// { type, invitationId, raceId } para deep-linking) que los canales que lo
    /// soportan (hoy: Push/FCM vía <c>Message.Data</c>) reenvían al dispositivo tal
    /// cual. Va al final y por defecto null a propósito: canales sin equivalente
    /// (Email, WhatsApp) simplemente lo ignoran, y ningún call site existente que
    /// ya pasa <paramref name="ct"/> posicionalmente se rompe.
    /// </summary>
    Task<NotificationSendResult> SendAsync(
        string destino,
        string mensaje,
        string? subject = null,
        string? html = null,
        CancellationToken ct = default,
        IReadOnlyDictionary<string, string>? data = null);
}
