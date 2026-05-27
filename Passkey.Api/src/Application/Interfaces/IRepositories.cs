using Passkey.Api.Application.Interfaces;
using Passkey.Api.Domain.Entities;

namespace Passkey.Api.Application.Interfaces;

public interface IUserRepository
{Task<User?> FindByIdAsync(Guid id, CancellationToken ct = default);
    Task<User?> FindByUsernameAsync(string username, CancellationToken ct = default);
    Task<User?> FindByEmailAsync(string email, CancellationToken ct = default);
    Task AddAsync(User user, CancellationToken ct = default);
    Task SaveChangesAsync(CancellationToken ct = default);
}

public interface ICredentialRepository
{
    Task<PasskeyCredential?> FindByCredentialIdAsync(byte[] credentialId, CancellationToken ct = default);
    Task<IReadOnlyList<PasskeyCredential>> GetByUserIdAsync(Guid userId, CancellationToken ct = default);
    Task AddAsync(PasskeyCredential credential, CancellationToken ct = default);
    Task SaveChangesAsync(CancellationToken ct = default);
}

public interface IChallengeRepository
{
    Task<AuthChallenge?> FindActiveAsync(Guid challengeId, CancellationToken ct = default);
    Task AddAsync(AuthChallenge challenge, CancellationToken ct = default);
    Task SaveChangesAsync(CancellationToken ct = default);
    Task PurgeExpiredAsync(CancellationToken ct = default);  // called every 10min by background job
}

// Business logic contracts
public interface IPasskeyService
{
    Task<RegistrationOptionsResult> BeginRegistrationAsync(BeginRegistrationRequest req, CancellationToken ct = default);
    Task<AuthTokenResult> CompleteRegistrationAsync(CompleteRegistrationRequest req, CancellationToken ct = default);
    Task<AssertionOptionsResult> BeginAuthenticationAsync(BeginAuthenticationRequest req, CancellationToken ct = default);
    Task<AuthTokenResult> CompleteAuthenticationAsync(CompleteAuthenticationRequest req, CancellationToken ct = default);
}

public interface ITokenService
{
    string GenerateAccessToken(User user);
    string GenerateRefreshToken();
}