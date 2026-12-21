using GameShelf.Server.Data;
using GameShelf.Server.Models;
using Microsoft.EntityFrameworkCore;

namespace GameShelf.Server.Repositories;

// Get... returns read-only data, Find... returns a tracked session that can be changed and saved
public interface IGameSessionRepository
{
    Task<List<GameSession>> GetAllAsync(CancellationToken cancellationToken = default);
    Task<GameSession?> GetByIdAsync(int id, CancellationToken cancellationToken = default);
    Task<GameSession?> FindByIdAsync(int id, CancellationToken cancellationToken = default);
    Task<GameSession?> GetWithSignupsAsync(int id, CancellationToken cancellationToken = default);
    Task<GameSession?> FindWithSignupsAsync(int id, CancellationToken cancellationToken = default);
    Task AddAsync(GameSession session, CancellationToken cancellationToken = default);
    Task AddSignupAsync(Signup signup, CancellationToken cancellationToken = default);
    Task RemoveSignupAsync(Signup signup, CancellationToken cancellationToken = default);
    Task SaveChangesAsync(CancellationToken cancellationToken = default);
}

public sealed class GameSessionRepository(GameShelfDbContext db) : IGameSessionRepository
{
    public Task<List<GameSession>> GetAllAsync(CancellationToken cancellationToken = default) =>
        db.GameSessions
            .AsNoTracking()
            .Include(session => session.Host)
            .OrderBy(session => session.StartsAt)
            .ToListAsync(cancellationToken);

    public Task<GameSession?> GetByIdAsync(int id, CancellationToken cancellationToken = default) =>
        db.GameSessions
            .AsNoTracking()
            .Include(session => session.Host)
            .FirstOrDefaultAsync(session => session.Id == id, cancellationToken);

    public Task<GameSession?> FindByIdAsync(int id, CancellationToken cancellationToken = default) =>
        db.GameSessions
            .Include(session => session.Host)
            .FirstOrDefaultAsync(session => session.Id == id, cancellationToken);

    public Task<GameSession?> GetWithSignupsAsync(int id, CancellationToken cancellationToken = default) =>
        SessionsWithSignups()
            .AsNoTracking()
            .FirstOrDefaultAsync(session => session.Id == id, cancellationToken);

    public Task<GameSession?> FindWithSignupsAsync(int id, CancellationToken cancellationToken = default) =>
        SessionsWithSignups()
            .FirstOrDefaultAsync(session => session.Id == id, cancellationToken);

    public async Task AddAsync(GameSession session, CancellationToken cancellationToken = default)
    {
        await db.GameSessions.AddAsync(session, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task AddSignupAsync(Signup signup, CancellationToken cancellationToken = default)
    {
        await db.Signups.AddAsync(signup, cancellationToken);
    }

    public Task RemoveSignupAsync(Signup signup, CancellationToken cancellationToken = default)
    {
        db.Signups.Remove(signup);
        return Task.CompletedTask;
    }

    public Task SaveChangesAsync(CancellationToken cancellationToken = default) =>
        db.SaveChangesAsync(cancellationToken);

    private IQueryable<GameSession> SessionsWithSignups() =>
        db.GameSessions
            .Include(session => session.Host)
            .Include(session => session.Signups)
                .ThenInclude(signup => signup.Member)
            .Include(session => session.Signups)
                .ThenInclude(signup => signup.BroughtGame);
}
