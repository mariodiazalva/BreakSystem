using BreakSystem.Web.Authorization;
using BreakSystem.Web.Data;
using BreakSystem.Web.Hubs;
using BreakSystem.Web.Middleware;
using BreakSystem.Web.Services;
using BreakSystem.Web.Services.Auth;
using BreakSystem.Web.Services.Email;
using BreakSystem.Web.Services.Storage;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Mvc;                                                                                                                                                     
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.ResponseCompression;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Serilog;
using System.IO.Compression;
using System.Text;
using System.Threading.RateLimiting;
using QuestPDF.Infrastructure;

QuestPDF.Settings.License = LicenseType.Community;

var builder = WebApplication.CreateBuilder(args);

// ─── Logging estructurado (Serilog): consola + archivo rotativo diario ──────
builder.Host.UseSerilog((context, services, configuration) => configuration
    .ReadFrom.Configuration(context.Configuration)
    .ReadFrom.Services(services)
    .Enrich.FromLogContext()
    .Enrich.WithProperty("Application", "BreakSystem.Web")
    .WriteTo.Console()
    .WriteTo.File(
        path: Path.Combine(AppContext.BaseDirectory, "Logs", "breaksystem-.log"),
        rollingInterval: RollingInterval.Day,
        retainedFileCountLimit: 14,
        shared: true));

// En desarrollo, escuchar en toda la red (no solo localhost) para probar desde otra PC.
if (builder.Environment.IsDevelopment())
{
    builder.WebHost.UseUrls("http://0.0.0.0:5233");
}

// ─── MVC + Razor (runtime compilation solo en dev) ──────────────────────────
var mvcBuilder = builder.Services.AddControllersWithViews(options =>
{
    options.Filters.Add(new AutoValidateAntiforgeryTokenAttribute());
})
.AddJsonOptions(options =>
{
    options.JsonSerializerOptions.PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.CamelCase;
    options.JsonSerializerOptions.DictionaryKeyPolicy = System.Text.Json.JsonNamingPolicy.CamelCase;
});

if (builder.Environment.IsDevelopment())
{
    mvcBuilder.AddRazorRuntimeCompilation();
}

builder.Services.AddAntiforgery(options =>
{
    options.HeaderName = "RequestVerificationToken";
});

// ─── Compresión + caché de respuesta ────────────────────────────────────────
builder.Services.AddResponseCompression(options =>
{
    options.EnableForHttps = true;
    options.Providers.Add<BrotliCompressionProvider>();
    options.Providers.Add<GzipCompressionProvider>();
});
builder.Services.Configure<BrotliCompressionProviderOptions>(o => o.Level = CompressionLevel.Fastest);
builder.Services.Configure<GzipCompressionProviderOptions>(o => o.Level = CompressionLevel.Fastest);

builder.Services.AddOutputCache(options =>
{
    options.AddBasePolicy(b => b.Cache().Expire(TimeSpan.FromSeconds(15)));
    options.AddPolicy("Landing", b => b.Cache().Expire(TimeSpan.FromMinutes(5)));
});

// ─── Caché distribuida + Data Protection (Redis si está configurado) ────────
// Si existe ConnectionStrings:Redis (o Redis:Connection), el estado compartido (sesión,
// claves de Data Protection, backplane de SignalR) va a Redis → habilita multi-instancia.
// Si no, cae al modo en memoria de un solo proceso (entorno local).
var redisConnection = builder.Configuration.GetConnectionString("Redis")
    ?? builder.Configuration["Redis:Connection"];
var useRedis = !string.IsNullOrWhiteSpace(redisConnection);

if (useRedis)
{
    builder.Services.AddStackExchangeRedisCache(options =>
    {
        options.Configuration = redisConnection;
        options.InstanceName = "BreakSystem:";
    });

    var redisOptions = StackExchange.Redis.ConfigurationOptions.Parse(redisConnection!);
    redisOptions.AbortOnConnectFail = false; // no tumbar el arranque si Redis no responde aún
    var multiplexer = StackExchange.Redis.ConnectionMultiplexer.Connect(redisOptions);

    builder.Services.AddDataProtection()
        .SetApplicationName("BreakSystem")
        .PersistKeysToStackExchangeRedis(multiplexer, "BreakSystem:DataProtection-Keys");
}
else
{
    builder.Services.AddDistributedMemoryCache();
    builder.Services.AddDataProtection().SetApplicationName("BreakSystem");
}

