using System.ComponentModel.DataAnnotations;

namespace LIFT.Models;

public sealed class GoogleLogin
{
    public string Subject { get; set; } = "";
    public Guid UserId { get; set; }
}

public sealed class GoogleRegistrationForm
{
    [Required, StringLength(120, MinimumLength = 2)]
    public string FullName { get; set; } = "";
    public bool Terms { get; set; }
    public string? Password { get; set; }
    // Display values are always reloaded from the protected external ticket and database.
    public string Email { get; set; } = "";
    public bool ExistingAccount { get; set; }
}
