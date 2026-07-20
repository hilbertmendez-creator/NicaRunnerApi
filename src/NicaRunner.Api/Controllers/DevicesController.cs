using System.Security.Claims;
using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NicaRunner.Application.Devices;
using NicaRunner.Application.Devices.Dtos;

namespace NicaRunner.Api.Controllers;

[ApiController]
[ApiVersion("1.0")]
[Route("api/devices")]
[Route("api/v{version:apiVersion}/devices")]
[Authorize]
public class DevicesController(IDeviceTokenService deviceTokenService) : ControllerBase
{
    /// <summary>Registra/actualiza el token FCM del dispositivo del usuario autenticado.</summary>
    [HttpPost]
    public async Task<IActionResult> Register(RegisterDeviceRequest request, CancellationToken ct)
    {
        await deviceTokenService.RegisterAsync(GetUserId(), request.Token, request.Platform, ct);
        return NoContent();
    }

    private int GetUserId() => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
}
