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


    private User() { } 
    public static User Create(string username, string email)
    {
        return new User
        {
            Username = username,
            Email = email,
            CreatedAt = DateTime.UtcNow
        };
    }
}
