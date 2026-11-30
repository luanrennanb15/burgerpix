using BurgerPix.Api.Auth;
using BurgerPix.Api.Contracts;
using BurgerPix.Api.Domain;
using BurgerPix.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace BurgerPix.Api.Controllers;

/// <summary>
/// Painel do operador (só para o papel Operador).
/// No staging o Pix não pode ser pago de verdade, então o operador faz o papel do banco:
/// manda o gateway aprovar, recusar ou expirar a cobrança. Clientes recebem 403 aqui.
/// </summary>
[ApiController]
[Route("api/operator")]
[Produces("application/json")]
[Authorize(Policy = AuthPolicies.Operator)]
public sealed class OperatorController(PaymentService paymentService) : ControllerBase
{
    /// <summary>Lista os pagamentos mais recentes de todos os clientes.</summary>
    /// <param name="status">Filtro opcional: pending, approved, declined, failed, expired, cancelled ou refunded. Sem filtro, lista todos.</param>
    /// <param name="cancellationToken"></param>
    [HttpGet("payments")]
    [ProducesResponseType<IReadOnlyList<OperatorPaymentResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<IReadOnlyList<OperatorPaymentResponse>>> ListPayments(
        [FromQuery] PaymentStatus? status = null,
        CancellationToken cancellationToken = default) =>
        Ok(await paymentService.ListForOperatorAsync(status, cancellationToken));

    /// <summary>Simula o resultado do Pix no staging do gateway (approve, decline ou expire).</summary>
    [HttpPost("payments/{id:guid}/simulate")]
    [EnableRateLimiting(RateLimitPolicies.Payments)]
    [ProducesResponseType<PaymentResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<PaymentResponse>> Simulate(
        Guid id,
        SimulatePaymentRequest request,
        CancellationToken cancellationToken) =>
        Ok(await paymentService.SimulateAsync(id, request.Action!.Value, cancellationToken));

    /// <summary>Consulta o status da cobrança no gateway (GET /pix/{id}) e atualiza se mudou.</summary>
    [HttpPost("payments/{id:guid}/sync")]
    [EnableRateLimiting(RateLimitPolicies.Payments)]
    [ProducesResponseType<PaymentResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PaymentResponse>> Sync(Guid id, CancellationToken cancellationToken) =>
        Ok(await paymentService.SyncForOperatorAsync(id, cancellationToken));
}
