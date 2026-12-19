using Microsoft.AspNetCore.Identity;

namespace GameShelf.Server.Models;

// A member is the Identity account itself; the committee is a regular member with extra rights
public class Member : IdentityUser, IEntity<string>
{
    // Legacy column from InitialCreate; the Identity role AuthRoles.Committee ("Committee") is leading.
    public bool IsCommittee { get; set; }
}
