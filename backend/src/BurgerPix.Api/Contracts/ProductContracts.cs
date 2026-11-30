using BurgerPix.Api.Domain;

namespace BurgerPix.Api.Contracts;

public sealed record ProductResponse(
    int Id,
    string Name,
    string Description,
    ProductCategory Category,
    decimal Price,
    string? Tag);