// ─── Sesión + cookies seguras ───────────────────────────────────────────────
builder.Services.AddSession(options =>
{
    options.IdleTimeout = TimeSpan.FromMinutes(30);
    options.Cookie.HttpOnly = true;
    options.Cookie.IsEssential = true;
    options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
    options.Cookie.Name = ".BreakSystem.Session";
});

// ─── Autenticación: cookie (web) + JWT Bearer (API móvil) ─────────────────
builder.Services.Configure<JwtOptions>(builder.Configuration.GetSection("Jwt"));
builder.Services.AddSingleton<IJwtTokenService, JwtTokenService>();

var jwtSigningKey = builder.Configuration["Jwt:SigningKey"];
var jwtEnabled = builder.Configuration.GetValue<bool>("Jwt:Enabled")
    && !string.IsNullOrWhiteSpace(jwtSigningKey);
var jwtIssuer = builder.Configuration["Jwt:Issuer"] ?? "BreakSystem";
var jwtAudience = builder.Configuration["Jwt:Audience"] ?? "BreakSystem.Api";

var authBuilder = builder.Services.AddAuthentication(options =>
    {
        options.DefaultScheme = AuthSchemes.Smart;
        options.DefaultChallengeScheme = CookieAuthenticationDefaults.AuthenticationScheme;
    })
    .AddPolicyScheme(AuthSchemes.Smart, "Cookie o Bearer", options =>
    {
        options.ForwardDefaultSelector = context =>
        {
            var authorization = context.Request.Headers.Authorization.ToString();
            if (!string.IsNullOrEmpty(authorization)
                && authorization.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
            {
                return JwtBearerDefaults.AuthenticationScheme;
            }

            return CookieAuthenticationDefaults.AuthenticationScheme;
        };
    })
    .AddCookie(options =>
    {
        options.LoginPath = "/Account/Login";
        options.LogoutPath = "/Account/Logout";
        options.AccessDeniedPath = "/Account/AccessDenied";
        options.SlidingExpiration = true;
        options.ExpireTimeSpan = TimeSpan.FromHours(8);
        options.Cookie.HttpOnly = true;
        options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
        options.Cookie.SameSite = SameSiteMode.Lax;
        options.Cookie.Name = ".BreakSystem.Auth";
        options.Events.OnRedirectToLogin = context =>
        {
            if (context.Request.Path.StartsWithSegments("/hubs")
                || context.Request.Path.StartsWithSegments("/api"))
            {
                context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                return Task.CompletedTask;
            }

            context.Response.Redirect(context.RedirectUri);
            return Task.CompletedTask;
        };

        options.Events.OnValidatePrincipal = async context =>
        {
            var sid = context.Principal?.FindFirst("sid")?.Value;
            if (string.IsNullOrEmpty(sid) || !Guid.TryParse(sid, out var sessionId))
            {
                return;
            }

            var now = DateTimeOffset.UtcNow;
            var lastCheck = context.Properties.GetString("sid.checked");
            if (lastCheck is not null
                && DateTimeOffset.TryParse(lastCheck, null, System.Globalization.DateTimeStyles.RoundtripKind, out var last)
                && now - last < TimeSpan.FromMinutes(2))
            {
                return;
            }

            var sessions = context.HttpContext.RequestServices.GetRequiredService<ISessionService>();
            if (!await sessions.IsActiveAsync(sessionId))
            {
                context.RejectPrincipal();
                await context.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
                return;
            }

            await sessions.TouchAsync(sessionId, context.HttpContext.Connection.RemoteIpAddress?.ToString());
            context.Properties.SetString("sid.checked", now.ToString("o"));
            context.ShouldRenew = true;
        };
    });

if (jwtEnabled)
{
    authBuilder.AddJwtBearer(JwtBearerDefaults.AuthenticationScheme, options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = jwtIssuer,
            ValidateAudience = true,
            ValidAudience = jwtAudience,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSigningKey!)),
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromMinutes(1),
        };
    });
}

