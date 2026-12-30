using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using SaskaituAgentas.Api.Analytics;
using SaskaituAgentas.Api.Auth;
using SaskaituAgentas.Api.Billing;
using SaskaituAgentas.Api.Configuration;
using SaskaituAgentas.Api.Controllers;
using SaskaituAgentas.Api.Data;
using SaskaituAgentas.Api.Extraction;
using SaskaituAgentas.Api.Models;
using SaskaituAgentas.Api.PriceSources;
using SaskaituAgentas.Api.Repositories;
using SaskaituAgentas.Api.Services;
using SaskaituAgentas.Api.Storage;
using SaskaituAgentas.Api.Subscriptions;

// Docker HEALTHCHECK: `dotnet SaskaituAgentas.Api.dll healthcheck` – be curl/wget vykdymo aplinkos atvaizde.
if (args is ["healthcheck", ..])
    return await HealthCheckProbe.RunAsync(args.Length > 1 ? args[1] : "http://localhost:8080/health/live");

// .env → aplinkos kintamieji (turi būti prieš CreateBuilder, kad pakliūtų į konfigūraciją).
var dotEnvPath = DotEnv.Load();

var builder = WebApplication.CreateBuilder(args);
builder.AddAppObservability(); // JSON žurnalai, atvirkštinis tarpinis serveris

var connectionString = builder.Configuration.GetConnectionString("Default");
if (string.IsNullOrWhiteSpace(connectionString))
    throw new InvalidOperationException("Nenurodyta ConnectionStrings:Default (pvz. .env faile: ConnectionStrings__Default=...).");

builder.Services.AddDbContext<AppDbContext>(options => options
    .UseNpgsql(connectionString)
    .UseSnakeCaseNamingConvention());

// Nustatymai (validuojami paleidžiant – klaidinga konfigūracija neleidžia startuoti)
builder.Services.AddOptions<JwtSettings>().BindConfiguration(JwtSettings.Section).ValidateDataAnnotations().ValidateOnStart();
builder.Services.AddOptions<AdminSettings>().BindConfiguration(AdminSettings.Section);
builder.Services.AddOptions<MfaSettings>().BindConfiguration(MfaSettings.Section).ValidateDataAnnotations().ValidateOnStart();
builder.Services.AddOptions<LockoutSettings>().BindConfiguration(LockoutSettings.Section).ValidateDataAnnotations().ValidateOnStart();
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
// Data Protection: MFA paslapčių ir dokumentų šifravimo raktai. Raktai turi išlikti tarp paleidimų (nuolatinis tomas,
// įtrauktas į atsargines kopijas) – juos praradus nebeįmanoma iššifruoti dokumentų ir MFA paslapčių.
var keysPath = Path.GetFullPath(Path.Combine(builder.Environment.ContentRootPath,
    builder.Configuration["DataProtection:KeysPath"] is { Length: > 0 } configuredKeys ? configuredKeys : "storage/keys"));
