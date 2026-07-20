using System.ComponentModel.DataAnnotations;

namespace NicaRunner.Application.Invitations.Dtos;

public record InviteJudgeRequest([Required] int UserId);
