namespace GameShelf.Server.Models;

// Every EF Core model has an Id. Member gets its string Id from IdentityUser,
// so the key type is generic; all other models use the int shorthand below.
public interface IEntity<TKey>
{
    TKey Id { get; set; }
}

public interface IEntity : IEntity<int>;
