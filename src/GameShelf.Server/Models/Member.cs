using Microsoft.AspNetCore.Identity;

namespace GameShelf.Server.Models;

// Een lid is het Identity-account zelf; het bestuur is een gewoon lid met extra rechten
public class Member : IdentityUser, IEntity<string>
{
    // Legacy kolom uit InitialCreate; de Identity-rol AuthRoles.Committee ("Committee") is leidend.
    public bool IsCommittee { get; set; }
}
