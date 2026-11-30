using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using BurgerPix.Api.Domain;

namespace BurgerPix.Api.Gateway;

/// <summary>
/// Cliente HTTP da API do Juntos Se Faz (v1, staging).
/// O HttpClient chega pronto via injeção (AddHttpClient): BaseAddress, timeout e o header
/// "Authorization: Bearer {token}" são configurados no Program.cs a partir das variáveis de ambiente.
/// </summary>
public sealed class JuntosSeFazGateway(HttpClient http, ILogger<JuntosSeFazGateway> logger) : IPaymentGateway
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public async Task<GatewayCharge> CreatePixChargeAsync(CreatePixChargeCommand command, CancellationToken cancellationToken)
    {
        var body = new
        {
            amount = command.Amount,
            currency = "BRL",
            method = "pix",
            reference = command.Reference,
            description = command.Description,
            name = command.CustomerName,
            email = command.CustomerEmail,
            metadata = command.Metadata,
        };

        var resource = await SendAsync(HttpMethod.Post, "pix", body, cancellationToken);
        return ToCharge(resource);
    }

    public async Task<GatewayCharge> GetChargeAsync(string gatewayId, CancellationToken cancellationToken)
    {
        var resource = await SendAsync(HttpMethod.Get, $"pix/{Uri.EscapeDataString(gatewayId)}", null, cancellationToken);
        return ToCharge(resource);
    }

    public async Task<GatewayCharge> ExecuteActionAsync(
        string gatewayId,
        GatewayAction action,
        string? reason,
        CancellationToken cancellationToken)
    {
        var path = $"pix/{Uri.EscapeDataString(gatewayId)}/{action.ToPath()}";
        var resource = await SendAsync(HttpMethod.Post, path, new { reason }, cancellationToken);
        return ToCharge(resource);
    }

    public async Task<string?> RegisterWebhookAsync(string url, CancellationToken cancellationToken)
    {
        var body = new { url, description = "BurgerPix - atualização de status de pagamentos", reference = "burgerpix-webhook" };
        var resource = await SendAsync(HttpMethod.Post, "webhooks", body, cancellationToken);
        return resource.Id;
    }

    private async Task<JuntosSeFazResource> SendAsync(
        HttpMethod method,
        string relativePath,
        object? body,
        CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(method, relativePath);
        if (body is not null)
        {
            request.Content = JsonContent.Create(body, options: JsonOptions);
        }

        HttpResponseMessage response;
        try
        {
            response = await http.SendAsync(request, cancellationToken);
        }
        catch (TaskCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            throw new GatewayException(GatewayErrorKind.Timeout, $"Timeout ao chamar {method} {relativePath}", inner: ex);
        }
        catch (HttpRequestException ex)
        {
            throw new GatewayException(GatewayErrorKind.Unavailable, $"Falha de rede ao chamar {method} {relativePath}: {ex.Message}", inner: ex);
        }

        using (response)
        {
            if (!response.IsSuccessStatusCode)
            {
                throw await ToExceptionAsync(method, relativePath, response, cancellationToken);
            }

            JuntosSeFazResource? resource;
            try
            {
                resource = await response.Content.ReadFromJsonAsync<JuntosSeFazResource>(JsonOptions, cancellationToken);
            }
            catch (JsonException ex)
            {
                throw new GatewayException(GatewayErrorKind.Unavailable, $"Resposta inválida do gateway em {method} {relativePath}", (int)response.StatusCode, inner: ex);
            }

            if (resource is null || string.IsNullOrWhiteSpace(resource.Id))
            {
                throw new GatewayException(GatewayErrorKind.Unavailable, $"Gateway respondeu sem id em {method} {relativePath}", (int)response.StatusCode);
            }

            logger.LogInformation(
                "Gateway {Method} {Path} -> {StatusCode} (id {GatewayId}, status {GatewayStatus}, simulado {Simulated})",
                method, relativePath, (int)response.StatusCode, resource.Id, resource.Status, resource.Simulated);

            return resource;
        }
    }

    private async Task<GatewayException> ToExceptionAsync(
        HttpMethod method,
        string relativePath,
        HttpResponseMessage response,
        CancellationToken cancellationToken)
    {
        var status = (int)response.StatusCode;
        string? errorCode = null;
        try
        {
            var error = await response.Content.ReadFromJsonAsync<JuntosSeFazError>(JsonOptions, cancellationToken);
            errorCode = error?.Error;
        }
        catch (Exception ex) when (ex is JsonException or NotSupportedException)
        {
            // O 429 pode vir em outro formato (a documentação avisa). Seguimos só com o status HTTP.
        }

        var kind = response.StatusCode switch
        {
            HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden => GatewayErrorKind.Authentication,
            HttpStatusCode.TooManyRequests => GatewayErrorKind.RateLimited,
            HttpStatusCode.RequestTimeout or HttpStatusCode.GatewayTimeout => GatewayErrorKind.Timeout,
            _ when status >= 500 => GatewayErrorKind.Unavailable,
            _ => GatewayErrorKind.InvalidRequest,
        };

        var message = $"Gateway respondeu {status} ({errorCode ?? "sem código"}) em {method} {relativePath}";
        if (kind == GatewayErrorKind.Authentication)
        {
            logger.LogError("{Message}. Verifique a variável Gateway__Token.", message);
        }
        else
        {
            logger.LogWarning("{Message}", message);
        }

        return new GatewayException(kind, message, status, errorCode);
    }

    private static GatewayCharge ToCharge(JuntosSeFazResource resource)
    {
        var rawStatus = resource.Status ?? "pending";
        var status = GatewayStatusMapper.Map(rawStatus) ?? PaymentStatus.Pending;
        return new GatewayCharge(resource.Id!, status, rawStatus, resource.PixCode, resource.Simulated);
    }
}
