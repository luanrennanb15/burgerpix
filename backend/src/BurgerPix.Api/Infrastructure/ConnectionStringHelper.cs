using Npgsql;

namespace BurgerPix.Api.Infrastructure;

public static class ConnectionStringHelper
{
    /// <summary>
    /// Escolhe a connection string: usa ConnectionStrings__Default e, se não existir, converte a
    /// DATABASE_URL (formato postgres://usuario:senha@host:porta/banco usado pelo Render/Supabase)
    /// para o formato que o Npgsql entende.
    /// </summary>
    public static string Resolve(IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("Default");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            var databaseUrl = configuration["DATABASE_URL"];
            connectionString = !string.IsNullOrWhiteSpace(databaseUrl)
                ? FromDatabaseUrl(databaseUrl)
                : throw new InvalidOperationException(
                    "Configure ConnectionStrings__Default (ou DATABASE_URL) com os dados do PostgreSQL.");
        }

        // Não usamos autenticação Kerberos/GSS. Desligar evita que o driver tente carregar a
        // biblioteca libgssapi (ausente no container) e escreva um erro falso no log ao conectar.
        return new NpgsqlConnectionStringBuilder(connectionString)
        {
            GssEncryptionMode = GssEncryptionMode.Disable,
        }.ConnectionString;
    }

    public static string FromDatabaseUrl(string databaseUrl)
    {
        var uri = new Uri(databaseUrl);
        var userInfo = uri.UserInfo.Split(':', 2);
        var username = Uri.UnescapeDataString(userInfo[0]);
        var password = userInfo.Length > 1 ? Uri.UnescapeDataString(userInfo[1]) : string.Empty;
        var database = uri.AbsolutePath.TrimStart('/');
        var port = uri.Port > 0 ? uri.Port : 5432;

        // Fora da máquina/rede do Docker, usa SSL sempre que o servidor oferecer (Render, Supabase).
        var isLocal = uri.Host is "localhost" or "127.0.0.1" or "db";
        var sslMode = isLocal ? "Disable" : "Prefer";

        return $"Host={uri.Host};Port={port};Database={database};Username={username};Password={password};SSL Mode={sslMode}";
    }
}
