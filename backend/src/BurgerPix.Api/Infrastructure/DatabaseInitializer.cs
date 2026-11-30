using BurgerPix.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace BurgerPix.Api.Infrastructure;

public static class DatabaseInitializer
{
    /// <summary>
    /// Aplica as migrations pendentes ao subir a API (cria as tabelas e o cardápio inicial).
    /// Nos testes automatizados o banco é em memória, então só cria o schema.
    /// </summary>
    public static async Task InitializeAsync(WebApplication app)
    {
        await using var scope = app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("DatabaseInitializer");

        if (!db.Database.IsRelational())
        {
            await db.Database.EnsureCreatedAsync();
            return;
        }

        if (!app.Configuration.GetValue("Database:MigrateOnStartup", true))
        {
            logger.LogInformation("Migrations automáticas desativadas (Database__MigrateOnStartup=false)");
            return;
        }

        var pending = (await db.Database.GetPendingMigrationsAsync()).ToList();
        if (pending.Count > 0)
        {
            logger.LogInformation("Aplicando {Count} migration(s): {Migrations}", pending.Count, string.Join(", ", pending));
            await db.Database.MigrateAsync();
        }
    }
}
