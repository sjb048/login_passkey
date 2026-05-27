using Fido2NetLib;
using Fido2NetLib.Objects;
using Microsoft.Extensions.Options;

using Passkey.Api.Application.DTOs;
using Passkey.Api.Application.Interfaces;
using Passkey.Api.Domain.Entities; 

namespace Passkey.Api.Application.Services;
public class PasskeyService : IPasskeyService
{
    private readonly IFido2 _fido2;
    private readonly IUserRepository _users;
    private readonly ICredentialRepository _credentials;
    private readonly IChallengeRepository _challenges;
    private readonly ITokenService _tokens;
    private readonly Fido2Configuration _config;


    public PasskeyService(
        IFido2 fido2,
        IUserRepository users,
        ICredentialRepository credentials,
        IChallengeRepository challenges,
        ITokenService tokens,
        IOptions<Fido2Configuration> config)
    {
        _fido2 = fido2;
        _users = users;
        _credentials = credentials;
        _challenges = challenges;
        _tokens = tokens;
        _config = config.Value;
    }

    // ── REGISTRATION STEP 1 ───────────────────────────────────────────────────
    // Browser calls this first. We generate options and store the challenge.
    public async Task<RegistrationOptionsResult> BeginRegistrationAsync(
        BeginRegistrationRequest req, CancellationToken ct = default)
    {
        // Prevent duplicate usernames
        if (await _users.FindByUsernameAsync(req.Username, ct) is not null)
            throw new InvalidOperationException("Username already taken.");

        // A user handle is a stable opaque identifier for the user (NOT the username)
        // It's stored on the device and returned during discoverable-credential assertions
        var userHandle = Guid.NewGuid().ToByteArray();
        var fidoUser = new Fido2User
        {
            DisplayName = req.Email,  // shown in the device prompt during registration
            Name = req.Username,
            Id = userHandle
        };

        var existingUser = await _users.FindbyEmailAsync(req.Email, ct);
        var excludeCredentials = existingUser is null
            ? Array.Empty<PublicKeyCredentialDescriptor>()
            : (await _credentials.GetByUserIdAsync(existingUser.Id, ct))
                .Select(c => new PublicKeyCredentialDescriptor(c.CredentialId))
                .ToArray();

        // Fido2NetLib generates the challenge bytes and options structure
        var options = _fido2.RequestNewCredential(
            fidoUser,
            excludeCredentials,
            new AuthenticatorSelection
            {
                ResidentKey = ResidentKeyRequirement.Required,     // required for passkeys (discoverable)
                UserVerification = UserVerificationRequirement.Required  // require PIN/biometric
            },
            AttestationConveyancePreference.None);  // "None" = don't verify device model (simpler)

    // Save challenge to DB so we can verify it in step 2
        var challenge = AuthChallenge.Create(options.Challenge, ChallengeType.Registration);
        await _challenges.AddAsync(challenge, ct);
        await _challenges.SaveChangesAsync(ct);

        return new RegistrationOptionsResult(
            ChallengeId: challenge.Id,
            Challenge: Base64Url.Encode(options.Challenge),
            RpId: _config.ServerDomain,
            RpName: _config.ServerName,
            UserId: Base64Url.Encode(userHandle),
            UserName: req.Username,
            DisplayName: req.Email,
            ExcludeCredentials: excludeCredentials
                .Select(c => new ExcludeCredentialDto(Base64Url.Encode(c.Id)))
                .ToList());
    
    }


    // ── REGISTRATION STEP 2 ───────────────────────────────────────────────────
    // Browser calls this after the device signs. We verify and save the credential.
    public async Task<AuthTokenResult> CompleteRegistrationAsync(
        CompleteRegistrationRequest req, CancellationToken ct = default)
    {
        // Retrieve and validate the challenge
        var challenge = await _challenges.FindActiveAsync(req.ChallengeId, ct)
            ?? throw new InvalidOperationException("Challenge not found or expired.");

        if (!challenge.IsValid())
            throw new InvalidOperationException("Challenge expired or already used.");

        // Reconstruct the raw attestation response from base64url strings
        var attestationResponse = new AuthenticatorAttestationRawResponse
        {
            Id = Base64Url.Decode(req.RawId),
            RawId = Base64Url.Decode(req.RawId),
            Response = new AuthenticatorAttestationRawResponse.ResponseData
            {
                AttestationObject = Base64Url.Decode(req.AttestationObject),
                ClientDataJson = Base64Url.Decode(req.ClientDataJSON)
            },
            Type = PublicKeyCredentialType.PublicKey
        };

        var storedOptions = new CredentialCreateOptions { Challenge = challenge.Challenge };

        // Fido2NetLib does the heavy lifting:
        // - verifies the origin matches (prevents phishing)
        // - verifies the rpId hash
        // - verifies the attestation signature
        // - extracts and returns the public key
        var result = await _fido2.MakeNewCredentialAsync(
            attestationResponse,
            storedOptions,
            async (credentialIdList, _) =>
            {
                // Callback: return false if any credentialId already exists
                foreach (var id in credentialIdList)
                    if (await _credentials.FindByCredentialIdAsync(id, ct) is not null)
                        return false;
                return true;
            });

        challenge.MarkUsed();

        // Create user (or find existing one if email was used before)
        var username = result.Result!.User.Name;
        var user = await _users.FindByUsernameAsync(username, ct)
                   ?? User.Create(username, result.Result.User.DisplayName);

        await _users.AddAsync(user, ct);
        await _users.SaveChangesAsync(ct);

        // Save the credential (public key + ID) for future logins
        var credential = PasskeyCredential.Create(
            userId: user.Id,
            credentialId: result.Result.CredentialId,
            publicKey: result.Result.PublicKey,
            signCount: result.Result.Counter,
            aaGuid: result.Result.AaGuid.ToString());

        await _credentials.AddAsync(credential, ct);
        await _challenges.SaveChangesAsync(ct);

        // Issue JWT — user is now logged in
        return new AuthTokenResult(
            AccessToken: _tokens.GenerateAccessToken(user),
            RefreshToken: _tokens.GenerateRefreshToken(),
            Username: user.Username,
            UserId: user.Id);
    }

