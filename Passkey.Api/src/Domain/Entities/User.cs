namespace Passkey.Api.Domain.Entities;
 
public class User
{
    [Required]
    [MaxLength(100)]
    public string Username { get; private set; } = default!;
    [Required]
    [EmailAddress]
    public string Email { get; private set; } = default!;
    public DateTime CreatedAt { get; private set; } = DateTime.UtcNow;

    // One user can have many passkey devices (phone, laptop, security key)
    public Icollection<PasskeyCredential> Credentials { get; private set; } = new List<PasskeyCredential>();
    private User() { } 
    public static User Create(string username, string email)
    {
        ArgumentException.ThrowIfNullOrEmpty(username, nameof(username));
        ArgumentException.ThrowIfNullOrEmpty(email, nameof(email));
        return new User
        {
            Username = username,
            Email = email,
            CreatedAt = DateTime.UtcNow
        };
    }
}