builder.Services.AddAuthorization(options =>
{
    options.AddPolicy(Policies.SoloAdmin, p => p.RequireRole(RoleNames.Administrador));
    options.AddPolicy(Policies.PersonalInterno, p => p.RequireRole(RoleNames.Administrador, RoleNames.Asistente));
    options.AddPolicy(Policies.PortalCliente, p => p.RequireRole(RoleNames.Cliente));
});

// ─── Rate limiting (Fase 3): frena fuerza bruta / abuso por IP ──────────────
// Política "auth" para endpoints sensibles (login, recuperación de contraseña, 2FA).
// Ventana fija por IP; complementa al LoginAttemptTracker y al bloqueo de cuenta.
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy(RateLimitPolicies.Auth, httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 10,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0,
            }));
});

// ─── Forwarded headers (proxy / load balancer) ──────────────────────────────
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    options.KnownNetworks.Clear();
    options.KnownProxies.Clear();
});

// ─── Servicios de la aplicación ─────────────────────────────────────────────
builder.Services.AddSingleton<UserPresenceService>();
builder.Services.AddSingleton<LoginAttemptTracker>();
builder.Services.AddSingleton<FileValidationService>();
builder.Services.AddSingleton<CaptchaService>();
builder.Services.AddScoped<IAuditService, AuditService>();
builder.Services.AddScoped<ICalendarService, CalendarService>();
builder.Services.AddScoped<IPasswordResetService, PasswordResetService>();
builder.Services.AddScoped<IAccountLockoutService, AccountLockoutService>();
builder.Services.AddScoped<ISessionService, SessionService>();
builder.Services.AddSingleton<TotpService>();
builder.Services.Configure<BreakSystem.Web.Services.Email.EmailOptions>(builder.Configuration.GetSection("Email"));
builder.Services.Configure<BreakSystem.Web.Services.Email.NotificationEmailOptions>(builder.Configuration.GetSection("NotificationEmail"));
builder.Services.Configure<BreakSystem.Web.Services.Ai.AiOptions>(builder.Configuration.GetSection("Ai"));
builder.Services.Configure<BreakSystem.Web.Services.Storage.StorageOptions>(builder.Configuration.GetSection("Storage"));
builder.Services.Configure<BreakSystem.Web.Services.Tenancy.TenancyOptions>(builder.Configuration.GetSection("Tenancy"));

var emailMode = builder.Configuration["Email:Mode"] ?? "Log";
if (string.Equals(emailMode, "Smtp", StringComparison.OrdinalIgnoreCase))
{
    builder.Services.AddSingleton<IEmailSender, BreakSystem.Web.Services.Email.SmtpEmailSender>();
}
else
{
    builder.Services.AddSingleton<IEmailSender, LoggingEmailSender>();
}

var aiOptions = builder.Configuration.GetSection("Ai").Get<BreakSystem.Web.Services.Ai.AiOptions>() ?? new();
var openAiReady = aiOptions.Enabled
    && !string.IsNullOrWhiteSpace(aiOptions.ApiKey)
    && string.Equals(aiOptions.Provider, "OpenAI", StringComparison.OrdinalIgnoreCase);

builder.Services.AddSingleton<BreakSystem.Web.Services.Ai.LocalDocumentAiService>();

if (openAiReady)
{
    builder.Services.AddHttpClient<BreakSystem.Web.Services.Ai.OpenAiDocumentAiService>();
    builder.Services.AddSingleton<BreakSystem.Web.Services.Ai.IDocumentAiService>(sp =>
        sp.GetRequiredService<BreakSystem.Web.Services.Ai.OpenAiDocumentAiService>());
}
else
{
    builder.Services.AddSingleton<BreakSystem.Web.Services.Ai.IDocumentAiService>(sp =>
        sp.GetRequiredService<BreakSystem.Web.Services.Ai.LocalDocumentAiService>());
}
var signalRBuilder = builder.Services.AddSignalR();
if (useRedis)
{
    // Backplane: las notificaciones en tiempo real se propagan entre todas las instancias.
    signalRBuilder.AddStackExchangeRedis(redisConnection!);
}
builder.Services.AddSingleton<INotificationRealtimePublisher, NotificationRealtimePublisher>();
builder.Services.AddScoped<INotificationService, NotificationService>();
builder.Services.AddScoped<IUserEmailNotificationService, UserEmailNotificationService>();
var storageMode = builder.Configuration["Storage:Mode"] ?? "Local";
if (string.Equals(storageMode, "Blob", StringComparison.OrdinalIgnoreCase))
{
    builder.Services.AddSingleton<IFileStorageService, BlobFileStorageService>();
}
else
{
    builder.Services.AddSingleton<IFileStorageService, LocalFileStorageService>();
}
builder.Services.AddHostedService<BreakSystem.Web.Services.Background.ReminderBackgroundService>();
builder.Services.AddScoped<DatabaseInitializer>();
builder.Services.AddScoped<DemoDataSeeder>();

