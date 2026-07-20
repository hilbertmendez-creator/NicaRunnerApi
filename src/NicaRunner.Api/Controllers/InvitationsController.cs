using System.Security.Claims;
using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NicaRunner.Application.Invitations;
using NicaRunner.Application.Invitations.Dtos;

namespace NicaRunner.Api.Controllers;

[ApiController]
[ApiVersion("1.0")]
[Route("api/invitations")]
[Route("api/v{version:apiVersion}/invitations")]
[Authorize]
public class InvitationsController(IInvitationService invitationService) : ControllerBase
{
    /// <summary>
    /// Invitaciones propias del usuario autenticado. Hoy el único valor
    /// soportado de <paramref name="status"/> es "pending" (default), que
    /// devuelve las invitaciones con Status == Invited.
    /// </summary>
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<InvitationDto>>> GetMine(
        [FromQuery] string status = "pending", CancellationToken ct = default) =>
        Ok(await invitationService.GetPendingForUserAsync(GetUserId(), ct));

    /// <summary>Acepta una invitación propia a ser juez de una carrera.</summary>
    [HttpPost("{id:int}/accept")]
    public async Task<ActionResult<InvitationDto>> Accept(int id, CancellationToken ct) =>
        Ok(await invitationService.AcceptAsync(id, GetUserId(), ct));

    /// <summary>Declina una invitación propia a ser juez de una carrera.</summary>
    [HttpPost("{id:int}/decline")]
    public async Task<ActionResult<InvitationDto>> Decline(int id, CancellationToken ct) =>
        Ok(await invitationService.DeclineAsync(id, GetUserId(), ct));

    private int GetUserId() => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
}
