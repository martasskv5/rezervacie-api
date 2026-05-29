// auth stuff https://medium.com/codex/securing-the-net-9-app-signup-login-jwt-refresh-tokens-and-role-based-access-with-postgresql-43df24fd0ba2
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Rezervacie.Api.Data;
using Rezervacie.Api.Models;
using Rezervacie.Api.Services;
using Microsoft.OpenApi;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.FileProviders;
using Microsoft.IdentityModel.Tokens;
using System.Text;
using System.IO;

var builder = WebApplication.CreateBuilder(args);

// Configure CORS for frontend (development)
var allowedOrigins = builder.Configuration["AllowedOrigins"] ?? "http://localhost:4200";
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowFrontend", policy =>
    {
        policy.WithOrigins(allowedOrigins.Split(';'))
              .AllowAnyHeader()
              .AllowAnyMethod()
              .AllowCredentials();
    });
});

// Add services to the container.
var connectionString = builder.Configuration.GetConnectionString("default")
    ?? throw new InvalidOperationException("Connection string 'default' was not found.");
builder.Services.AddDbContext<ApplicationDbContext>(options => options.UseNpgsql(
    connectionString,
    npgsqlOptions => npgsqlOptions.EnableRetryOnFailure(
        maxRetryCount: 5,
        maxRetryDelay: TimeSpan.FromSeconds(2),
        errorCodesToAdd: null)));

builder.Services.AddAuthorization(options =>
{
    options.AddPolicy("TwoFactorRequired", policy =>
    {
        policy.AddAuthenticationSchemes(JwtBearerDefaults.AuthenticationScheme);
        policy.RequireAuthenticatedUser();
        policy.RequireClaim("TwoFactorEnabled", bool.TrueString);
    });

    options.AddPolicy("AuthenticatedOnly", policy =>
    {
        policy.AddAuthenticationSchemes(JwtBearerDefaults.AuthenticationScheme);
        policy.RequireAuthenticatedUser();
    });

    options.DefaultPolicy = options.GetPolicy("TwoFactorRequired")!;
});

// Authentication - JWT Bearer
builder.Services.AddAuthentication(options =>
{
    options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
    options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
    options.DefaultScheme = JwtBearerDefaults.AuthenticationScheme;
})
.AddJwtBearer(options =>
{
    options.SaveToken = true;
    options.RequireHttpsMetadata = false;
    var jwtSecret = builder.Configuration["JWT:Secret"]
        ?? throw new InvalidOperationException("JWT:Secret is not configured.");

    options.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuer = true,
        ValidateAudience = true,
        ValidAudience = builder.Configuration["JWT:ValidAudience"],
        ValidIssuer = builder.Configuration["JWT:ValidIssuer"],
        ClockSkew = TimeSpan.Zero,
        IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSecret))
    };
    if (builder.Environment.IsDevelopment())
    {
        options.Events = new JwtBearerEvents
        {
            OnAuthenticationFailed = context =>
            {
                // Sanitize error message - remove newlines and control characters
                var sanitizedMessage = context.Exception.Message
                    .Replace("\n", " ")
                    .Replace("\r", " ")
                    .Replace("\t", " ");
                context.Response.Headers["X-Debug-Error"] = sanitizedMessage;
                return Task.CompletedTask;
            }
        };
    }
});

// For Identity
builder.Services.AddIdentityApiEndpoints<ApplicationUser>()
                .AddRoles<IdentityRole>()
                .AddEntityFrameworkStores<ApplicationDbContext>();
                // .AddDefaultTokenProviders();

builder.Services.Configure<IdentityOptions>(options =>
{
    // Vyžadovať potvrdený e-mail pre úspešné prihlásenie
    options.SignIn.RequireConfirmedEmail = true;
});

// Email sender service
builder.Services.AddHttpClient();
builder.Services.AddSingleton<EmailSender>();
builder.Services.AddSingleton<IEmailSender<ApplicationUser>>(sp => sp.GetRequiredService<EmailSender>());
builder.Services.AddSingleton<TwoFactorAuthenticationService>();

// builder.Services.AddIdentityCore<ApplicationUser>()
//                 .AddRoles<IdentityRole>()
//                 .AddEntityFrameworkStores<AppDbContext>()
//                 .AddDefaultTokenProviders();

