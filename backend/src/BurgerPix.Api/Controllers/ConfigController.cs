using BurgerPix.Api.Contracts;
using BurgerPix.Api.Gateway;
using BurgerPix.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace BurgerPix.Api.Controllers;

/// <summary>Configurações públicas que o front precisa saber (nada sensível).</summary>
[ApiController]
[Route("api/config")]
[Produces("application/json")]
[AllowAnonymous]
public sealed class ConfigController(IOptions<GatewayOptions> gateway, IOptions<PaymentOptions> payments) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType<AppConfigResponse>(StatusCodes.Status200OK)]
    public ActionResult<AppConfigResponse> Get() => Ok(new AppConfigResponse(
        SimulationEnabled: gateway.Value.EnableSimulation,
        GatewayName: "Juntos Se Faz",
        GatewayEnvironment: "staging",
        PixExpirationMinutes: payments.Value.PixExpirationMinutes));
}
