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

    /// <summary>Status finais não mudam mais (exceto aprovado, que ainda pode ser estornado).</summary>
    public static bool IsFinal(PaymentStatus status) => !AllowedTransitions.ContainsKey(status);

    /// <summary>Status que indicam que o cliente pode tentar pagar de novo.</summary>
    public static bool AllowsRetry(PaymentStatus status) =>
        status is PaymentStatus.Declined or PaymentStatus.Failed or PaymentStatus.Expired;
}
