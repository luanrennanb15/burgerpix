using System.Security.Cryptography;
using BurgerPix.Api.Domain;

namespace BurgerPix.Api.Services;

/// <summary>Regras de preço do pedido. Ficam no servidor: o front só exibe, nunca define o valor cobrado.</summary>
public static class PricingRules
{
    public const decimal DeliveryFee = 7.90m;
    public const decimal FreeDeliveryThreshold = 80.00m;

    public static decimal CalculateDeliveryFee(DeliveryType deliveryType, decimal subtotal) =>
        deliveryType == DeliveryType.Delivery && subtotal < FreeDeliveryThreshold
            ? DeliveryFee
            : 0m;
}

public static class OrderCodeGenerator
{
    // Sem 0/O e 1/I para o cliente não confundir ao ler o código em voz alta.
    private const string Alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";

    public static string Generate() => "BP-" + RandomNumberGenerator.GetString(Alphabet, 6);
}
