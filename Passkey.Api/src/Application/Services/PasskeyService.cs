using Fido2NetLib;
using Fido2NetLib.Objects;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

using Passkey.Api.Application.DTOs;
using Passkey.Api.Application.Interfaces;
using Passkey.Api.Application.Exceptions;
using Passkey.Api.Domain.Entities;

namespace Passkey.Api.Application.Services;
public sealed class PasskeyService : IPasskeyService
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
        
        // prevent duplicate emails
        if (await _users.FindByEmailAsync(req.Email, ct) is not null)
            throw new ConflictException("An account with this email already exists.");


        // A user handle is a stable opaque identifier for the user (NOT the username)
        // It's stored on the device and returned during discoverable-credential assertions
        var userHandle = Guid.NewGuid().ToByteArray();
        var fidoUser = new Fido2User
        {
            Id = userHandle,
            Name = req.Username,
            DisplayName = req.Email  // shown in the device prompt during registration
            
        };

        var existingUser = await _users.FindByEmailAsync(req.Email, ct);

        var excludeCredentials = existingUser is null
            ? Array.Empty<PublicKeyCredentialDescriptor>()
            : (await _credentials.GetByUserIdAsync(existingUser.Id, ct))
                .Select(c => new PublicKeyCredentialDescriptor(c.CredentialId))
                .ToArray();

        // Fido2NetLib v4: RequestNewCredential is synchronous and uses RequestNewCredentialParams
        var options = _fido2.RequestNewCredential(new RequestNewCredentialParams
        {
            User = fidoUser,
            ExcludeCredentials = excludeCredentials,
            AuthenticatorSelection = new AuthenticatorSelection
            {
                ResidentKey = ResidentKeyRequirement.Required,
                UserVerification = UserVerificationRequirement.Required
            },
            AttestationPreference = AttestationConveyancePreference.None
            // "None" = don't verify device model (simpler)
        });

        // Store the FULL serialized options so we can reconstruct them in step 2.
        // Fido2NetLib v4 MakeNewCredentialAsync requires the original CredentialCreateOptions
        // object (not just the challenge bytes) in order to verify rpId, user, pubKeyCredParams, etc.
        var challenge = AuthChallenge.Create(
            options.Challenge, options.ToJson(), ChallengeType.Registration);
        await _challenges.AddAsync(challenge, ct);
        await _challenges.SaveChangesAsync(ct);

        return new RegistrationOptionsResult(
            ChallengeId: challenge.Id,
            Challenge: Base64UrlEncoder.Encode(options.Challenge),
            RpId: _config.ServerDomain,
            RpName: _config.ServerName,
            UserId: Base64UrlEncoder.Encode(userHandle),
            UserName: req.Username,
            DisplayName: req.Email,
            RequireResidentKey: true,
            ExcludeCredentials: excludeCredentials
                .Select(c => new ExcludeCredentialDto(Base64UrlEncoder.Encode(c.Id)))
                .ToList());

    }


    // ── REGISTRATION STEP 2 ───────────────────────────────────────────────────
    // Browser calls this after the device signs. We verify and save the credential.
    public async Task<AuthTokenResult> CompleteRegistrationAsync(
        CompleteRegistrationRequest req, CancellationToken ct )
    {
        // Retrieve and validate the challenge
        var challenge = await _challenges.FindActiveAsync(req.ChallengeId, ct)
            ?? throw new InvalidOperationException("Challenge not found or expired.");

        if (!challenge.IsValid())
            throw new InvalidOperationException("Challenge expired or already used.");

        // Reconstruct the raw attestation response from base64url strings.
        // Note: AuthenticatorAttestationRawResponse.Id is a base64url string;
        //       RawId is the decoded byte[].
        var attestationResponse = new AuthenticatorAttestationRawResponse
        {
            Id = req.RawId,                                        // base64url string
            RawId = Base64UrlEncoder.DecodeBytes(req.RawId),       // decoded bytes
            Type = PublicKeyCredentialType.PublicKey,
            Response = new AuthenticatorAttestationRawResponse.AttestationResponse
            {
                AttestationObject = Base64UrlEncoder.DecodeBytes(req.AttestationObject),
                ClientDataJson = Base64UrlEncoder.DecodeBytes(req.ClientDataJSON)
            }
        };

        // Restore the full CredentialCreateOptions from JSON stored during step 1.
        // Fido2NetLib v4 requires the complete options object (Rp, User, PubKeyCredParams,
        // Challenge, etc.) — constructing a partial object with only Challenge is no longer valid.
        var storedOptions = CredentialCreateOptions.FromJson(challenge.OptionsJson!);

        // Fido2NetLib does the heavy lifting:
        // - verifies the origin matches (prevents phishing)
        // - verifies the rpId hash
        // - verifies the attestation signature
        // - extracts and returns the public key
        var result = await _fido2.MakeNewCredentialAsync(new MakeNewCredentialParams
        {
            AttestationResponse = attestationResponse,
            OriginalOptions = storedOptions,
            IsCredentialIdUniqueToUserCallback = async (args, ct) =>
            {
                // Return false (reject) if the credential ID already exists in the DB
                return await _credentials.FindByCredentialIdAsync(args.CredentialId, ct) == null;
            }
        }, ct);

        challenge.MarkUsed();

        // In v4, MakeNewCredentialAsync returns RegisteredPublicKeyCredential directly.
        // Use result.Id for the credential bytes (not the old result.CredentialId).
        var username = result.User.Name;
        var email    = result.User.DisplayName; 

        // ✅ Safety net in case step 1 check was bypassed
        var existingByEmail = await _users.FindByEmailAsync(email, ct);
        if (existingByEmail is not null)
            throw new ConflictException("An account with this email already exists.");

        var user = await _users.FindByUsernameAsync(username, ct)
                   ?? User.Create(username, result.User.DisplayName);

        await _users.AddAsync(user, ct);
        await _users.SaveChangesAsync(ct);

        // Save the credential (public key + ID) for future logins
        var credential = PasskeyCredential.Create(
            userId: user.Id,
            credentialId: result.Id,
            publicKey: result.PublicKey,
            // signCount: storedCred.RecordSuccessfulAssertion(result.Counter);
            signCount: result.SignCount,
            aaGuid: result.AaGuid.ToString());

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

        // Fido2NetLib v4: GetAssertionOptions is synchronous and uses GetAssertionOptionsParams.
        // Note the property is AllowedCredentials (not AllowCredentials).
        var options = _fido2.GetAssertionOptions(new GetAssertionOptionsParams
        {
            AllowedCredentials = allowCredentials,
            UserVerification = UserVerificationRequirement.Required
        });

        // Store full options JSON so we can verify the signature in step 2
        var challenge = AuthChallenge.Create(
            options.Challenge, options.ToJson(), ChallengeType.Authentication, userId);
        await _challenges.AddAsync(challenge, ct);
        await _challenges.SaveChangesAsync(ct);

        return new AssertionOptionsResult(
            ChallengeId: challenge.Id,
            Challenge: Base64UrlEncoder.Encode(options.Challenge),
            RpId: _config.ServerDomain,
            AllowCredentials: allowCredentials
                .Select(c => new AllowCredentialDto(Base64UrlEncoder.Encode(c.Id)))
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

        // Use DecodeBytes (not Decode) to get the byte[] credential ID needed for DB lookup
        var credentialId = Base64UrlEncoder.DecodeBytes(req.RawId);
        var storedCred = await _credentials.FindByCredentialIdAsync(credentialId, ct)
            ?? throw new InvalidOperationException("Credential not registered.");

        var assertionResponse = new AuthenticatorAssertionRawResponse
        {
            Id = req.RawId,       // base64url string (same as attestation response)
            RawId = credentialId, // decoded byte[]
            Response = new AuthenticatorAssertionRawResponse.AssertionResponse
            {
                AuthenticatorData = Base64UrlEncoder.DecodeBytes(req.AuthenticatorData),
                ClientDataJson = Base64UrlEncoder.DecodeBytes(req.ClientDataJSON),
                Signature = Base64UrlEncoder.DecodeBytes(req.Signature),
                UserHandle = req.UserHandle is not null ? Base64UrlEncoder.DecodeBytes(req.UserHandle) : null
            },
            Type = PublicKeyCredentialType.PublicKey
        };

        // Restore the full AssertionOptions from stored JSON
        var assertionOptions = AssertionOptions.FromJson(challenge.OptionsJson!);

        // Fido2NetLib verifies:
        // - the signature against the stored public key
        // - origin and rpId match
        // - user verification flag is set (biometric/PIN was used)
        // - sign count is greater than stored (replay protection — built into the library)
        var result = await _fido2.MakeAssertionAsync(new MakeAssertionParams
        {
            AssertionResponse = assertionResponse,
            OriginalOptions = assertionOptions,
            StoredPublicKey = storedCred.PublicKey,
            StoredSignatureCounter = storedCred.SignCount,
            IsUserHandleOwnerOfCredentialIdCallback = async (args, ct) =>
            {
                // Verify the user handle in the response actually owns this credential
                var cred = await _credentials.FindByCredentialIdAsync(args.CredentialId, ct);
                if (cred == null) return false;
                return args.UserHandle == null
                    || cred.UserId.ToByteArray().SequenceEqual(args.UserHandle);
            }
        }, ct);

        storedCred.RecordSuccessfulAssertion(result.SignCount);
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