// Suppress redirect to login for API
// builder.Services.ConfigureApplicationCookie(options =>
// {
//     options.Events.OnRedirectToLogin = context =>
//     {
//         context.Response.StatusCode = 401;
//         return Task.CompletedTask;
//     };
// });

builder.Services.AddScoped<ITokenService, TokenService>();

// Cloudflare Turnstile service for bot protection
builder.Services.AddHttpClient<TurnstileService>();
builder.Services.AddScoped<TurnstileFilter>();

// Persist Data Protection keys in a configurable directory for container scenarios.
// This prevents key loss on container recreation when a volume is mounted.
var dataProtectionPath = builder.Configuration["DataProtection:KeysPath"]
    ?? Environment.GetEnvironmentVariable("DataProtection__KeysPath")
    ?? "/tmp/rezervacie-api/DataProtection-Keys";

var dataProtectionBuilder = builder.Services
    .AddDataProtection()
    .SetApplicationName("rezervacie-api")
    .PersistKeysToFileSystem(new DirectoryInfo(dataProtectionPath));

// Optional: encrypt at rest when a certificate path/password are provided.
var dataProtectionCertPath = builder.Configuration["DataProtection:CertificatePath"]
    ?? Environment.GetEnvironmentVariable("DataProtection__CertificatePath");

if (!string.IsNullOrWhiteSpace(dataProtectionCertPath))
{
    dataProtectionBuilder.ProtectKeysWithCertificate(dataProtectionCertPath);
}

builder.Services.AddControllers();
// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddSwaggerGen(option =>
{
    option.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "Rezervacie.Api",
        Version = "v1"
    });

    option.AddServer(new OpenApiServer
    {
        Url = "/",
        Description = "DEV path"
    });

    // Configure servers for pathBase if it exists
    var pathBase = Environment.GetEnvironmentVariable("PATH_BASE") ?? builder.Configuration["PATH_BASE"];
    if (!string.IsNullOrEmpty(pathBase))
    {
        option.AddServer(new OpenApiServer
        {
            Url = pathBase,
            Description = "API proxy path"
        });
    }

    option.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        In = ParameterLocation.Header,
        Description = "Please enter a valid token",
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        BearerFormat = "JWT",
        Scheme = "Bearer"
    });

    option.AddSecurityRequirement((doc) => new OpenApiSecurityRequirement()
    {
        [new OpenApiSecuritySchemeReference("Bearer", doc)] = ["readAccess", "writeAccess"]
    });
});


var app = builder.Build();

// Set the base path for the app when behind a reverse proxy
var pathBase = Environment.GetEnvironmentVariable("PATH_BASE") ?? app.Configuration["PATH_BASE"];
if (!string.IsNullOrEmpty(pathBase))
{
    app.UsePathBase(pathBase);
}

// Map Identity API endpoints (login, refresh, etc.) - COMMENTED OUT: using custom AuthController endpoints instead
// app.MapIdentityApi<ApplicationUser>();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

// In container/proxy deployments we usually terminate TLS at the edge (nginx/ingress),
// so redirect only when explicitly enabled or in local development.
var enableHttpsRedirect = app.Environment.IsDevelopment()
    || app.Configuration.GetValue<bool>("ASPNETCORE_HTTPS_REDIRECT")
    || app.Configuration.GetValue<bool>("HttpsRedirection:Enabled");

if (enableHttpsRedirect)
{
    app.UseHttpsRedirection();
}

var imageFilesPath = Path.Combine(builder.Environment.ContentRootPath, "www", "rezervacie-images");
if (!Directory.Exists(imageFilesPath))
{
    Directory.CreateDirectory(imageFilesPath);
}

app.UseStaticFiles(new StaticFileOptions
{
    FileProvider = new PhysicalFileProvider(imageFilesPath),
    RequestPath = "/images"
});

// Use these middlewares before app.MapControllers()
app.UseAuthentication();
app.UseAuthorization();

// Enable CORS early in the pipeline
app.UseCors("AllowFrontend");

app.UseAuthentication();
app.UseAuthorization();

app.MapGet("/", () => Results.Ok(new { status = "ok", service = "rezervacie-api", timestamp = DateTime.UtcNow, pathBase }));

app.MapControllers();

app.Run();
