using BurgerPix.Api.Auth;
using BurgerPix.Api.Contracts;
using BurgerPix.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BurgerPix.Api.Controllers;

/// <summary>Consulta de pagamentos do usuário logado.</summary>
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
}
