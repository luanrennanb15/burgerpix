using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace BurgerPix.Api.Data;

/// <summary>
/// Usada só pelo comando <c>dotnet ef</c> para gerar migrations. Ela não conecta no banco:
/// só precisa saber que o provedor é o PostgreSQL. Assim o comando funciona sem .env configurado.
/// </summary>
public sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<AppDbContext>
{
    public AppDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql("Host=localhost;Database=burgerpix;Username=burgerpix;Password=burgerpix")
            .Options;

        return new AppDbContext(options);
    }
}
