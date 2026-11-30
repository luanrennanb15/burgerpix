using BurgerPix.Api.Domain;

namespace BurgerPix.Api.Data;

/// <summary>Cardápio inicial, inserido pela migration (HasData).</summary>
public static class MenuSeed
{
    public static readonly Product[] Products =
    [
        new()
        {
            Id = 1, Name = "Smash Clássico", Category = ProductCategory.Burger, Price = 29.90m, Tag = "Mais pedido",
            Description = "Dois smash de 90 g, cheddar derretido, picles, cebola e molho da casa no pão brioche.",
        },
        new()
        {
            Id = 2, Name = "Bacon Supremo", Category = ProductCategory.Burger, Price = 36.90m,
            Description = "Blend de 160 g, bacon crocante, cheddar, cebola caramelizada e maionese defumada.",
        },
        new()
        {
            Id = 3, Name = "Frango Crocante", Category = ProductCategory.Burger, Price = 27.90m,
            Description = "Sobrecoxa empanada, alface americana, tomate e maionese de limão.",
        },
        new()
        {
            Id = 4, Name = "Veggie da Horta", Category = ProductCategory.Burger, Price = 31.90m, Tag = "Vegetariano",
            Description = "Burger de grão-de-bico, queijo prato, rúcula, tomate e maionese verde.",
        },
        new()
        {
            Id = 5, Name = "Batata Rústica", Category = ProductCategory.Side, Price = 14.90m,
            Description = "Batata com casca, alecrim e páprica. Porção para dois.",
        },
        new()
        {
            Id = 6, Name = "Onion Rings", Category = ProductCategory.Side, Price = 16.90m,
            Description = "Anéis de cebola empanados com molho barbecue.",
        },
        new()
        {
            Id = 7, Name = "Refrigerante Lata", Category = ProductCategory.Drink, Price = 6.90m,
            Description = "Cola, guaraná ou laranja. 350 ml.",
        },
        new()
        {
            Id = 8, Name = "Limonada da Casa", Category = ProductCategory.Drink, Price = 9.90m,
            Description = "Limão espremido na hora com hortelã. 500 ml.",
        },
        new()
        {
            Id = 9, Name = "Milkshake de Ovomaltine", Category = ProductCategory.Dessert, Price = 18.90m, Tag = "Novo",
            Description = "Sorvete de baunilha batido com Ovomaltine crocante. 400 ml.",
        },
        new()
        {
            Id = 10, Name = "Brownie com Sorvete", Category = ProductCategory.Dessert, Price = 15.90m,
            Description = "Brownie de chocolate meio amargo quentinho com uma bola de sorvete.",
        },
    ];
}
