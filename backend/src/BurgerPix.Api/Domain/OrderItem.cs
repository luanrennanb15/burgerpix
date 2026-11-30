namespace BurgerPix.Api.Domain;

public class OrderItem
{
    public int Id { get; set; }
    public Guid OrderId { get; set; }
    public int ProductId { get; set; }

    // Nome e preço são copiados no momento da compra: se o cardápio mudar depois,
    // o histórico do pedido continua mostrando o que o cliente realmente pagou.
    public string ProductName { get; set; } = string.Empty;
    public decimal UnitPrice { get; set; }
    public int Quantity { get; set; }
    public decimal LineTotal { get; set; }
}
