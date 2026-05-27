using System.ComponentModel.DataAnnotations;
namespace Passkey.Api.Domain.Entities;

public class PasskeyCredential
{
    public Guid Id { get; private set; } = Guid.NewGuid();
    public Guid UserId { get; private set; }
    // [Required]
    public byte[] CredentialId { get; private set; } = default!;
    public byte[] PublicKey { get; private set; } = default!;
    public uint SignCount { get; private set; }                   // anti-replay counter
    public string AaGuid { get; private set; } = string.Empty;    // authenticator model GUID
    
    public string? DeviceLabel { get; private set; }              // e.g. "iPhone 15"
    public DateTime CreatedAt { get; private set; } = DateTime.UtcNow;
    public DateTime? LastUsedAt { get; private set; }

    // Foreign key to User
    public User User { get; private set; } = default!;

    private PasskeyCredential() { }
    public static PasskeyCredential Create(
        Guid userId,
        byte[] credentialId, byte[] publicKey,
        uint signCount, string aaGuid, string? deviceLabel = null)=>
        new()
        {
            UserId = userId, 
            CredentialId = credentialId, 
            PublicKey = publicKey, 
            SignCount = signCount, 
            AaGuid = aaGuid, DeviceLabel = deviceLabel
        };
        
    // Called after every successful login to update the counter and timestamp
    public void RecordSuccessfulAssertion(uint newSignCount)
    {
        SignCount = newSignCount;
        LastUsedAt = DateTime.UtcNow;
    }
    
}

public class AuthChallenge
{
    public Guid Id { get; private set; } = Guid.NewGuid();
    public Guid? UserId { get; private set; }          // null during discoverable-credential flow
    public byte[] Challenge { get; private set; } = default!;
    // ✅ Stores full Fido2 options JSON — required by v4 MakeNewCredentialAsync / MakeAssertionAsync
    // v4 needs the complete options object (rpId, user, pubKeyCredParams etc.) not just challenge bytes
    public string? OptionsJson { get; private set; }
 
    public ChallengeType Type { get; private set; }
    public DateTime ExpiresAt { get; private set; }
    public bool Used { get; private set; }
    
    private AuthChallenge() { }

    public static AuthChallenge Create(
        byte[] challenge, 
        string optionsJson, 
        ChallengeType type,
        Guid? userId = null, 
        int ttlSeconds = 300) =>  // 300s = 5 minutes
        new()
        {
            Challenge = challenge,
            OptionsJson = optionsJson,
            Type = type,
            UserId = userId,
            ExpiresAt = DateTime.UtcNow.AddSeconds(ttlSeconds)
        };

    // Returns false if expired OR already used — double protection
    public bool IsValid() => !Used && ExpiresAt > DateTime.UtcNow;

    public void MarkUsed() => Used = true;
}

public enum ChallengeType { Registration, Authentication }