// ─── Capa de datos (Fase 2): Repository genérico + Unit of Work ─────────────
builder.Services.AddScoped(typeof(BreakSystem.Web.Repositories.IRepository<>), typeof(BreakSystem.Web.Repositories.EfRepository<>));
builder.Services.AddScoped<BreakSystem.Web.Repositories.IUnitOfWork, BreakSystem.Web.Repositories.UnitOfWork>();

// ─── Capa de aplicación (Fase 2): servicios de consulta (CQRS-lite) ─────────
builder.Services.AddScoped<BreakSystem.Web.Services.Expedientes.IExpedienteQueryService, BreakSystem.Web.Services.Expedientes.ExpedienteQueryService>();
builder.Services.AddScoped<BreakSystem.Web.Services.Expedientes.IExpedienteCatalogService, BreakSystem.Web.Services.Expedientes.ExpedienteCatalogService>();
builder.Services.AddScoped<BreakSystem.Web.Services.Expedientes.IExpedienteCommandService, BreakSystem.Web.Services.Expedientes.ExpedienteCommandService>();
builder.Services.AddScoped<BreakSystem.Web.Services.Expedientes.IExpedienteDetailService, BreakSystem.Web.Services.Expedientes.ExpedienteDetailService>();
builder.Services.AddScoped<BreakSystem.Web.Services.Documents.IDocumentVersionService, BreakSystem.Web.Services.Documents.DocumentVersionService>();
builder.Services.AddScoped<BreakSystem.Web.Services.Reportes.IAdminDashboardReportService, BreakSystem.Web.Services.Reportes.AdminDashboardReportService>();
builder.Services.AddScoped<BreakSystem.Web.Services.Reportes.IExpedienteReportService, BreakSystem.Web.Services.Reportes.ExpedienteReportService>();
builder.Services.AddScoped<BreakSystem.Web.Services.Search.IGlobalSearchService, BreakSystem.Web.Services.Search.GlobalSearchService>();
var tenancyEnabled = builder.Configuration.GetValue<bool>("Tenancy:Enabled");
if (tenancyEnabled)
{
    builder.Services.AddScoped<BreakSystem.Web.Services.Tenancy.ITenantContext, BreakSystem.Web.Services.Tenancy.HttpTenantContext>();
}
else
{
    builder.Services.AddScoped<BreakSystem.Web.Services.Tenancy.ITenantContext, BreakSystem.Web.Services.Tenancy.DefaultTenantContext>();
}
builder.Services.AddScoped<BreakSystem.Web.Services.Ai.IOcrService, BreakSystem.Web.Services.Ai.OcrService>();
builder.Services.AddScoped<BreakSystem.Web.Services.Ai.IRequirementValidator, BreakSystem.Web.Services.Ai.RequirementValidator>();
builder.Services.AddSingleton<BreakSystem.Web.Services.Ai.IObservationGenerator, BreakSystem.Web.Services.Ai.ObservationGenerator>();
builder.Services.AddScoped<BreakSystem.Web.Services.Ai.IPagoInsightService, BreakSystem.Web.Services.Ai.PagoInsightService>();
builder.Services.AddHttpClient<BreakSystem.Web.Services.Ai.OpenAiJarvisClient>();
builder.Services.AddScoped<BreakSystem.Web.Services.Ai.IJarvisAiClient>(sp =>
    sp.GetRequiredService<BreakSystem.Web.Services.Ai.OpenAiJarvisClient>());
