using BurgerPix.Api.Contracts;
using BurgerPix.Api.Data;
using BurgerPix.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BurgerPix.Api.Controllers;

/// <summary>Cardápio da hamburgueria.</summary>
[ApiController]
[Route("api/products")]
[Produces("application/json")]
[AllowAnonymous]
public sealed class ProductsController(AppDbContext db) : ControllerBase
{
    /// <summary>Lista os produtos disponíveis, agrupáveis por categoria.</summary>
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<ProductResponse>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<ProductResponse>>> List(CancellationToken cancellationToken)
    {
        var products = await db.Products
            .AsNoTracking()
            .Where(p => p.IsAvailable)
            .ToListAsync(cancellationToken);

        // Ordenado em memória: a categoria é salva como texto, e queremos a ordem do enum
        // (lanches, acompanhamentos, bebidas, sobremesas), não a alfabética.
        return Ok(products
            .OrderBy(p => p.Category)
            .ThenBy(p => p.Id)
            .Select(p => p.ToResponse())
            .ToList());
    }
}
