using GameShelf.Server.Data;
using GameShelf.Server.Models;
using Microsoft.EntityFrameworkCore;

namespace GameShelf.Server.Repositories;

public interface IGameSessionRepository
{
    Task<List<GameSession>> GetAllAsync(
        CancellationToken cancellationToken = default);

    Task<GameSession?> GetByIdAsync(
        int id,
        CancellationToken cancellationToken = default);

    Task<GameSession?> FindByIdAsync(
        int id,
        CancellationToken cancellationToken = default);

    Task<GameSession?> GetWithSignupsAsync(
        int id,
        CancellationToken cancellationToken = default);

    Task<Signup?> GetSignupAsync(
        int sessionId,
        string memberId,
        CancellationToken cancellationToken = default);

    Task<Game?> GetGameAsync(
        int gameId,
        CancellationToken cancellationToken = default);
    Task AddAsync(
        GameSession session,
        CancellationToken cancellationToken = default);
    Task AddSignupAsync(
        Signup signup,
        CancellationToken cancellationToken = default);

    Task RemoveSignupAsync(
        Signup signup,
        CancellationToken cancellationToken = default);

    Task SaveChangesAsync(
        CancellationToken cancellationToken = default);
}

public sealed class GameSessionRepository(GameShelfDbContext db)
    : IGameSessionRepository
{
    public async Task<List<GameSession>> GetAllAsync(
        CancellationToken cancellationToken = default)
    {
        return await db.GameSessions
            .AsNoTracking()
            .Include(s => s.Host)
            .OrderBy(s => s.StartsAt)
            .ToListAsync(cancellationToken);
    }

    public async Task<GameSession?> GetByIdAsync(
        int id,
        CancellationToken cancellationToken = default)
    {
        return await db.GameSessions
            .AsNoTracking()
            .Include(s => s.Host)
            .FirstOrDefaultAsync(
                s => s.Id == id,
                cancellationToken);
    }

    public async Task<GameSession?> FindByIdAsync(
        int id,
        CancellationToken cancellationToken = default)
    {
        return await db.GameSessions
            .Include(s => s.Host)
            .FirstOrDefaultAsync(
                s => s.Id == id,
                cancellationToken);
    }

    public async Task<GameSession?> GetWithSignupsAsync(
        int id,
        CancellationToken cancellationToken = default)
    {
        return await db.GameSessions
            .Include(s => s.Host)
            .Include(s => s.Signups)
                .ThenInclude(s => s.Member)
            .Include(s => s.Signups)
                .ThenInclude(s => s.BroughtGame)
            .FirstOrDefaultAsync(
                s => s.Id == id,
                cancellationToken);
    }

    public async Task<Signup?> GetSignupAsync(
        int sessionId,
        string memberId,
        CancellationToken cancellationToken = default)
    {
        return await db.Signups
            .Include(s => s.Member)
            .Include(s => s.BroughtGame)
            .FirstOrDefaultAsync(
                s => s.SessionId == sessionId &&
                     s.MemberId == memberId,
                cancellationToken);
    }

    public async Task<Game?> GetGameAsync(
        int gameId,
        CancellationToken cancellationToken = default)
    {
        return await db.Games
            .FirstOrDefaultAsync(
                g => g.Id == gameId,
                cancellationToken);
    }

    public async Task AddAsync(
        GameSession session,
        CancellationToken cancellationToken = default)
    {
        await db.GameSessions.AddAsync(session, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task AddSignupAsync(
        Signup signup,
        CancellationToken cancellationToken = default)
    {
        await db.Signups.AddAsync(signup, cancellationToken);
    }

    public Task RemoveSignupAsync(
        Signup signup,
        CancellationToken cancellationToken = default)
    {
        db.Signups.Remove(signup);
        return Task.CompletedTask;
    }

    public async Task SaveChangesAsync(
        CancellationToken cancellationToken = default)
    {
        await db.SaveChangesAsync(cancellationToken);
    }
}