using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.Json.Serialization;
using BurgerPix.Api;
using BurgerPix.Api.Auth;
using BurgerPix.Api.Background;
using BurgerPix.Api.Data;
using BurgerPix.Api.Domain;
using BurgerPix.Api.Errors;
using BurgerPix.Api.Gateway;
using BurgerPix.Api.Infrastructure;
using BurgerPix.Api.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding.Metadata;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

var builder = WebApplication.CreateBuilder(args);

// Em desenvolvimento, carrega o arquivo .env da raiz do repositório (o mesmo usado pelo Docker Compose).
// Variáveis já definidas no sistema têm prioridade (NoClobber). Em produção, só variáveis de ambiente.
if (builder.Environment.IsDevelopment())
{
    DotNetEnv.Env.NoClobber().TraversePath().Load();
    builder.Configuration.AddEnvironmentVariables();
}

builder.WebHost.ConfigureKestrel(kestrel => kestrel.Limits.MaxRequestBodySize = 1_000_000);

// ---------- Configurações tipadas, validadas na inicialização ----------
// Se faltar o token do gateway ou o segredo do JWT, a API nem sobe e o erro diz qual variável configurar.
builder.Services.AddOptions<GatewayOptions>()
    .Bind(builder.Configuration.GetSection(GatewayOptions.SectionName))
    .ValidateDataAnnotations()
    .ValidateOnStart();
builder.Services.AddOptions<JwtOptions>()
    .Bind(builder.Configuration.GetSection(JwtOptions.SectionName))
    .ValidateDataAnnotations()
    .ValidateOnStart();
builder.Services.AddOptions<PaymentOptions>()
    .Bind(builder.Configuration.GetSection(PaymentOptions.SectionName))
    .ValidateDataAnnotations()
    .ValidateOnStart();
builder.Services.Configure<OperatorOptions>(builder.Configuration.GetSection(OperatorOptions.SectionName));

builder.Services.AddSingleton(TimeProvider.System);

// ---------- Banco de dados (PostgreSQL) ----------
// Nos testes automatizados (ambiente "Testing") o banco é trocado por um em memória.
if (!builder.Environment.IsEnvironment("Testing"))
{
    builder.Services.AddDbContext<AppDbContext>(options =>
        options.UseNpgsql(
            ConnectionStringHelper.Resolve(builder.Configuration),
            npgsql => npgsql.EnableRetryOnFailure(3)));
}

// ---------- Autenticação JWT ----------
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
builder.Services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
    .Configure<IOptions<JwtOptions>>((bearer, jwtOptions) =>
    {
        var jwt = jwtOptions.Value;
        bearer.MapInboundClaims = false;
        bearer.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = jwt.Issuer,
            ValidateAudience = true,
            ValidAudience = jwt.Audience,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = TokenService.CreateKey(jwt.Secret),
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromSeconds(30),
            NameClaimType = "name",
            RoleClaimType = AuthPolicies.RoleClaim,
        };

        // Responde 401 no mesmo formato (ProblemDetails) dos outros erros da API.
        bearer.Events = new JwtBearerEvents
        {
            OnChallenge = async context =>
            {
                context.HandleResponse();
                context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                var problems = context.HttpContext.RequestServices.GetRequiredService<IProblemDetailsService>();
                await problems.WriteAsync(new ProblemDetailsContext
                {
                    HttpContext = context.HttpContext,
                    ProblemDetails = new ProblemDetails
                    {
                        Status = StatusCodes.Status401Unauthorized,
                        Title = "Não autenticado",
                        Detail = "Sua sessão expirou ou você não está logado. Faça login para continuar.",
                    },
                });
            },
            OnForbidden = async context =>
            {
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
                var problems = context.HttpContext.RequestServices.GetRequiredService<IProblemDetailsService>();
                await problems.WriteAsync(new ProblemDetailsContext
                {
                    HttpContext = context.HttpContext,
                    ProblemDetails = new ProblemDetails
                    {
                        Status = StatusCodes.Status403Forbidden,
                        Title = "Acesso negado",
                        Detail = "Você não tem permissão para fazer isso.",
                    },
                });
            },
        };
    });
builder.Services.AddAuthorization(options =>
    options.AddPolicy(AuthPolicies.Operator, policy =>
        policy.RequireAuthenticatedUser().RequireRole(AuthPolicies.RoleName(UserRole.Operator))));

