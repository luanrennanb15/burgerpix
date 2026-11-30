namespace BurgerPix.Api.Domain;

/// <summary>
/// Máquina de estados do pagamento.
/// O staging do Juntos Se Faz não valida transições (dá para "aprovar" um pagamento já recusado),
/// então essa regra fica do nosso lado: só aceitamos mudanças que fazem sentido no negócio.
/// </summary>
public static class PaymentStatusRules
{
    private static readonly Dictionary<PaymentStatus, PaymentStatus[]> AllowedTransitions = new()
    {
        [PaymentStatus.Pending] =
        [
            PaymentStatus.Approved,
            PaymentStatus.Declined,
            PaymentStatus.Failed,
            PaymentStatus.Expired,
            PaymentStatus.Cancelled,
        ],
        [PaymentStatus.Approved] = [PaymentStatus.Refunded],
    };

    public static bool CanTransition(PaymentStatus from, PaymentStatus to) =>
        AllowedTransitions.TryGetValue(from, out var targets) && targets.Contains(to);
}
