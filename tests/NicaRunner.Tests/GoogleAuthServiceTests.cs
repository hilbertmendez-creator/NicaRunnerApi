using Microsoft.Extensions.Options;
using NicaRunner.Infrastructure.Security;

namespace NicaRunner.Tests;

public class GoogleAuthServiceTests
{
    // Verificación puntual tras subir Google.Apis.Auth 1.68.0 -> 1.73.0 (requerido
    // por FirebaseAdmin en FcmPushSender): probar que el pipeline real de
    // GoogleJsonWebSignature.ValidateAsync sigue ejecutándose end-to-end contra la
    // librería nueva y que GoogleAuthService lo sigue atrapando igual.
    //
    // Un JWT válido son 3 segmentos separados por '.' (header.payload.signature).
    // Con solo 2 segmentos, SignedToken.FromSignedToken lanza InvalidJwtException de
    // forma síncrona, en el parseo local, ANTES de que ValidateInternalAsync arranque
    // la tarea que llamaría a la red por los certificados de Google. Por eso este test
    // corre 100% offline y determinístico, sin mockear nada de Google.Apis.Auth, y aun
    // así ejerce la API real (ValidateAsync, ValidationSettings, InvalidJwtException)
    // tal como quedó en 1.73.0.
    [Fact]
    public async Task ValidateIdTokenAsync_WithMalformedToken_ReturnsNullWithoutNetworkCall()
    {
        var service = new GoogleAuthService(Options.Create(new GoogleAuthSettings { ClientId = "test-client-id" }));

        var result = await service.ValidateIdTokenAsync("cabecera-invalida.payload-invalido");

        Assert.Null(result);
    }

    [Fact]
    public async Task ValidateIdTokenAsync_WithTokenWithTooManySegments_ReturnsNullWithoutNetworkCall()
    {
        var service = new GoogleAuthService(Options.Create(new GoogleAuthSettings { ClientId = "test-client-id" }));

        var result = await service.ValidateIdTokenAsync("a.b.c.d");

        Assert.Null(result);
    }
}
