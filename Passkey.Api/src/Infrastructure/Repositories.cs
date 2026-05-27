using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;
using Passkey.Api.Application.Interfaces;
using Passkey.Api.Domain.Entities;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;

namespace Passkey.Api.Infrastructure;

public sealed class UserRepository(AppDbContext db) : IUserRepository
{// Include Credentials so you can check existing devices during registration
    public Task<User?> FindByIdAsync(Guid id, CancellationToken ct = default)
        => db.Users.Include(u => u.Credentials).FirstOrDefaultAsync(u => u.Id == id, ct);

    public Task<User?> FindByUsernameAsync(string username, CancellationToken ct = default)
        => db.Users.FirstOrDefaultAsync(u => u.Username == username, ct);

    public Task<User?> FindByEmailAsync(string email, CancellationToken ct = default)
        => db.Users.FirstOrDefaultAsync(u => u.Email == email, ct);

    public async Task AddAsync(User user, CancellationToken ct = default)
        => await db.Users.AddAsync(user, ct);

    // All repositories share the same DbContext instance per HTTP request (scoped DI)
    // so SaveChangesAsync on any repo commits ALL pending changes at once
    public Task SaveChangesAsync(CancellationToken ct = default)
        => db.SaveChangesAsync(ct);

}

public sealed class CredentialRepository(AppDbContext db) : ICredentialRepository
{
    public Task<PasskeyCredential?> FindByCredentialIdAsync(byte[] credentialId, CancellationToken ct = default)
        => db.PasskeyCredentials.FirstOrDefaultAsync(c => c.CredentialId == credentialId, ct);

    public async Task<IReadOnlyList<PasskeyCredential>> GetByUserIdAsync(Guid userId, CancellationToken ct = default)
        => await db.PasskeyCredentials.Where(c => c.UserId == userId).ToListAsync(ct);

    public async Task AddAsync(PasskeyCredential credential, CancellationToken ct = default)
        => await db.PasskeyCredentials.AddAsync(credential, ct);

    public Task SaveChangesAsync(CancellationToken ct = default)
        => db.SaveChangesAsync(ct);
}

public sealed class ChallengeRepository(AppDbContext db) : IChallengeRepository
{
    // FindActiveAsync filters out expired and used challenges in the query itself
    public Task<AuthChallenge?> FindActiveAsync(Guid challengeId, CancellationToken ct = default)
        => db.AuthChallenges.FirstOrDefaultAsync(
            c => c.Id == challengeId && !c.Used && c.ExpiresAt > DateTime.UtcNow, ct);

    public async Task AddAsync(AuthChallenge challenge, CancellationToken ct = default)
        => await db.AuthChallenges.AddAsync(challenge, ct);

    public Task SaveChangesAsync(CancellationToken ct = default)
        => db.SaveChangesAsync(ct);
    
    // ExecuteDeleteAsync = single DELETE SQL — no need to load rows into memory first
    public Task PurgeExpiredAsync(CancellationToken ct = default)
        => db.AuthChallenges.Where(c => c.ExpiresAt < DateTime.UtcNow).ExecuteDeleteAsync(ct);

}

// Generates JWTs for the access token and a random string for the refresh token
public sealed class JwtTokenService(IConfiguration cfg) : ITokenService
{
    public string GenerateAccessToken(User user)
    {
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(cfg["Jwt:Secret"]!));
        var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);
        var expiry = int.Parse(cfg["Jwt:AccessTokenExpiryMinutes"] ?? "15");

        var claims = new[]
        {
            new Claim(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
            new Claim(JwtRegisteredClaimNames.UniqueName, user.Username),
            new Claim(JwtRegisteredClaimNames.Email, user.Email),
            new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString())
        };

        var token = new JwtSecurityToken(
            issuer: cfg["Jwt:Issuer"],
            audience: cfg["Jwt:Audience"],
            claims: claims,
            expires: DateTime.UtcNow.AddMinutes(expiry),
            signingCredentials: creds);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    // Refresh token = 64 cryptographically random bytes encoded as Base64
    public string GenerateRefreshToken()
        => Convert.ToBase64String(RandomNumberGenerator.GetBytes(64));
}