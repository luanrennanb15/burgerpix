namespace BurgerPix.Api.Gateway;

/// <summary>
/// Contrato do gateway de pagamento. O resto da aplicação só conhece esta interface,
/// então trocar de gateway (ou usar um falso nos testes) não mexe nas regras de negócio.
/// </summary>
public interface IPaymentGateway
{
    Task<GatewayCharge> CreatePixChargeAsync(CreatePixChargeCommand command, CancellationToken cancellationToken);

    Task<GatewayCharge> GetChargeAsync(string gatewayId, CancellationToken cancellationToken);

    Task<GatewayCharge> ExecuteActionAsync(
        string gatewayId,
        GatewayAction action,
        string? reason,
        CancellationToken cancellationToken);

    Task<string?> RegisterWebhookAsync(string url, CancellationToken cancellationToken);
}
