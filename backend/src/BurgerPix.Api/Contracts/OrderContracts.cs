using System.ComponentModel.DataAnnotations;
using BurgerPix.Api.Domain;

namespace BurgerPix.Api.Contracts;

public sealed class CreateOrderItemRequest
{
    [Range(1, int.MaxValue, ErrorMessage = "Produto inválido.")]
    public int ProductId { get; init; }

    [Range(1, 20, ErrorMessage = "A quantidade de cada item deve ser entre 1 e 20.")]
    public int Quantity { get; init; }
}

public sealed class CreateOrderRequest : IValidatableObject
{
    [Required(ErrorMessage = "O carrinho está vazio.")]
    [MinLength(1, ErrorMessage = "O carrinho está vazio.")]
    [MaxLength(20, ErrorMessage = "Máximo de 20 produtos diferentes por pedido.")]
    public List<CreateOrderItemRequest> Items { get; init; } = [];

    [Required(ErrorMessage = "Informe o nome de quem vai receber.")]
    [StringLength(80, MinimumLength = 2, ErrorMessage = "O nome deve ter entre 2 e 80 caracteres.")]
    public string CustomerName { get; init; } = string.Empty;

    [Required(ErrorMessage = "Informe um telefone.")]
    [StringLength(20, ErrorMessage = "Telefone inválido.")]
    public string CustomerPhone { get; init; } = string.Empty;

    [Required(ErrorMessage = "Escolha retirada ou entrega.")]
    public DeliveryType? DeliveryType { get; init; }

    [StringLength(200, ErrorMessage = "O endereço deve ter até 200 caracteres.")]
    public string? Address { get; init; }

    [StringLength(300, ErrorMessage = "As observações devem ter até 300 caracteres.")]
    public string? Notes { get; init; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        // Os campos podem chegar nulos no JSON; os atributos [Required] já reportam isso,
        // aqui só evitamos NullReferenceException.
        var items = Items ?? [];
        var phoneDigits = new string((CustomerPhone ?? string.Empty).Where(char.IsDigit).ToArray());
        if (phoneDigits.Length is < 10 or > 11)
        {
            yield return new ValidationResult("Telefone deve ter DDD + número (10 ou 11 dígitos).", [nameof(CustomerPhone)]);
        }

        if (DeliveryType == Domain.DeliveryType.Delivery && string.IsNullOrWhiteSpace(Address))
        {
            yield return new ValidationResult("Informe o endereço para entrega.", [nameof(Address)]);
        }

        if (items.Where(i => i is not null).GroupBy(i => i.ProductId).Any(g => g.Count() > 1))
        {
            yield return new ValidationResult("Há produtos repetidos no carrinho.", [nameof(Items)]);
        }

        if (items.Where(i => i is not null).Sum(i => i.Quantity) > 50)
        {
            yield return new ValidationResult("Máximo de 50 itens por pedido.", [nameof(Items)]);
        }
    }
}

public sealed record OrderItemResponse(int ProductId, string ProductName, decimal UnitPrice, int Quantity, decimal LineTotal);

public sealed record OrderSummaryResponse(
    Guid Id,
    string Code,
    OrderStatus Status,
    decimal Total,
    int ItemsCount,
    PaymentStatus? PaymentStatus,
    DateTimeOffset CreatedAt);

public sealed record OrderResponse(
    Guid Id,
    string Code,
    OrderStatus Status,
    string CustomerName,
    string CustomerPhone,
    DeliveryType DeliveryType,
    string? Address,
    string? Notes,
    decimal Subtotal,
    decimal DeliveryFee,
    decimal Total,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    bool CanRetryPayment,
    bool CanCancel,
    IReadOnlyList<OrderItemResponse> Items,
    PaymentResponse? CurrentPayment,
    IReadOnlyList<PaymentResponse> Payments);

public sealed record PagedResponse<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalItems)
{
    public int TotalPages => PageSize == 0 ? 0 : (int)Math.Ceiling(TotalItems / (double)PageSize);
}
