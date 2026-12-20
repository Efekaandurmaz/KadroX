using Microsoft.AspNetCore.Identity;

namespace KadroX.Models;

public class ApplicationUser : IdentityUser
{
    public string? AdSoyad { get; set; }
}
