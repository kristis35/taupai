using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using SaskaituAgentas.Api.Auth;
using SaskaituAgentas.Api.Configuration;
using SaskaituAgentas.Api.Controllers;
using SaskaituAgentas.Api.Data;
using SaskaituAgentas.Api.Extraction;
using SaskaituAgentas.Api.Models;
using SaskaituAgentas.Api.Repositories;
using SaskaituAgentas.Api.Services;
using SaskaituAgentas.Api.Storage;

// .env → aplinkos kintamieji (turi būti prieš CreateBuilder, kad pakliūtų į konfigūraciją).
var dotEnvPath = DotEnv.Load();

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("Default");
if (string.IsNullOrWhiteSpace(connectionString))
    throw new InvalidOperationException("Nenurodyta ConnectionStrings:Default (pvz. .env faile: ConnectionStrings__Default=...).");

builder.Services.AddDbContext<AppDbContext>(options => options
    .UseNpgsql(connectionString)
    .UseSnakeCaseNamingConvention());

// Nustatymai (validuojami paleidžiant – klaidinga konfigūracija neleidžia startuoti)
builder.Services.AddOptions<JwtSettings>().BindConfiguration(JwtSettings.Section).ValidateDataAnnotations().ValidateOnStart();
builder.Services.AddOptions<AdminSettings>().BindConfiguration(AdminSettings.Section);
builder.Services.AddOptions<PasswordResetSettings>().BindConfiguration(PasswordResetSettings.Section).ValidateDataAnnotations().ValidateOnStart();
builder.Services.AddOptions<SessionCookieSettings>().BindConfiguration(SessionCookieSettings.Section).ValidateDataAnnotations()
    .Validate(s => s.SameSite != SameSiteMode.None || s.Secure, "SessionCookies:SameSite=None reikalauja Secure=true.")
    .ValidateOnStart();
builder.Services.AddOptions<DocumentSettings>().BindConfiguration(DocumentSettings.Section).ValidateDataAnnotations()
    .Validate(s => s.MaxFileSizeBytes < DocumentsController.UploadRequestLimit, "Documents:MaxFileSizeBytes turi būti mažesnis nei 51 MB.")
    .ValidateOnStart();
builder.Services.AddOptions<AiSettings>().BindConfiguration(AiSettings.Section).ValidateDataAnnotations()
    .Validate(s => s.JobLease > s.RequestTimeout * 2, "Ai:JobLease turi būti ilgesnis nei du Ai:RequestTimeout (užklausa su pakartojimu).")
    .ValidateOnStart();
var corsSettings = builder.Configuration.GetSection(CorsSettings.Section).Get<CorsSettings>() ?? new CorsSettings();
builder.Services.AddSingleton(corsSettings);

// Repositories
builder.Services.AddScoped<IHouseholdRepository, HouseholdRepository>();
builder.Services.AddScoped<IContractRepository, ContractRepository>();
builder.Services.AddScoped<IProviderRepository, ProviderRepository>();
builder.Services.AddScoped<IUserRepository, UserRepository>();
builder.Services.AddScoped<IDocumentRepository, DocumentRepository>();
builder.Services.AddScoped<IOfferRepository, OfferRepository>();
builder.Services.AddScoped<ISwitchRequestRepository, SwitchRequestRepository>();
builder.Services.AddScoped<IAdminRepository, AdminRepository>();

// Services
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<IPasswordHasher<User>, PasswordHasher<User>>();
builder.Services.AddSingleton<ITokenService, TokenService>();
builder.Services.AddSingleton<ISessionCookies, SessionCookies>();
builder.Services.AddSingleton<IEmailSender, LoggingEmailSender>();
builder.Services.AddScoped<IAuthService, AuthService>();
builder.Services.AddScoped<IHouseholdService, HouseholdService>();
builder.Services.AddScoped<IContractService, ContractService>();
builder.Services.AddScoped<IProviderService, ProviderService>();
builder.Services.AddScoped<IAdminService, AdminService>();
builder.Services.AddScoped<IDocumentService, DocumentService>();

// Pasiūlymų katalogas ir pigesnių pasiūlymų rekomendacijos
builder.Services.AddScoped<IOfferCatalogService, OfferCatalogService>();
builder.Services.AddScoped<IRecommendationService, RecommendationService>();
builder.Services.AddScoped<ISwitchRequestService, SwitchRequestService>();

// Privati dokumentų saugykla (failų sistema už žiniatinklio šaknies; failai pasiekiami tik per API)
builder.Services.AddSingleton<IDocumentStorage, LocalDocumentStorage>();

