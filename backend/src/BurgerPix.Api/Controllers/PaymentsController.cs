using BurgerPix.Api.Auth;
using BurgerPix.Api.Contracts;
using BurgerPix.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace BurgerPix.Api.Controllers;

/// <summary>Consulta e simulação de pagamentos.</summary>
[ApiController]
[Route("api/payments")]
[Produces("application/json")]
[Authorize]
public sealed class PaymentsController(PaymentService paymentService) : ControllerBase
{
    /// <summary>Consulta um pagamento.</summary>
    /// <param name="id">Id do pagamento.</param>
    /// <param name="sync">Se true, consulta também o gateway (GET /pix/{id}) antes de responder.</param>
    /// <param name="cancellationToken"></param>
    [HttpGet("{id:guid}")]
    [ProducesResponseType<PaymentResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PaymentResponse>> GetById(
        Guid id,
        [FromQuery] bool sync = false,
        CancellationToken cancellationToken = default) =>
        Ok(await paymentService.GetAsync(User.GetUserId(), id, sync, cancellationToken));

    /// <summary>Simula o resultado do Pix no staging do gateway (approve, decline ou expire).</summary>
    /// <remarks>Só funciona com <c>Gateway__EnableSimulation=true</c> e para pagamentos pendentes.</remarks>
    [HttpPost("{id:guid}/simulate")]
    [EnableRateLimiting(RateLimitPolicies.Payments)]
    [ProducesResponseType<PaymentResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<PaymentResponse>> Simulate(
        Guid id,
        SimulatePaymentRequest request,
        CancellationToken cancellationToken) =>
        Ok(await paymentService.SimulateAsync(User.GetUserId(), id, request.Action!.Value, cancellationToken));
}
