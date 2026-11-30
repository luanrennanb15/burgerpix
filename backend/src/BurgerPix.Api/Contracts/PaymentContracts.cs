using System.ComponentModel.DataAnnotations;
using BurgerPix.Api.Domain;

namespace BurgerPix.Api.Contracts;

public sealed record PaymentEventResponse(
    PaymentStatus? FromStatus,
    PaymentStatus ToStatus,
    PaymentEventSource Source,
    string? Detail,
    DateTimeOffset CreatedAt);

public sealed record PaymentResponse(
    Guid Id,
    Guid OrderId,
    string Method,
    decimal Amount,
    string Currency,
    PaymentStatus Status,
    string? GatewayId,
    string? PixCode,
    string? FailureReason,
    DateTimeOffset CreatedAt,
    DateTimeOffset ExpiresAt,
    DateTimeOffset? PaidAt,
    IReadOnlyList<PaymentEventResponse> Events);

public enum SimulationAction
{
    Approve = 1,
    Decline = 2,
    Expire = 3,
}

public sealed class SimulatePaymentRequest
{
    /// <summary>approve, decline ou expire.</summary>
    [Required(ErrorMessage = "Informe a ação: approve, decline ou expire.")]
    public SimulationAction? Action { get; init; }
}

public sealed record WebhookAckResponse(string Result, string? Detail = null);

public sealed record AppConfigResponse(bool SimulationEnabled, string GatewayName, string GatewayEnvironment, int PixExpirationMinutes);
