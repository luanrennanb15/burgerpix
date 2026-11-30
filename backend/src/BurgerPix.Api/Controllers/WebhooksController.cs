using System.Text.Json;
using BurgerPix.Api.Contracts;
using BurgerPix.Api.Gateway;
using BurgerPix.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;

namespace BurgerPix.Api.Controllers;

/// <summary>Recebe notificações de mudança de status enviadas pelo gateway.</summary>
[ApiController]
[Route("api/webhooks")]
[Produces("application/json")]
[AllowAnonymous]
public sealed class WebhooksController(
    PaymentService paymentService,
    IOptions<GatewayOptions> gatewayOptions,
    ILogger<WebhooksController> logger)
    : ControllerBase
{
    private const int MaxBodyBytes = 32 * 1024;

    /// <summary>Webhook do Juntos Se Faz.</summary>
    /// <remarks>
    /// Autenticado por assinatura HMAC-SHA256 do corpo no header <c>X-Webhook-Signature: sha256=&lt;hex&gt;</c>,
    /// usando o segredo <c>Gateway__WebhookSecret</c>. Corpo esperado:
    /// <c>{ "id": "pix_...", "type": "pix", "status": "approved" }</c>.
    /// Sempre responde 200 para eventos válidos (mesmo duplicados) para o gateway não reenviar à toa.
    /// </remarks>
    [HttpPost("juntosefaz")]
    [EnableRateLimiting(RateLimitPolicies.Webhooks)]
    [RequestSizeLimit(MaxBodyBytes)]
    [Consumes("application/json")]
    [ProducesResponseType<WebhookAckResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<WebhookAckResponse>> JuntosSeFaz(CancellationToken cancellationToken)
    {
        var secret = gatewayOptions.Value.WebhookSecret;
        if (string.IsNullOrWhiteSpace(secret))
        {
            logger.LogWarning("Webhook recebido, mas Gateway__WebhookSecret não está configurado");
            return Problem(statusCode: StatusCodes.Status503ServiceUnavailable, title: "Webhook não configurado");
        }

        // Lemos o corpo cru (bytes) porque a assinatura é calculada sobre exatamente esses bytes.
        using var buffer = new MemoryStream();
        await Request.Body.CopyToAsync(buffer, cancellationToken);
        if (buffer.Length > MaxBodyBytes)
        {
            return Problem(statusCode: StatusCodes.Status413PayloadTooLarge, title: "Corpo muito grande");
        }

        var body = buffer.ToArray();
        var signature = Request.Headers[WebhookSignature.HeaderName].ToString();
        if (!WebhookSignature.IsValid(secret, body, signature))
        {
            logger.LogWarning("Webhook com assinatura inválida recebido de {Ip}", HttpContext.Connection.RemoteIpAddress);
            return Problem(statusCode: StatusCodes.Status401Unauthorized, title: "Assinatura inválida");
        }

        GatewayWebhookPayload? payload;
        try
        {
            payload = JsonSerializer.Deserialize<GatewayWebhookPayload>(body);
        }
        catch (JsonException)
        {
            return Problem(statusCode: StatusCodes.Status400BadRequest, title: "JSON inválido");
        }

        if (payload is null || string.IsNullOrWhiteSpace(payload.Id) || string.IsNullOrWhiteSpace(payload.Status))
        {
            return Problem(statusCode: StatusCodes.Status400BadRequest, title: "Payload incompleto", detail: "Os campos 'id' e 'status' são obrigatórios.");
        }

        return Ok(await paymentService.HandleWebhookAsync(payload, cancellationToken));
    }
}
