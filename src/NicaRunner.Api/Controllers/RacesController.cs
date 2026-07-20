using System.Security.Claims;
using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NicaRunner.Application.Common;
using NicaRunner.Application.Invitations;
using NicaRunner.Application.Invitations.Dtos;
using NicaRunner.Application.Races;
using NicaRunner.Application.Races.Dtos;
using NicaRunner.Domain.Entities;

namespace NicaRunner.Api.Controllers;

[ApiController]
[ApiVersion("1.0")]
[Route("api/races")]
[Route("api/v{version:apiVersion}/races")]
[Authorize]
public class RacesController(IRaceService raceService, IInvitationService invitationService) : ControllerBase
{
    [HttpPost]
    [Authorize(Roles = nameof(UserRole.Administrador))]
    public async Task<ActionResult<RaceDto>> Create(CreateRaceRequest request, CancellationToken ct)
    {
        var race = await raceService.CreateAsync(request, GetUserId(), ct);
        return CreatedAtAction(nameof(GetById), new { raceId = race.Id }, race);
    }

    /// <summary>
    /// Lista paginada de carreras, filtrada por rol: Administrador recibe
    /// todas las carreras; Capturista solo recibe aquellas donde tiene una
    /// invitación de juez con Status == Accepted. Ordenadas por FechaCarrera
    /// desc (desempate CreatedAt desc).
    /// </summary>
    /// <param name="page">Número de página, base 1 (default 1).</param>
    /// <param name="pageSize">Tamaño de página, 1-50 (default 10).</param>
    [HttpGet]
    public async Task<ActionResult<PagedResult<RaceDto>>> GetAll(
        [FromQuery] int page = 1, [FromQuery] int pageSize = 10, CancellationToken ct = default)
    {
        pageSize = Math.Clamp(pageSize, 1, 50);
        return Ok(await raceService.GetPagedForUserAsync(GetUserId(), GetRole(), Math.Max(page, 1), pageSize, ct));
    }

    [HttpGet("{raceId:int}")]
    public async Task<ActionResult<RaceDto>> GetById(int raceId, CancellationToken ct) =>
        Ok(await raceService.GetByIdAsync(raceId, ct));

    [HttpPut("{raceId:int}")]
    [Authorize(Roles = nameof(UserRole.Administrador))]
    public async Task<ActionResult<RaceDto>> Update(int raceId, UpdateRaceRequest request, CancellationToken ct) =>
        Ok(await raceService.UpdateAsync(raceId, request, ct));

    [HttpDelete("{raceId:int}")]
    [Authorize(Roles = nameof(UserRole.Administrador))]
    public async Task<IActionResult> Delete(int raceId, CancellationToken ct)
    {
        await raceService.DeleteAsync(raceId, ct);
        return NoContent();
    }

    [HttpPost("{raceId:int}/start")]
    public async Task<ActionResult<RaceDto>> Start(int raceId, CancellationToken ct) =>
        Ok(await raceService.StartAsync(raceId, GetUserId(), ct));

    [HttpPost("join")]
    public async Task<ActionResult<RaceDto>> Join(JoinByCodeRequest request, CancellationToken ct) =>
        Ok(await raceService.JoinByCodeAsync(request, GetUserId(), ct));

    /// <summary>
    /// Invita (o relanza una invitación Declined de) un usuario como juez de
    /// esta carrera. Solo el Administrador dueño de la carrera puede invitar.
    /// </summary>
    [HttpPost("{raceId:int}/invitations")]
    [Authorize(Roles = nameof(UserRole.Administrador))]
    public async Task<ActionResult<InvitationDto>> InviteJudge(int raceId, InviteJudgeRequest request, CancellationToken ct) =>
        Ok(await invitationService.InviteAsync(raceId, GetUserId(), request.UserId, ct));

    /// <summary>
    /// Lista todos los RaceJudge de esta carrera (cualquier estado). Solo el
    /// Administrador dueño de la carrera puede verla.
    /// </summary>
    [HttpGet("{raceId:int}/judges")]
    [Authorize(Roles = nameof(UserRole.Administrador))]
    public async Task<ActionResult<IReadOnlyList<InvitationDto>>> GetJudges(int raceId, CancellationToken ct) =>
        Ok(await invitationService.GetJudgesForRaceAsync(raceId, GetUserId(), ct));

    private int GetUserId() => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    private UserRole GetRole() => Enum.Parse<UserRole>(User.FindFirstValue(ClaimTypes.Role)!);
}
