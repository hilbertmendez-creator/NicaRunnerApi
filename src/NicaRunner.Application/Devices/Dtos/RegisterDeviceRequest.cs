using System.ComponentModel.DataAnnotations;

namespace NicaRunner.Application.Devices.Dtos;

public record RegisterDeviceRequest(
    [Required] string Token,
    [Required] string Platform);
