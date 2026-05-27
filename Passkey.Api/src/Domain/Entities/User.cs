using System.ComponentModel.DataAnnotations;
namespace Passkey.Api.Domain.Entities;
 
public class User
{
    public Guid Id { get; private set; } = Guid.NewGuid();
    [Required]
    [MaxLength(100)]
    public string Username { get; private set; } = default!;
    [Required]
    [EmailAddress]
    public string Email { get; private set; } = default!;
    public DateTime CreatedAt { get; private set; } = DateTime.UtcNow;

    // One user can have many passkey devices (phone, laptop, security key)
    public ICollection<PasskeyCredential> Credentials { get; private set; } = new List<PasskeyCredential>();
    private User() { } 
    public static User Create(string username, string email)
    {
        ArgumentException.ThrowIfNullOrEmpty(username, nameof(username));
        ArgumentException.ThrowIfNullOrEmpty(email, nameof(email));
        return new User
        {
            Username = username,
            Email = email
        };
    }
}