// AI dokumentų duomenų ištraukimas: PDF teksto sluoksnis → Claude API (struktūrizuotas atsakymas).
// Užduotys saugomos DB ir vykdomos fone (kartojant laikinas klaidas); vartotojas rezultatą patvirtina ar pataiso.
builder.Services.AddScoped<IDocumentExtractionService, DocumentExtractionService>();
builder.Services.AddSingleton<IDocumentTextExtractor, PdfPigTextExtractor>();
builder.Services.AddSingleton<IDocumentAiExtractor, AnthropicDocumentAiExtractor>();
builder.Services.AddSingleton<IExtractionQueue, ExtractionQueue>();
builder.Services.AddScoped<ExtractionProcessor>();
builder.Services.AddHostedService<ExtractionWorker>();

// Autentifikacija: JWT iš HttpOnly sesijos slapuko (Authorization: Bearer antraštė, jei yra, turi pirmenybę)
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
builder.Services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
    .Configure<IOptions<JwtSettings>, ISessionCookies>((options, jwt, cookies) =>
    {
        options.Events = new JwtBearerEvents
        {
            OnMessageReceived = context =>
            {
                if (string.IsNullOrEmpty(context.Request.Headers.Authorization))
                    context.Token = cookies.ReadAccessToken(context.Request);
                return Task.CompletedTask;
            },
        };
        options.MapInboundClaims = false; // paliekame „sub“, „email“ ir t. t. kaip yra
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidIssuer = jwt.Value.Issuer,
            ValidAudience = jwt.Value.Audience,
            IssuerSigningKey = TokenService.CreateSigningKey(jwt.Value),
            NameClaimType = "name",
            RoleClaimType = AppClaims.Role,
            ClockSkew = TimeSpan.FromSeconds(30),
        };
    });
// Vaidmenys: Customer – klientų maršrutai, Admin – /api/admin/* (administratorius turi ir savo namų ūkį)
builder.Services.AddAuthorizationBuilder()
    .AddPolicy(Policies.Admin, p => p.RequireAuthenticatedUser().RequireRole(nameof(UserRole.Admin)))
    .AddPolicy(Policies.Customer, p => p.RequireAuthenticatedUser().RequireRole(nameof(UserRole.Customer), nameof(UserRole.Admin)));

// Užklausų ribojimas autentifikacijos maršrutams (apsauga nuo slaptažodžių spėliojimo)
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy(AuthController.RateLimitPolicy, http => RateLimitPartition.GetFixedWindowLimiter(
        http.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = builder.Configuration.GetValue("RateLimiting:AuthPermitsPerMinute", 20),
            Window = TimeSpan.FromMinutes(1),
        }));
});

// CORS – frontend'as kitoje kilmėje (Next.js)
builder.Services.AddCors(options => options.AddPolicy(CorsSettings.FrontendPolicy, policy => policy
    .WithOrigins(corsSettings.GetOrigins())
    .AllowAnyHeader()
    .AllowAnyMethod()
    .AllowCredentials()
    .WithExposedHeaders("Location")));

builder.Services.AddControllers()
    .AddJsonOptions(o => o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddProblemDetails();
builder.Services.AddOpenApi(options => options.AddDocumentTransformer<SessionSecuritySchemeTransformer>());

// Sveikatos patikros: /health/live – procesas gyvas; /health/ready – pasiekiama DB
builder.Services.AddHealthChecks()
    .AddDbContextCheck<AppDbContext>("database", tags: [HealthChecks.ReadyTag]);

var app = builder.Build();

if (dotEnvPath is not null)
    app.Logger.LogInformation("Konfigūracija papildyta iš {DotEnvPath}", dotEnvPath);

if (app.Environment.IsDevelopment() && app.Configuration.GetValue<bool>("Database:MigrateOnStartup"))
{
    using var scope = app.Services.CreateScope();
    await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.MigrateAsync();
}

app.UseExceptionHandler();
app.UseStatusCodePages();

if (app.Environment.IsDevelopment() || app.Configuration.GetValue<bool>("Swagger:Enabled"))
{
    app.MapOpenApi(); // /openapi/v1.json
    app.UseSwaggerUI(o =>
    {
        o.SwaggerEndpoint("/openapi/v1.json", "SąskaitųAgentas API v1");
        o.RoutePrefix = "swagger";
        o.DocumentTitle = "SąskaitųAgentas API";
    });
}

app.UseCors(CorsSettings.FrontendPolicy);
app.UseMiddleware<OriginCheckMiddleware>(); // CSRF: keičiančios užklausos tik iš leidžiamų kilmių
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();
app.MapHealthChecks();

app.Run();

public partial class Program;
