using NicaRunner.Application.Common.Exceptions;
using NicaRunner.Application.Common.Interfaces;
using NicaRunner.Application.Invitations.Dtos;
using NicaRunner.Domain.Entities;

namespace NicaRunner.Application.Invitations;

public class InvitationService(IRaceRepository raceRepository, IInvitationNotifier invitationNotifier) : IInvitationService
{
    public async Task<InvitationDto> InviteAsync(int raceId, int invitedByUserId, int targetUserId, CancellationToken ct = default)
    {
        var race = await GetRaceOrThrowAsync(raceId, ct);
        if (race.AdminId != invitedByUserId)
            throw new ForbiddenException("No tienes permiso para invitar jueces a esta carrera.");

        var judge = await raceRepository.GetJudgeAsync(raceId, targetUserId, ct);
        var transitionedToInvited = false;
        if (judge is null)
        {
            judge = new RaceJudge { RaceId = raceId, UserId = targetUserId, InvitedByUserId = invitedByUserId };
            await raceRepository.AddJudgeAsync(judge, ct);
            transitionedToInvited = true;
        }
        else if (judge.Status == RaceJudgeStatus.Declined)
        {
            judge.Reinvite();
            judge.InvitedByUserId = invitedByUserId;
            transitionedToInvited = true;
        }
        // Si ya está Invited o Accepted: no-op idempotente. Relanzar una
        // invitación ya pendiente no debe reiniciar InvitedAt, e invitar a
        // alguien que ya aceptó no debe degradarlo de vuelta a Invited (el
        // admin puede no saber el estado exacto al invitar -- p.ej. reintenta
        // tras un timeout de red, o invita desde una lista desactualizada).
        // Ver InvitationServiceTests para los casos cubiertos. Tampoco se
        // renotifica en estos casos: no hubo transición de estado real.

        await raceRepository.SaveChangesAsync(ct);

        if (transitionedToInvited)
            await invitationNotifier.NotifyInvitedAsync(targetUserId, judge.Id, raceId, race.Nombre, ct);

        return ToDto(judge, race);
    }

    public async Task<IReadOnlyList<InvitationDto>> GetJudgesForRaceAsync(int raceId, int callerUserId, CancellationToken ct = default)
    {
        var race = await GetRaceOrThrowAsync(raceId, ct);
        if (race.AdminId != callerUserId)
            throw new ForbiddenException("No tienes permiso para ver los jueces de esta carrera.");

        var judges = await raceRepository.GetJudgesForRaceAsync(raceId, ct);
        return judges.Select(j => ToDto(j, race)).ToList();
    }

    public async Task<IReadOnlyList<InvitationDto>> GetPendingForUserAsync(int userId, CancellationToken ct = default)
    {
        var judges = await raceRepository.GetPendingForUserAsync(userId, ct);
        return judges.Select(j => ToDto(j, j.Race)).ToList();
    }

    public async Task<InvitationDto> AcceptAsync(int invitationId, int userId, CancellationToken ct = default)
    {
        var judge = await GetJudgeOrThrowAsync(invitationId, ct);
        if (judge.UserId != userId)
            throw new ForbiddenException("Esta invitación no te pertenece.");

        judge.Accept();
        await raceRepository.SaveChangesAsync(ct);
        return ToDto(judge, judge.Race);
    }

    public async Task<InvitationDto> DeclineAsync(int invitationId, int userId, CancellationToken ct = default)
    {
        var judge = await GetJudgeOrThrowAsync(invitationId, ct);
        if (judge.UserId != userId)
            throw new ForbiddenException("Esta invitación no te pertenece.");

        judge.Decline();
        await raceRepository.SaveChangesAsync(ct);
        return ToDto(judge, judge.Race);
    }

    private async Task<Race> GetRaceOrThrowAsync(int raceId, CancellationToken ct) =>
        await raceRepository.GetByIdAsync(raceId, ct)
            ?? throw new NotFoundException($"No existe la carrera con id {raceId}.");

    private async Task<RaceJudge> GetJudgeOrThrowAsync(int invitationId, CancellationToken ct) =>
        await raceRepository.GetJudgeByIdAsync(invitationId, ct)
            ?? throw new NotFoundException($"No existe la invitación con id {invitationId}.");

    private static InvitationDto ToDto(RaceJudge judge, Race race) => new(
        judge.Id, judge.RaceId, race.Nombre, race.FechaCarrera,
        judge.UserId, judge.Status.ToString(), judge.InvitedAt, judge.RespondedAt);
}
