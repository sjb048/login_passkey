namespace Passkey.Api.Application.DTOs;

// ── What the BROWSER sends to start registration
public record BeginRegistrationRequest(string Username, string Email);
// ── What the BROWSER sends after the device signs ────────────────────────────
// All byte arrays come as base64url strings from the browser's WebAuthn API
public record CompleteRegistrationRequest(
    Guid ChallengeId,        // links back to the challenge row in DB
    string RawId,            // base64url — the credential ID from the device
    string ClientDataJSON,   // base64url — metadata about the ceremony
    string AttestationObject); // base64url — contains the public key

public record BeginAuthenticationRequest(string? Username == null); // null = discoverable (passkey picks account automatically)

public record CompleteAuthenticationRequest(
    Guid ChallengeId,        // links back to the challenge row in DB
    string RawId,            // base64url — the credential ID from the device
    string ClientDataJSON,   // base64url — metadata about the ceremony
    string AuthenticatorData, // base64url — flags, counter, rpId hash
    string Signature,      // the signature to verify
    string? UserHandle);       // base64url — signed by the device's private key

// ── What the API sends BACK to the browser ───────────────────────────────────
// This object is passed directly to navigator.credentials.create()
public record RegistrationOptionsResult(
    Guid ChallengeId,        // needed to link the response back to the DB challenge
    string Challenge,        // base64url — random nonce for this ceremony
    string RpId,            // e.g. "example.com"
    string RpName,          // e.g. "Example Inc."
    string UserId,          // base64url — random nonce representing the user
    string UserName,        // e.g. "alice"
    string DisplayName, // e.g. "Alice Smith"
    bool RequireResidentKey,
    IReadOnlyList<ExcludeCredentialDto> ExcludeCredentials); // e.g. ["-7"] for ES256;
    public record ExcludeCredentialDto(string Id, string Type = "public-key");

    // This object is passed directly to navigator.credentials.get()
public record AssertionOptionsResult(
    Guid ChallengeId,
    string Challenge,
    string RpId,
    IReadOnlyList<AllowCredentialDto> AllowCredentials,  // empty = discoverable
    string UserVerification = "required");

public record AllowCredentialDto(string Id, string Type = "public-key");


// Returned after successful registration OR login
public record AuthTokenResult(
    string AccessToken,    // short-lived JWT (15 min)
    string RefreshToken,   // long-lived random token (30 days)
    string Username,
    Guid UserId);