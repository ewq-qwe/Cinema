using Microsoft.AspNetCore.Identity;

namespace Platform.IdentityServer.Models;

/// <summary>Користувач IdentityServer (ASP.NET Identity). Окрема база від Auth Service — ізоляція безпеки.</summary>
public class ApplicationUser : IdentityUser
{
    public string? FullName { get; set; }
}
