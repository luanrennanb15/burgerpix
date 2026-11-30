using BurgerPix.Api.Auth;
using BurgerPix.Api.Data;
using BurgerPix.Api.Domain;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace BurgerPix.Api.Infrastructure;

/// <summary>
/// Garante que exista a conta de operador definida em Operator__Email / Operator__Password.
/// Não há tela de cadastro de operador: o papel só é dado por configuração do servidor,
/// assim nenhum cliente consegue se promover a operador.
/// </summary>
public static class OperatorSeeder
{
    public static async Task EnsureOperatorAsync(IServiceProvider services, ILogger logger)
    {
        var options = services.GetRequiredService<IOptions<OperatorOptions>>().Value;
        if (string.IsNullOrWhiteSpace(options.Email) || string.IsNullOrWhiteSpace(options.Password))
        {
            logger.LogInformation("Operator__Email/Operator__Password não definidos: nenhuma conta de operador foi criada");
            return;
        }

        if (options.Password.Length < 12)
        {
            logger.LogWarning("Operator__Password precisa ter pelo menos 12 caracteres; a conta de operador não foi criada");
            return;
        }

        var db = services.GetRequiredService<AppDbContext>();
        var email = options.Email.Trim().ToLowerInvariant();
        var user = await db.Users.SingleOrDefaultAsync(u => u.Email == email);

        if (user is null)
        {
            var hasher = services.GetRequiredService<IPasswordHasher<User>>();
            user = new User
            {
                Name = options.Name,
                Email = email,
                Role = UserRole.Operator,
                CreatedAt = services.GetRequiredService<TimeProvider>().GetUtcNow(),
            };
            user.PasswordHash = hasher.HashPassword(user, options.Password);
            db.Users.Add(user);
            await db.SaveChangesAsync();
            logger.LogInformation("Conta de operador criada para {Email}", email);
            return;
        }

        // A conta já existe: só garante o papel. A senha não é trocada a cada inicialização.
        if (user.Role != UserRole.Operator)
        {
            user.Role = UserRole.Operator;
            await db.SaveChangesAsync();
            logger.LogInformation("Conta {Email} promovida a operador", email);
        }
    }
}
