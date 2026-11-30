namespace BurgerPix.Api.Domain;

public class User
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = string.Empty;

    /// <summary>Sempre salvo em minúsculas para o login não depender de maiúsculas/minúsculas.</summary>
    public string Email { get; set; } = string.Empty;

    /// <summary>Hash PBKDF2 gerado pelo PasswordHasher do ASP.NET Core Identity. A senha nunca é salva.</summary>
    public string PasswordHash { get; set; } = string.Empty;

    public DateTimeOffset CreatedAt { get; set; }

    public List<Order> Orders { get; set; } = [];
}