// ---------- Serviços da aplicação ----------
// Hash de senha: PBKDF2-HMAC-SHA512 (padrão do Identity) com 210 mil iterações,
// o mínimo recomendado hoje pela OWASP para SHA-512 (o padrão do .NET é 100 mil).
builder.Services.Configure<PasswordHasherOptions>(options => options.IterationCount = 210_000);
builder.Services.AddScoped<IPasswordHasher<User>, PasswordHasher<User>>();
builder.Services.AddScoped<TokenService>();
builder.Services.AddScoped<AuthService>();
builder.Services.AddScoped<OrderService>();
builder.Services.AddScoped<PaymentService>();

// Cliente HTTP do gateway: base URL, timeout e token Bearer vêm da configuração (variáveis de ambiente).
builder.Services.AddHttpClient<IPaymentGateway, JuntosSeFazGateway>((services, client) =>
{
    var gateway = services.GetRequiredService<IOptions<GatewayOptions>>().Value;
    client.BaseAddress = new Uri(gateway.BaseUrl.TrimEnd('/') + "/");
    client.Timeout = TimeSpan.FromSeconds(gateway.TimeoutSeconds);
    client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", gateway.Token);
    client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
    client.DefaultRequestHeaders.UserAgent.ParseAdd("BurgerPix/1.0");
});

builder.Services.AddHostedService<PaymentExpirationWorker>();
builder.Services.AddHostedService<WebhookRegistrationWorker>();

// ---------- API: controllers, JSON, validação e erros ----------
builder.Services.AddControllers(options =>
    {
        // Faz os erros de validação usarem os nomes do JSON (camelCase), iguais aos campos do front.
        options.ModelMetadataDetailsProviders.Add(new SystemTextJsonValidationMetadataProvider());
    })
    .AddJsonOptions(options =>
        options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase)))
    .ConfigureApiBehaviorOptions(options =>
    {
        options.InvalidModelStateResponseFactory = context =>
        {
            var problem = new ValidationProblemDetails(context.ModelState)
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "Dados inválidos",
                Detail = "Corrija os campos destacados e tente novamente.",
            };
            problem.Extensions["traceId"] = context.HttpContext.TraceIdentifier;
            return new BadRequestObjectResult(problem) { ContentTypes = { "application/problem+json" } };
        };
    });

// Mesmo conversor de enum para o gerador de OpenAPI (documentação mostra "pending", "approved"...).
builder.Services.ConfigureHttpJsonOptions(options =>
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase)));

builder.Services.AddProblemDetails(options =>
    options.CustomizeProblemDetails = context =>
        context.ProblemDetails.Extensions.TryAdd("traceId", context.HttpContext.TraceIdentifier));
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();

builder.Services.AddBurgerPixRateLimiting(builder.Configuration);

var allowedOrigins = (builder.Configuration["Cors:Origins"] ?? "http://localhost:5173")
    .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
builder.Services.AddCors(options =>
    options.AddPolicy("web", policy => policy.WithOrigins(allowedOrigins).AllowAnyHeader().AllowAnyMethod()));

builder.Services.AddOpenApi(options => options.AddDocumentTransformer<BearerSecuritySchemeTransformer>());
builder.Services.AddHealthChecks().AddDbContextCheck<AppDbContext>("database");

// ---------- Pipeline HTTP ----------
var app = builder.Build();

await DatabaseInitializer.InitializeAsync(app);

app.UseExceptionHandler();
app.UseStatusCodePages();

// Cabeçalhos básicos de segurança em todas as respostas.
app.Use(async (context, next) =>
{
    context.Response.Headers.XContentTypeOptions = "nosniff";
    context.Response.Headers.XFrameOptions = "DENY";
    context.Response.Headers["Referrer-Policy"] = "no-referrer";
    await next();
});

if (!app.Environment.IsDevelopment())
{
    app.UseHsts();
}

app.UseCors("web");
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

app.MapOpenApi();
app.UseSwaggerUI(options =>
{
    options.SwaggerEndpoint("/openapi/v1.json", "BurgerPix API v1");
    options.RoutePrefix = "swagger";
    options.DocumentTitle = "BurgerPix API";
});

app.MapControllers();
app.MapHealthChecks("/health").AllowAnonymous();
app.MapGet("/", () => Results.Redirect("/swagger")).ExcludeFromDescription();

app.Run();

/// <summary>Exposto para os testes de integração (WebApplicationFactory).</summary>
public partial class Program;
