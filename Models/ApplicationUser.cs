using Microsoft.AspNetCore.Identity;

namespace Rezervacie.Api.Models;

public class ApplicationUser : IdentityUser
{
    public string Name { get; set; } = string.Empty;
}