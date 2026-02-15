// auth stuff https://medium.com/codex/securing-the-net-9-app-signup-login-jwt-refresh-tokens-and-role-based-access-with-postgresql-43df24fd0ba2
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Rezervacie.Api.Data;
using Rezervacie.Api.Models;
using Rezervacie.Api.Services;
using Microsoft.OpenApi;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using System.Text;
var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
string connectionString = builder.Configuration.GetConnectionString("default");
builder.Services.AddDbContext<ApplicationDbContext>(options => options.UseNpgsql(connectionString));

builder.Services.AddAuthorization();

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
    options.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuer = true,
        ValidateAudience = true,
        ValidAudience = builder.Configuration["JWT:ValidAudience"],
        ValidIssuer = builder.Configuration["JWT:ValidIssuer"],
        ClockSkew = TimeSpan.Zero,
        IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(builder.Configuration["JWT:Secret"]))
    };
    if (builder.Environment.IsDevelopment())
    {
        options.Events = new JwtBearerEvents
        {
            OnAuthenticationFailed = context =>
            {
                context.Response.Headers.Add("X-Debug-Error", context.Exception.Message);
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
builder.Services.AddSingleton<Microsoft.AspNetCore.Identity.IEmailSender<ApplicationUser>, Rezervacie.Api.Services.EmailSender>();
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

builder.Services.AddControllers();
// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddOpenApi();
builder.Services.AddSwaggerGen(option =>
{
    option.SwaggerDoc("v1", new Microsoft.OpenApi.OpenApiInfo
    {
        Title = "Rezervacie.Api",
        Version = "v1"
    });

    // Exclude Identity API register endpoint to avoid conflict with custom AuthController
    option.DocInclusionPredicate((docName, apiDesc) =>
    {
        // Exclude the MapIdentityApi /register endpoint
        if (apiDesc.RelativePath == "register" && apiDesc.HttpMethod == "POST")
        {
            // Only include if it's from our AuthController
            return apiDesc.ActionDescriptor.DisplayName?.Contains("AuthController") ?? false;
        }
        if (apiDesc.RelativePath == "login" && apiDesc.HttpMethod == "POST")
        {
            // Only include if it's from our AuthController
            return apiDesc.ActionDescriptor.DisplayName?.Contains("AuthController") ?? false;
        }
        return true;
    });

    option.AddSecurityDefinition("Bearer", new Microsoft.OpenApi.OpenApiSecurityScheme
    {
        In = Microsoft.OpenApi.ParameterLocation.Header,
        Description = "Please enter a valid token",
        Name = "Authorization",
        Type = Microsoft.OpenApi.SecuritySchemeType.Http,
        BearerFormat = "JWT",
        Scheme = "Bearer"
    });

    option.AddSecurityRequirement((doc) => new OpenApiSecurityRequirement()
    {
        [new OpenApiSecuritySchemeReference("Bearer", doc)] = ["readAccess", "writeAccess"]
    });
});


var app = builder.Build();

// Map Identity API endpoints (login, refresh, etc.) - COMMENTED OUT: using custom AuthController.Login instead
app.MapIdentityApi<ApplicationUser>();

// Configure the HTTP request pipeline.
// if (app.Environment.IsDevelopment())
// {
    app.MapOpenApi();
    app.UseSwagger();
    app.UseSwaggerUI();
// }

app.UseHttpsRedirection();

// Use these middlewares before app.MapControllers()

app.UseAuthentication();
app.UseAuthorization();

app.MapGet("/", () => Results.Ok(new { status = "ok", service = "rezervacie-api", timestamp = DateTime.UtcNow }));

app.MapControllers();

app.Run();
