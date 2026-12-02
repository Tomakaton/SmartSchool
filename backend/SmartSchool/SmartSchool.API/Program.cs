using System.IdentityModel.Tokens.Jwt;
using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Scalar.AspNetCore;
using SmartSchool.API.Authorization;
using SmartSchool.API.Data;
using SmartSchool.API.Models;
using SmartSchool.API.Options;
using SmartSchool.API.Services;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.

builder.Services.AddControllers();
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddOpenApi();

builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseNpgsql(
        builder.Configuration.GetConnectionString("DefaultConnection")
    )
);

var jwtSettings = builder.Configuration
    .GetSection(JwtSettings.SectionName)
    .Get<JwtSettings>()
    ?? throw new InvalidOperationException(
        $"The '{JwtSettings.SectionName}' configuration section is missing.");

// HMAC-SHA256 needs at least 256 bits of key material; fail fast instead of issuing weak tokens.
if (Encoding.UTF8.GetByteCount(jwtSettings.SigningKey) < 32)
{
    throw new InvalidOperationException(
        $"'{JwtSettings.SectionName}:SigningKey' must be at least 32 bytes long.");
}

builder.Services.Configure<JwtSettings>(
    builder.Configuration.GetSection(JwtSettings.SectionName));
builder.Services.Configure<SeedSettings>(
    builder.Configuration.GetSection(SeedSettings.SectionName));

builder.Services.AddMemoryCache();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<IPasswordHasher<User>, PasswordHasher<User>>();
builder.Services.AddScoped<ITokenService, TokenService>();
builder.Services.AddScoped<IVerificationTokenService, VerificationTokenService>();
builder.Services.AddSingleton<IAuthEmailSender, LoggingAuthEmailSender>();
builder.Services.AddScoped<IAuthService, AuthService>();
builder.Services.AddScoped<IUserIdentityService, UserIdentityService>();
builder.Services.AddScoped<IRoleResolutionService, RoleResolutionService>();
builder.Services.AddScoped<IAuthorizationHandler, InstitutionRoleHandler>();
builder.Services.AddScoped<IAuthorizationHandler, PlatformAdminHandler>();
builder.Services.AddScoped<DbSeeder>();

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.MapInboundClaims = false;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = jwtSettings.Issuer,
            ValidateAudience = true,
            ValidAudience = jwtSettings.Audience,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(
                Encoding.UTF8.GetBytes(jwtSettings.SigningKey)),
            ValidateLifetime = true,
            RequireExpirationTime = true,
            RequireSignedTokens = true,
            // Access tokens are short-lived and carry identity + security stamp only (never roles).
            ClockSkew = TimeSpan.FromSeconds(30),
            NameClaimType = JwtRegisteredClaimNames.Sub
        };
        options.Events = new JwtBearerEvents
        {
            OnTokenValidated = JwtSecurityStampValidator.ValidateAsync
        };
    });

builder.Services.AddAuthorizationBuilder()
    .AddPolicy(PolicyNames.PlatformAdmin, policy =>
        policy.AddRequirements(new PlatformAdminRequirement()))
    .AddPolicy(PolicyNames.InstitutionAdmin, policy =>
        policy.AddRequirements(new InstitutionRoleRequirement(RoleNames.InstitutionAdmin)))
    .AddPolicy(PolicyNames.InstitutionManager, policy =>
        policy.AddRequirements(new InstitutionRoleRequirement(
            RoleNames.InstitutionManager,
            RoleNames.InstitutionAdmin)))
    .AddPolicy(PolicyNames.Teacher, policy =>
        policy.AddRequirements(new InstitutionRoleRequirement(RoleNames.Teacher)))
    .AddPolicy(PolicyNames.Student, policy =>
        policy.AddRequirements(new InstitutionRoleRequirement(RoleNames.Student)))
    .AddPolicy(PolicyNames.Parent, policy =>
        policy.AddRequirements(new InstitutionRoleRequirement(RoleNames.Parent)))
    .AddPolicy(PolicyNames.StudentOrParent, policy =>
        policy.AddRequirements(new InstitutionRoleRequirement(
            RoleNames.Student,
            RoleNames.Parent)));

var app = builder.Build();

// `dotnet run -- --seed` seeds roles and the platform admin, then exits without serving requests.
if (args.Contains(DbSeeder.CommandLineFlag))
{
    using var scope = app.Services.CreateScope();
    await scope.ServiceProvider.GetRequiredService<DbSeeder>().SeedAsync();
    return;
}

app.UseExceptionHandler();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference();
}

app.UseHttpsRedirection();

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

app.Run();