if (OperatingSystem.IsWindows()) Directory.CreateDirectory(keysPath);
else Directory.CreateDirectory(keysPath, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
builder.Services.AddDataProtection()
    .SetApplicationName("saskaitu-agentas")
    .PersistKeysToFileSystem(new DirectoryInfo(keysPath));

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
builder.Services.AddSingleton<MfaProtection>();
builder.Services.AddScoped<ISessionIssuer, SessionIssuer>();
builder.Services.AddSingleton<IEmailSender, LoggingEmailSender>();
builder.Services.AddScoped<IAuthService, AuthService>();
builder.Services.AddScoped<IHouseholdService, HouseholdService>();
builder.Services.AddScoped<IContractService, ContractService>();
builder.Services.AddScoped<IProviderService, ProviderService>();
builder.Services.AddScoped<IAdminService, AdminService>();
builder.Services.AddScoped<IDocumentService, DocumentService>();

// Duomenų subjekto teisės (kopija, ištrynimas) ir saugojimo terminų valymas
builder.Services.AddScoped<IPrivacyService, PrivacyService>();
builder.Services.AddOptions<RetentionSettings>().BindConfiguration(RetentionSettings.Section).ValidateDataAnnotations().ValidateOnStart();
builder.Services.AddSingleton<RetentionWorker>();
builder.Services.AddHostedService(sp => sp.GetRequiredService<RetentionWorker>());

// Pasiūlymų katalogas ir pigesnių pasiūlymų rekomendacijos
builder.Services.AddScoped<IOfferCatalogService, OfferCatalogService>();
builder.Services.AddScoped<IRecommendationService, RecommendationService>();
builder.Services.AddScoped<ISwitchRequestService, SwitchRequestService>();

// NEXT-02: šeimos narių prieigos (kvietimai, vaidmenys, „tik peržiūra“)
builder.Services.AddOptions<AppSettings>().BindConfiguration(AppSettings.Section).ValidateDataAnnotations().ValidateOnStart();
builder.Services.AddScoped<IHouseholdMembersService, HouseholdMembersService>();

// NEXT-01: mokėjimai (Paysera), sąskaitos, prenumerata
builder.Services.AddOptions<PaymentSettings>().BindConfiguration(PaymentSettings.Section)
    .Validate(s => s.Provider != PaymentProviderKind.Test || s.AllowTestProviderInProduction || !builder.Environment.IsProduction(),
        "Produkcijoje bandomasis mokėjimų tiekėjas neleidžiamas: Payments:Provider=Paysera arba None.")
    .Validate(s => s.Provider != PaymentProviderKind.Paysera || (s.Paysera.ProjectId > 0 && !string.IsNullOrEmpty(s.Paysera.Password)),
        "Paysera: nurodykite Payments:Paysera:ProjectId ir Payments:Paysera:Password.")
    .ValidateOnStart();
builder.Services.AddSingleton<TestPaymentProvider>();
builder.Services.AddSingleton<PayseraPaymentProvider>();
builder.Services.AddSingleton<IPaymentProvider>(sp => sp.GetRequiredService<IOptions<PaymentSettings>>().Value.Provider switch
{
    PaymentProviderKind.Paysera => sp.GetRequiredService<PayseraPaymentProvider>(),
    PaymentProviderKind.None => new NoPaymentProvider(),
    _ => sp.GetRequiredService<TestPaymentProvider>(),
});
builder.Services.AddScoped<IBillingService, BillingService>();
builder.Services.AddHostedService<BillingWorker>();

// NEXT-03: TV ir prenumeratų analizė
builder.Services.AddScoped<ISubscriptionService, SubscriptionService>();

// NEXT-04: kainoraščių gavimas iš leidžiamų šaltinių (robots.txt, identifikuojantis User-Agent)
builder.Services.AddOptions<PriceSourceSettings>().BindConfiguration(PriceSourceSettings.Section).ValidateDataAnnotations().ValidateOnStart();
builder.Services.AddHttpClient(PriceImportService.HttpClientName, (sp, http) =>
    {
        http.Timeout = TimeSpan.FromSeconds(60);
        http.DefaultRequestHeaders.UserAgent.ParseAdd(sp.GetRequiredService<IOptions<PriceSourceSettings>>().Value.UserAgent);
    })
    .RemoveAllLoggers(); // ENTSO-E raktas – užklausos adrese, todėl adresų į žurnalą nerašome
builder.Services.AddSingleton<RobotsTxtChecker>();
builder.Services.AddScoped<IPriceImportService, PriceImportService>();
builder.Services.AddHostedService<PriceImportWorker>();

// NEXT-05: realių sutaupymų analitika ir mėnesio ataskaitos
builder.Services.AddScoped<IAnalyticsService, AnalyticsService>();
builder.Services.AddHostedService<MonthlyReportWorker>();

// Privati dokumentų saugykla (failų sistema už žiniatinklio šaknies; failai pasiekiami tik per API)
// Failai šifruojami (Documents:EncryptAtRest) ir prieš įrašant patikrinami antivirusine programa (Antivirus:Mode).
builder.Services.AddSingleton<LocalDocumentStorage>();
builder.Services.AddSingleton<IDocumentStorage>(sp =>
    sp.GetRequiredService<IOptions<DocumentSettings>>().Value.EncryptAtRest
        ? new EncryptedDocumentStorage(sp.GetRequiredService<LocalDocumentStorage>(), sp.GetRequiredService<IDataProtectionProvider>())
        : sp.GetRequiredService<LocalDocumentStorage>());
builder.Services.AddOptions<AntivirusSettings>().BindConfiguration(AntivirusSettings.Section).ValidateDataAnnotations()
    .Validate(s => s.Mode != AntivirusMode.Disabled || s.AllowDisabledInProduction || !builder.Environment.IsProduction(),
        "Produkcijoje būtinas antivirusinis tikrinimas (Antivirus:Mode=ClamAv) arba aiškiai Antivirus:AllowDisabledInProduction=true.")
    .ValidateOnStart();
builder.Services.AddSingleton<IVirusScanner>(sp =>
    sp.GetRequiredService<IOptions<AntivirusSettings>>().Value.Mode == AntivirusMode.ClamAv
        ? ActivatorUtilities.CreateInstance<ClamAvScanner>(sp)
        : new DisabledVirusScanner());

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
            OnTokenValidated = SessionValidator.ValidateAsync, // teiginiai sutikrinami su DB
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
// Vaidmenys: Customer – klientų maršrutai, Admin – /api/admin/* (administratorius turi ir savo namų ūkį).
// Administratoriaus maršrutams reikia ir MFA patvirtintos sesijos (Mfa:RequiredForAdmins).
var adminRequiresMfa = builder.Configuration.GetValue(MfaSettings.Section + ":" + nameof(MfaSettings.RequiredForAdmins), true);
builder.Services.AddAuthorizationBuilder()
    .AddPolicy(Policies.Admin, p =>
    {
        p.RequireAuthenticatedUser().RequireRole(nameof(UserRole.Admin));
        if (adminRequiresMfa) p.RequireClaim(AppClaims.AuthMethods, AppClaims.MfaMethod);
    })
    .AddPolicy(Policies.Customer, p => p.RequireAuthenticatedUser().RequireRole(nameof(UserRole.Customer), nameof(UserRole.Admin)));

// Užklausų ribojimas: bendras limitas + griežtesni autentifikacijai, įkėlimams ir brangiems veiksmams
builder.Services.AddAppRateLimiting(builder.Configuration);

// CORS – frontend'as kitoje kilmėje (Next.js)
builder.Services.AddCors(options => options.AddPolicy(CorsSettings.FrontendPolicy, policy => policy
    .WithOrigins(corsSettings.GetOrigins())
    .AllowAnyHeader()
    .AllowAnyMethod()
    .AllowCredentials()
    .WithExposedHeaders("Location")));

builder.Services.AddControllers(o => o.Filters.Add<ViewerReadOnlyFilter>())
    .AddJsonOptions(o => o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddProblemDetails();
builder.Services.AddOpenApi(options => options.AddDocumentTransformer<SessionSecuritySchemeTransformer>());

// Sveikatos patikros: /health/live – procesas gyvas; /health/ready – pasiekiama DB
builder.Services.AddHealthChecks()
    .AddDbContextCheck<AppDbContext>("database", tags: [HealthChecks.ReadyTag])
    .AddCheck<ClamAvHealthCheck>("antivirus");

var app = builder.Build();

if (dotEnvPath is not null)
    app.Logger.LogInformation("Konfigūracija papildyta iš {DotEnvPath}", dotEnvPath);

// Migracijos paleidžiant (Development – numatytai; produkcijoje – Database__MigrateOnStartup=true).
// EF Core naudoja migracijų užraktą, todėl kelios kopijos vienu metu migracijų nedubliuoja.
if (app.Configuration.GetValue<bool>("Database:MigrateOnStartup"))
{
    using var scope = app.Services.CreateScope();
    await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.MigrateAsync();
}

app.UseAppForwardedHeaders();
app.UseSecurityHeaders();
app.UseRequestLogging();
app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseAppMetrics();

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
app.UseAuthentication();
app.UseRateLimiter(); // po autentifikacijos – limitai skaičiuojami vartotojui, ne tik IP
app.UseAuthorization();

app.MapControllers();
app.MapHealthChecks();
app.MapAppMetrics();

await app.RunAsync();
return 0;

public partial class Program;
