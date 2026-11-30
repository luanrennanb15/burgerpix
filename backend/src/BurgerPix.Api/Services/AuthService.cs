using BurgerPix.Api.Auth;
using BurgerPix.Api.Contracts;
using BurgerPix.Api.Data;
using BurgerPix.Api.Domain;
using BurgerPix.Api.Errors;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace BurgerPix.Api.Services;

public sealed class AuthService(
    AppDbContext db,
    IPasswordHasher<User> passwordHasher,
    TokenService tokenService,
    TimeProvider time)
{
    private const string InvalidCredentials = "E-mail ou senha incorretos.";

    public async Task<AuthResponse> RegisterAsync(RegisterRequest request, CancellationToken cancellationToken)
    {
        var email = NormalizeEmail(request.Email);
        if (await db.Users.AnyAsync(u => u.Email == email, cancellationToken))
        {
            throw new AuthException("Já existe uma conta com este e-mail.", StatusCodes.Status409Conflict);
        }

        var user = new User
        {
            Name = request.Name.Trim(),
            Email = email,
            CreatedAt = time.GetUtcNow(),
        };
        user.PasswordHash = passwordHasher.HashPassword(user, request.Password);

        db.Users.Add(user);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            // Dois cadastros simultâneos com o mesmo e-mail: o índice único do banco barra o segundo.
            db.Entry(user).State = EntityState.Detached;
            if (await db.Users.AnyAsync(u => u.Email == email, CancellationToken.None))
            {
                throw new AuthException("Já existe uma conta com este e-mail.", StatusCodes.Status409Conflict);
            }

            throw;
        }

        return CreateResponse(user);
    }

    public async Task<AuthResponse> LoginAsync(LoginRequest request, CancellationToken cancellationToken)
    {
        var email = NormalizeEmail(request.Email);
        var user = await db.Users.SingleOrDefaultAsync(u => u.Email == email, cancellationToken);

        // A mensagem é a mesma para e-mail inexistente e senha errada,
        // para não revelar quais e-mails têm conta.
        if (user is null)
        {
            throw new AuthException(InvalidCredentials, StatusCodes.Status401Unauthorized);
        }

        var now = time.GetUtcNow();
        if (user.IsLockedOut(now))
        {
            throw LockedOut(user, now);
        }

        var result = passwordHasher.VerifyHashedPassword(user, user.PasswordHash, request.Password);
        if (result == PasswordVerificationResult.Failed)
        {
            // Bloqueio por conta: protege contra quem testa várias senhas trocando de IP
            // (o limite por IP, no rate limiting, não pega esse caso).
            var justLocked = user.RegisterFailedLogin(now);
            await db.SaveChangesAsync(cancellationToken);
            throw justLocked
                ? LockedOut(user, now)
                : new AuthException(InvalidCredentials, StatusCodes.Status401Unauthorized);
        }

        if (result == PasswordVerificationResult.SuccessRehashNeeded)
        {
            // Hash antigo (ex.: gerado com menos iterações): regrava com a configuração atual.
            user.PasswordHash = passwordHasher.HashPassword(user, request.Password);
        }

        user.RegisterSuccessfulLogin();
        await db.SaveChangesAsync(cancellationToken);
        return CreateResponse(user);
    }

    private static AuthException LockedOut(User user, DateTimeOffset now)
    {
        var minutes = Math.Max(1, (int)Math.Ceiling((user.LockoutEndsAt!.Value - now).TotalMinutes));
        return new AuthException(
            $"Muitas tentativas de login com senha errada. Por segurança, a conta foi bloqueada. Tente de novo em {minutes} minuto(s).",
            StatusCodes.Status423Locked);
    }

    public async Task<UserResponse> GetCurrentUserAsync(Guid userId, CancellationToken cancellationToken)
    {
        var user = await db.Users.AsNoTracking().SingleOrDefaultAsync(u => u.Id == userId, cancellationToken)
            ?? throw new AuthException("Sessão inválida. Faça login novamente.", StatusCodes.Status401Unauthorized);
        return user.ToResponse();
    }

    private AuthResponse CreateResponse(User user)
    {
        var token = tokenService.Issue(user);
        return new AuthResponse(token.Token, token.ExpiresAt, user.ToResponse());
    }

    private static string NormalizeEmail(string email) => email.Trim().ToLowerInvariant();
}
