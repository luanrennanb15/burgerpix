namespace BurgerPix.Api.Domain;

public class Product
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public ProductCategory Category { get; set; }
    public decimal Price { get; set; }
    public bool IsAvailable { get; set; } = true;

    /// <summary>Selo opcional exibido no cardápio (ex.: "Mais pedido").</summary>
    public string? Tag { get; set; }
}
