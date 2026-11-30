using BurgerPix.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace BurgerPix.Api.Infrastructure;

public static class DatabaseInitializer
{
    /// <summary>
    /// Aplica as migrations pendentes ao subir a API (cria as tabelas e o cardápio inicial)
    /// e garante a conta de operador. Nos testes automatizados o banco é em memória, então só cria o schema.
    /// </summary>
    public static async Task InitializeAsync(WebApplication app)
    {
        await using var scope = app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("DatabaseInitializer");

        if (!db.Database.IsRelational())
        {
            await db.Database.EnsureCreatedAsync();
        }
        else if (app.Configuration.GetValue("Database:MigrateOnStartup", true))
        {
            // O MigrateAsync só aplica as migrations que ainda não rodaram (é seguro chamar a cada inicialização).
            await db.Database.MigrateAsync();
            logger.LogInformation("Banco de dados atualizado (migrations aplicadas)");
        }
        else
        {
            logger.LogInformation("Migrations automáticas desativadas (Database__MigrateOnStartup=false)");
        }

        await OperatorSeeder.EnsureOperatorAsync(scope.ServiceProvider, logger);
    }
}
