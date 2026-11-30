using BurgerPix.Api.Auth;
using BurgerPix.Api.Contracts;
using BurgerPix.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace BurgerPix.Api.Controllers;

/// <summary>Pedidos do usuário logado. Cada usuário só enxerga os próprios pedidos.</summary>
[ApiController]
[Route("api/orders")]
[Produces("application/json")]
[Authorize]
public sealed class OrdersController(OrderService orderService) : ControllerBase
{
    /// <summary>Cria um pedido e gera a cobrança Pix no gateway.</summary>
    /// <remarks>
    /// Os preços são calculados no servidor. Se o gateway falhar, o pedido é criado mesmo assim com o
    /// pagamento em "failed" e <c>canRetryPayment = true</c>, para o cliente tentar de novo.
    /// </remarks>
    [HttpPost]
    [EnableRateLimiting(RateLimitPolicies.Payments)]
    [ProducesResponseType<OrderResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<OrderResponse>> Create(CreateOrderRequest request, CancellationToken cancellationToken)
    {
        var order = await orderService.CreateAsync(User.GetUserId(), request, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id = order.Id }, order);
    }

    /// <summary>Histórico de pedidos (mais recentes primeiro).</summary>
    [HttpGet]
    [ProducesResponseType<PagedResponse<OrderSummaryResponse>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResponse<OrderSummaryResponse>>> List(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 10,
        CancellationToken cancellationToken = default) =>
        Ok(await orderService.ListAsync(User.GetUserId(), page, pageSize, cancellationToken));

    /// <summary>Detalhes do pedido, com itens, pagamento atual e histórico de status.</summary>
    [HttpGet("{id:guid}")]
    [ProducesResponseType<OrderResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<OrderResponse>> GetById(Guid id, CancellationToken cancellationToken) =>
        Ok(await orderService.GetAsync(User.GetUserId(), id, cancellationToken));

    /// <summary>Gera um novo Pix para um pedido com pagamento recusado, com falha ou expirado.</summary>
    [HttpPost("{id:guid}/payments")]
    [EnableRateLimiting(RateLimitPolicies.Payments)]
    [ProducesResponseType<OrderResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<OrderResponse>> RetryPayment(Guid id, CancellationToken cancellationToken) =>
        Ok(await orderService.RetryPaymentAsync(User.GetUserId(), id, cancellationToken));

    /// <summary>Cancela um pedido ainda não pago (cancela também a cobrança no gateway).</summary>
    [HttpPost("{id:guid}/cancel")]
    [ProducesResponseType<OrderResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<OrderResponse>> Cancel(Guid id, CancellationToken cancellationToken) =>
        Ok(await orderService.CancelAsync(User.GetUserId(), id, cancellationToken));
}