builder.Services.AddScoped<BreakSystem.Web.Services.Ai.JarvisContextBuilder>();
builder.Services.AddScoped<BreakSystem.Web.Services.Ai.JarvisService>();
builder.Services.AddScoped<BreakSystem.Web.Services.Ai.IJarvisService, BreakSystem.Web.Services.Ai.JarvisOrchestratorService>();
builder.Services.AddScoped<BreakSystem.Web.Services.Security.ICspNonceService, BreakSystem.Web.Services.Security.CspNonceService>();
builder.Services.AddScoped<BreakSystem.Web.Services.Backup.IDataBackupService, BreakSystem.Web.Services.Backup.DataBackupService>();

// ─── EF Core + healthchecks ─────────────────────────────────────────────────
var isTesting = builder.Environment.IsEnvironment("Testing");

if (isTesting)
{
    builder.Services.AddDbContext<ApplicationDbContext>(options =>
        options.UseInMemoryDatabase("BreakSystemIntegrationTests"));
}
else
{
    var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");
    if (string.IsNullOrWhiteSpace(connectionString))
    {
        throw new InvalidOperationException(
            "Falta ConnectionStrings:DefaultConnection en configuración (appsettings / user-secrets).");
    }

    builder.Services.AddDbContext<ApplicationDbContext>(options =>
    {
        options.UseSqlServer(connectionString, sql => sql.EnableRetryOnFailure(
            maxRetryCount: 3,
            maxRetryDelay: TimeSpan.FromSeconds(5),
            errorNumbersToAdd: null));

        if (builder.Environment.IsDevelopment())
        {
            options.EnableSensitiveDataLogging();
            options.EnableDetailedErrors();
        }
    });
}

// Health checks: verifica que la app responde y que la BD es accesible (/healthz).
builder.Services.AddHealthChecks()
    .AddDbContextCheck<ApplicationDbContext>("database");

builder.Services.Configure<FormOptions>(options =>
{
    options.MultipartBodyLengthLimit = FileValidationService.MaxUploadBytes;
});

builder.Services.Configure<IISServerOptions>(options =>
{
    options.MaxRequestBodySize = FileValidationService.MaxUploadBytes;
});

builder.Services.AddHttpContextAccessor();

var app = builder.Build();

// ─── Inicialización de base de datos (migrar + sembrar) ─────────────────────
using (var scope = app.Services.CreateScope())
{
    var startupLogger = scope.ServiceProvider
        .GetRequiredService<ILoggerFactory>()
        .CreateLogger("BreakSystem.Startup");

    try
    {
        if (app.Environment.IsEnvironment("Testing"))
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            await db.Database.EnsureCreatedAsync();
            await BreakSystem.Web.Services.Testing.IntegrationTestSeeder.SeedAsync(db);
        }
        else
        {
            var initializer = scope.ServiceProvider.GetRequiredService<DatabaseInitializer>();
            await initializer.InitializeAsync();
        }
    }
    catch (Exception ex)
    {
        startupLogger.LogError(ex, "Falló la inicialización de la base de datos. La aplicación continuará.");
    }
}

// ─── Pipeline HTTP ──────────────────────────────────────────────────────────
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}
else
{
    app.UseDeveloperExceptionPage();
}

app.UseForwardedHeaders();

// Log estructurado por request (método, ruta, status, duración).
app.UseSerilogRequestLogging();

app.UseStatusCodePagesWithReExecute("/Home/Error", "?code={0}");

if (!app.Environment.IsDevelopment())
{
    app.UseHttpsRedirection();
}
app.UseResponseCompression();
app.UseStaticFiles();
app.UseSecurityHeaders();

app.UseRouting();
app.UseSession();
app.UseAuthentication();

// Marca presencia del usuario autenticado en cada request.
app.Use(async (context, next) =>
{
    if (context.User.Identity?.IsAuthenticated == true)
    {
        var userId = CurrentUser.GetIdOrNull(context.User);
        if (userId.HasValue)
        {
            var presence = context.RequestServices.GetRequiredService<UserPresenceService>();
            presence.MarkSeen(userId.Value);
        }
    }
    await next();
});

app.UseAuthorization();
app.UseRateLimiter();
app.UseOutputCache();

// Readiness: incluye la comprobación de BD. Liveness: solo confirma que el proceso responde.
app.MapHealthChecks("/healthz");
app.MapHealthChecks("/healthz/live", new HealthCheckOptions { Predicate = _ => false });
app.MapHub<NotificationsHub>("/hubs/notifications");

app.MapControllers();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.Run();

public partial class Program { }
