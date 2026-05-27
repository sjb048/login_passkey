using Fido2NetLib;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Passkey.Api.Application.Interfaces;
using Passkey.Api.Application.Services;
using Passkey.Api.Infrastructure;
using System.Text;


var builder = WebApplication.CreateBuilder(args);
var cfg = builder.Configuration;


// ── 1. Database ───────────────────────────────────────────────────────────────
// Registers AppDbContext as a SCOPED service (one instance per HTTP request)
builder.Services.AddDbContext<AppDbContext>(opt =>
    opt.UseNpgsql(cfg.GetConnectionString("Default")));

// ── 2. Repositories ───────────────────────────────────────────────────────────
// "When someone asks for IUserRepository, give them a UserRepository"
// Scoped = same instance for the entire request (shares the DbContext)
builder.Services.AddScoped<IUserRepository, UserRepository>();
builder.Services.AddScoped<ICredentialRepository, CredentialRepository>();
builder.Services.AddScoped<IChallengeRepository, ChallengeRepository>();

// ── 3. Services ───────────────────────────────────────────────────────────────
builder.Services.AddScoped<IPasskeyService, PasskeyService>();
builder.Services.AddScoped<ITokenService, JwtTokenService>();

// ── 4. Fido2NetLib ────────────────────────────────────────────────────────────
// ServerDomain MUST match the domain your frontend runs on (e.g. "localhost")
// Origins MUST include the full origin of your frontend (scheme + domain + port)
// builder.Services.AddFido2(opt =>
// {
//     opt.ServerDomain = cfg["Fido2:ServerDomain"]!;
//     opt.ServerName   = cfg["Fido2:ServerName"]!;
//     opt.Origins      = cfg.GetSection("Fido2:Origins").Get<HashSet<string>>()!;
//     opt.TimestampDriftTolerance = 300_000; // allow 5 min clock drift between client and server
// });

builder.Services.AddFido2(options =>
{
    options.ServerDomain = cfg["Fido2:ServerDomain"]!;
    options.ServerName = cfg["Fido2:ServerName"]!;
    options.Origins = cfg.GetSection("Fido2:Origins").Get<HashSet<string>>()!;
    options.TimestampDriftTolerance = 300_000;
});
// ── 5. JWT ─── 
builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(opt =>
    {
        opt.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer           = true,
            ValidateAudience         = true,
            ValidateLifetime         = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer              = cfg["Jwt:Issuer"],
            ValidAudience            = cfg["Jwt:Audience"],
            IssuerSigningKey         = new SymmetricSecurityKey(
                                           Encoding.UTF8.GetBytes(cfg["Jwt:Secret"]!))
        };
    });
builder.Services.AddAuthorization();

// ── 6. CORS ───────────────────────────────────────────────────────────────────
// Allow requests from the React dev server
builder.Services.AddCors(opt => opt.AddDefaultPolicy(p =>
    p.WithOrigins(cfg.GetSection("Cors:Origins").Get<string[]>()!)
     .AllowAnyHeader()
     .AllowAnyMethod()));

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();
// ── 7. Background job: purge expired challenges ────────────────────────────────
builder.Services.AddHostedService<ChallengePurgeService>();

builder.Services.AddHealthChecks(); 
var app = builder.Build();


// ── 8. Middleware pipeline (ORDER MATTERS) ──────
{
    app.UseSwagger();
    app.UseSwaggerUI();
   
    // Auto-apply migrations on startup in development only
    // using var scope = app.Services.CreateScope();
    // await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.MigrateAsync();
}

// app.UseHttpsRedirection();
app.UseCors();               // must be before UseAuthentication
app.UseAuthentication();     // reads JWT from Authorization header
app.UseAuthorization();      // checks [Authorize] attributes
app.MapHealthChecks("/health");       // add this

app.MapControllers();
app.Run();


// ── Inline background service ─────────────────────────────────────────────────
// Runs in the background and purges stale challenge rows every 10 minutes
public class ChallengePurgeService(IServiceScopeFactory factory) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            await Task.Delay(TimeSpan.FromMinutes(10), ct);
            using var scope = factory.CreateScope();
            var repo = scope.ServiceProvider.GetRequiredService<IChallengeRepository>();
            await repo.PurgeExpiredAsync(ct);
        }
    }
}