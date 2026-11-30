using System.Text.Json.Serialization;
using BurgerPix.Api.Domain;

namespace BurgerPix.Api.Gateway;

/// <summary>Dados que a nossa aplicação manda para criar uma cobrança Pix.</summary>
public sealed record CreatePixChargeCommand(
    decimal Amount,
    string Reference,
    string Description,
    string CustomerName,
    string CustomerEmail,
    IReadOnlyDictionary<string, string> Metadata);

/// <summary>Resposta do gateway já convertida para o nosso modelo.</summary>
public sealed record GatewayCharge(
    string Id,
    PaymentStatus Status,
    string RawStatus,
    string? PixCode,
    bool Simulated);

/// <summary>Ações que o gateway aceita em POST /pix/{id}/{acao}.</summary>
public enum GatewayAction
{
    Approve,
    Decline,
    Expire,
    Cancel,
    Refund,
}

/// <summary>Formato JSON devolvido pelo Juntos Se Faz (snake_case).</summary>
internal sealed class JuntosSeFazResource
{
    [JsonPropertyName("id")]
    public string? Id { get; set; }

    [JsonPropertyName("type")]
    public string? Type { get; set; }

    [JsonPropertyName("status")]
    public string? Status { get; set; }

    [JsonPropertyName("reference")]
    public string? Reference { get; set; }

    [JsonPropertyName("pix_code")]
    public string? PixCode { get; set; }

    [JsonPropertyName("environment")]
    public string? Environment { get; set; }

    [JsonPropertyName("simulated")]
    public bool Simulated { get; set; }

    [JsonPropertyName("created_at")]
    public DateTimeOffset? CreatedAt { get; set; }
}

internal sealed class JuntosSeFazError
{
    [JsonPropertyName("error")]
    public string? Error { get; set; }
}

/// <summary>Corpo que esperamos receber no webhook.</summary>
public sealed class GatewayWebhookPayload
{
    [JsonPropertyName("id")]
    public string? Id { get; set; }

    [JsonPropertyName("type")]
    public string? Type { get; set; }

    [JsonPropertyName("status")]
    public string? Status { get; set; }

    [JsonPropertyName("reference")]
    public string? Reference { get; set; }
}

public static class GatewayStatusMapper
{
    /// <summary>
    /// Converte o status em texto do gateway para o nosso enum.
    /// Retorna nulo para status que não mudam nada do nosso lado (ex.: "updated").
    /// </summary>
    public static PaymentStatus? Map(string? gatewayStatus) => gatewayStatus?.Trim().ToLowerInvariant() switch
    {
        "pending" or "retry" => PaymentStatus.Pending,
        "approved" or "confirmed" or "captured" or "paid" => PaymentStatus.Approved,
        "declined" => PaymentStatus.Declined,
        "failed" => PaymentStatus.Failed,
        "expired" => PaymentStatus.Expired,
        "cancelled" or "canceled" => PaymentStatus.Cancelled,
        "refunded" => PaymentStatus.Refunded,
        _ => null,
    };

    public static string ToPath(this GatewayAction action) => action switch
    {
        GatewayAction.Approve => "approve",
        GatewayAction.Decline => "decline",
        GatewayAction.Expire => "expire",
        GatewayAction.Cancel => "cancel",
        GatewayAction.Refund => "refund",
        _ => throw new ArgumentOutOfRangeException(nameof(action), action, null),
    };
}