    // ── AUTHENTICATION STEP 1 ─────────────────────────────────────────────────
    public async Task<AssertionOptionsResult> BeginAuthenticationAsync(
        BeginAuthenticationRequest req, CancellationToken ct = default)
    {
        var allowCredentials = new List<PublicKeyCredentialDescriptor>();
        Guid? userId = null;

        if (req.Username is not null)
        {
            // Username-first flow: look up the user's registered devices
            var user = await _users.FindByUsernameAsync(req.Username, ct)
                       ?? throw new InvalidOperationException("User not found.");
            userId = user.Id;
            allowCredentials = (await _credentials.GetByUserIdAsync(user.Id, ct))
                .Select(c => new PublicKeyCredentialDescriptor(c.CredentialId))
                .ToList();
        }
        // If username is null: discoverable flow — browser shows a picker of all registered passkeys

        var options = _fido2.GetAssertionOptions(allowCredentials, UserVerificationRequirement.Required);

        var challenge = AuthChallenge.Create(options.Challenge, ChallengeType.Authentication, userId);
        await _challenges.AddAsync(challenge, ct);
        await _challenges.SaveChangesAsync(ct);

        return new AssertionOptionsResult(
            ChallengeId: challenge.Id,
            Challenge: Base64Url.Encode(options.Challenge),
            RpId: _config.ServerDomain,
            AllowCredentials: allowCredentials
                .Select(c => new AllowCredentialDto(Base64Url.Encode(c.Id)))
                .ToList());
    }

    // ── AUTHENTICATION STEP 2 ─────────────────────────────────────────────────
    public async Task<AuthTokenResult> CompleteAuthenticationAsync(
        CompleteAuthenticationRequest req, CancellationToken ct = default)
    {
        var challenge = await _challenges.FindActiveAsync(req.ChallengeId, ct)
            ?? throw new InvalidOperationException("Challenge not found or expired.");

        if (!challenge.IsValid())
            throw new InvalidOperationException("Challenge expired or already used.");

        var credentialId = Base64Url.Decode(req.RawId);
        var storedCred = await _credentials.FindByCredentialIdAsync(credentialId, ct)
            ?? throw new InvalidOperationException("Credential not registered.");

        var assertionResponse = new AuthenticatorAssertionRawResponse
        {
            Id = credentialId,
            RawId = credentialId,
            Response = new AuthenticatorAssertionRawResponse.AssertionResponse
            {
                AuthenticatorData = Base64Url.Decode(req.AuthenticatorData),
                ClientDataJson = Base64Url.Decode(req.ClientDataJSON),
                Signature = Base64Url.Decode(req.Signature),
                UserHandle = req.UserHandle is not null ? Base64Url.Decode(req.UserHandle) : null
            },
            Type = PublicKeyCredentialType.PublicKey
        };

        // Fido2NetLib verifies:
        // - the signature against the stored public key
        // - origin and rpId match
        // - user verification flag is set (biometric/PIN was used)
        var result = await _fido2.MakeAssertionAsync(
            assertionResponse,
            new AssertionOptions { Challenge = challenge.Challenge },
            storedCred.PublicKey,
            storedCred.SignCount,
            (args, _) =>
            {
                // Counter must increase — if it doesn't, this assertion was replayed
                if (args.StoredCounter > 0 && args.RequestCounter <= args.StoredCounter)
                    throw new Fido2VerificationException("Replayed assertion detected.");
                return Task.FromResult(true);
            });

        storedCred.RecordSuccessfulAssertion(result.Counter);
        challenge.MarkUsed();
        await _challenges.SaveChangesAsync(ct);

        var user = await _users.FindByIdAsync(storedCred.UserId, ct)
            ?? throw new InvalidOperationException("User not found.");

        return new AuthTokenResult(
            AccessToken: _tokens.GenerateAccessToken(user),
            RefreshToken: _tokens.GenerateRefreshToken(),
            Username: user.Username,
            UserId: user.Id);
    }

}
