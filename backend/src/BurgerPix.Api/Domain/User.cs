namespace BurgerPix.Api.Domain;

public class User
{
    /// <summary>Senhas erradas seguidas que bloqueiam a conta.</summary>
    public const int MaxFailedLoginAttempts = 5;

    /// <summary>Tempo que a conta fica bloqueada depois de muitas senhas erradas.</summary>
    public static readonly TimeSpan LockoutDuration = TimeSpan.FromMinutes(15);

    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = string.Empty;

    /// <summary>Sempre salvo em minúsculas para o login não depender de maiúsculas/minúsculas.</summary>
    public string Email { get; set; } = string.Empty;

    /// <summary>Hash PBKDF2 gerado pelo PasswordHasher do ASP.NET Core Identity. A senha nunca é salva.</summary>
    public string PasswordHash { get; set; } = string.Empty;

    public UserRole Role { get; set; } = UserRole.Customer;

    /// <summary>Senhas erradas seguidas desde o último login com sucesso.</summary>
    public int FailedLoginAttempts { get; set; }

    /// <summary>Até quando a conta está bloqueada (nulo = não bloqueada).</summary>
    public DateTimeOffset? LockoutEndsAt { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public List<Order> Orders { get; set; } = [];

    public bool IsLockedOut(DateTimeOffset now) => LockoutEndsAt is { } end && end > now;

    /// <summary>
    /// Registra uma senha errada. Na quinta seguida, bloqueia a conta por 15 minutos e zera o contador.
    /// Devolve true se a conta acabou de ser bloqueada.
    /// </summary>
    public bool RegisterFailedLogin(DateTimeOffset now)
    {
        FailedLoginAttempts++;
        if (FailedLoginAttempts < MaxFailedLoginAttempts)
        {
            return false;
        }

        FailedLoginAttempts = 0;
        LockoutEndsAt = now.Add(LockoutDuration);
        return true;
    }

    public void RegisterSuccessfulLogin()
    {
        FailedLoginAttempts = 0;
        LockoutEndsAt = null;
    }
}
