using GameShelf.Server.Models;
using GameShelf.Server.Repositories;
using GameShelf.Server.Shared;

namespace GameShelf.Server.Features.Sessions;

public interface ISessionsService
{
    Task<ServiceResult<List<SessionDto>>> GetAllAsync(
        CancellationToken cancellationToken = default);

    Task<ServiceResult<SessionDto>> GetByIdAsync(
        int id,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<SessionDto>> CreateAsync(
        string hostId,
        CreateSessionDto dto,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<SessionDto>> UpdateAsync(
        int id,
        string userId,
        UpdateSessionDto dto,
        CancellationToken cancellationToken = default);

    Task<ServiceResult> CancelAsync(
        int id,
        string userId,
        bool isCommittee,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<SessionSignupsDto>> GetSignupsAsync(
        int id,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<SignupDto>> SignupAsync(
        int id,
        string memberId,
        CancellationToken cancellationToken = default);

    Task<ServiceResult> UnsignupAsync(
        int id,
        string memberId,
        CancellationToken cancellationToken = default);

    Task<ServiceResult> TransferHostAsync(
        int id,
        string currentHostId,
        string newHostId,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<SignupDto>> SetBroughtGameAsync(
        int id,
        string memberId,
        int? gameId,
        CancellationToken cancellationToken = default);
}

public sealed class SessionsService(
    IGameSessionRepository sessionRepository,
    TimeProvider timeProvider) : ISessionsService
{
    public async Task<ServiceResult<List<SessionDto>>> GetAllAsync(
        CancellationToken cancellationToken = default)
    {
        var sessions = await sessionRepository.GetAllAsync(cancellationToken);

        return ServiceResult<List<SessionDto>>.Ok(
            sessions.Select(MapToDto).ToList());
    }

    public async Task<ServiceResult<SessionDto>> GetByIdAsync(
        int id,
        CancellationToken cancellationToken = default)
    {
        var session = await sessionRepository.GetByIdAsync(
            id, cancellationToken);

        if (session is null)
            return ServiceResult<SessionDto>.NotFound(
                "Spelavond niet gevonden.");

        return ServiceResult<SessionDto>.Ok(MapToDto(session));
    }

    public async Task<ServiceResult<SessionDto>> CreateAsync(
        string hostId,
        CreateSessionDto dto,
        CancellationToken cancellationToken = default)
    {
        var validationError = ValidateSession(
            dto.Title, dto.StartsAt, dto.Place, dto.Capacity);

        if (validationError is not null)
            return ServiceResult<SessionDto>.BadRequest(validationError);

        var session = new GameSession
        {
            HostId = hostId,
            Title = dto.Title.Trim(),
            StartsAt = dto.StartsAt,
            Place = dto.Place.Trim(),
            Capacity = dto.Capacity,
            IsCancelled = false
        };

        await sessionRepository.AddAsync(session, cancellationToken);

        var created = await sessionRepository.GetByIdAsync(
            session.Id, cancellationToken);

        return ServiceResult<SessionDto>.Created(
            MapToDto(created!),
            $"/api/sessions/{created!.Id}");
    }

    public async Task<ServiceResult<SessionDto>> UpdateAsync(
        int id,
        string userId,
        UpdateSessionDto dto,
        CancellationToken cancellationToken = default)
    {
        var session = await sessionRepository.GetWithSignupsAsync(
            id, cancellationToken);

        if (session is null)
            return ServiceResult<SessionDto>.NotFound(
                "Spelavond niet gevonden.");

        if (session.HostId != userId)
            return ServiceResult<SessionDto>.Forbidden(
                "Je mag alleen je eigen spelavond bewerken.");

        if (session.IsCancelled)
            return ServiceResult<SessionDto>.Conflict(
                "Een geannuleerde spelavond kan niet worden bewerkt.");

        var validationError = ValidateSession(
            dto.Title, dto.StartsAt, dto.Place, dto.Capacity);

        if (validationError is not null)
            return ServiceResult<SessionDto>.BadRequest(validationError);

        session.Title = dto.Title.Trim();
        session.StartsAt = dto.StartsAt;
        session.Place = dto.Place.Trim();
        session.Capacity = dto.Capacity;

        RebalanceSignups(session);

        await sessionRepository.SaveChangesAsync(cancellationToken);

        return ServiceResult<SessionDto>.Ok(MapToDto(session));
    }

    public async Task<ServiceResult> CancelAsync(
        int id,
        string userId,
        bool isCommittee,
        CancellationToken cancellationToken = default)
    {
        var session = await sessionRepository.FindByIdAsync(
            id, cancellationToken);

        if (session is null)
            return ServiceResult.NotFound("Spelavond niet gevonden.");

        if (session.HostId != userId && !isCommittee)
            return ServiceResult.Forbidden(
                "Je mag deze spelavond niet annuleren.");

        if (session.IsCancelled)
            return ServiceResult.Conflict(
                "Deze spelavond is al geannuleerd.");

        session.IsCancelled = true;

        await sessionRepository.SaveChangesAsync(cancellationToken);

        return ServiceResult.NoContent();
    }

    public async Task<ServiceResult<SessionSignupsDto>> GetSignupsAsync(
        int id,
        CancellationToken cancellationToken = default)
    {
        var session = await sessionRepository.GetWithSignupsAsync(
            id, cancellationToken);

        if (session is null)
            return ServiceResult<SessionSignupsDto>.NotFound(
                "Spelavond niet gevonden.");

        var confirmedCount = session.Signups.Count(s => s.IsConfirmed);

        var signups = session.Signups
            .OrderByDescending(s => s.IsConfirmed)
            .ThenBy(s => s.CreatedAt)
            .ThenBy(s => s.Id)
            .Select(s => MapSignupToDto(s, confirmedCount))
            .ToList();

        return ServiceResult<SessionSignupsDto>.Ok(
            new SessionSignupsDto
            {
                SessionId = session.Id,
                Capacity = session.Capacity,
                ConfirmedCount = confirmedCount,
                WaitingCount = signups.Count(s => !s.IsConfirmed),
                Signups = signups
            });
    }

    public async Task<ServiceResult<SignupDto>> SignupAsync(
        int id,
        string memberId,
        CancellationToken cancellationToken = default)
    {
        var session = await sessionRepository.GetWithSignupsAsync(
            id, cancellationToken);

        if (session is null)
            return ServiceResult<SignupDto>.NotFound(
                "Spelavond niet gevonden.");

        if (session.IsCancelled)
            return ServiceResult<SignupDto>.Conflict(
                "Deze spelavond is geannuleerd.");

        if (session.Signups.Any(s => s.MemberId == memberId))
            return ServiceResult<SignupDto>.Conflict(
                "Je bent al aangemeld voor deze spelavond.");

        var confirmedCount = session.Signups.Count(s => s.IsConfirmed);

        var signup = new Signup
        {
            SessionId = id,
            MemberId = memberId,
            CreatedAt = timeProvider.GetUtcNow().UtcDateTime,
            IsConfirmed = confirmedCount < session.Capacity
        };

        await sessionRepository.AddSignupAsync(signup, cancellationToken);
        await sessionRepository.SaveChangesAsync(cancellationToken);

        return ServiceResult<SignupDto>.Created(
            new SignupDto
            {
                Id = signup.Id,
                MemberId = signup.MemberId,
                IsConfirmed = signup.IsConfirmed,
                CreatedAt = signup.CreatedAt
            },
            $"/api/sessions/{id}/signups");
    }

    public async Task<ServiceResult> UnsignupAsync(
        int id,
        string memberId,
        CancellationToken cancellationToken = default)
    {
        var session = await sessionRepository.GetWithSignupsAsync(
            id, cancellationToken);

        if (session is null)
            return ServiceResult.NotFound("Spelavond niet gevonden.");

        var signup = session.Signups.FirstOrDefault(
            s => s.MemberId == memberId);

        if (signup is null)
            return ServiceResult.NotFound(
                "Je bent niet aangemeld voor deze spelavond.");

        var wasConfirmed = signup.IsConfirmed;

        session.Signups.Remove(signup);

        await sessionRepository.RemoveSignupAsync(
            signup, cancellationToken);

        if (wasConfirmed)
            PromoteWaiting(session);

        await sessionRepository.SaveChangesAsync(cancellationToken);

        return ServiceResult.NoContent();
    }

    public async Task<ServiceResult> TransferHostAsync(
        int id,
        string currentHostId,
        string newHostId,
        CancellationToken cancellationToken = default)
    {
        var session = await sessionRepository.GetWithSignupsAsync(
            id, cancellationToken);

        if (session is null)
            return ServiceResult.NotFound("Spelavond niet gevonden.");

        if (session.HostId != currentHostId)
            return ServiceResult.Forbidden(
                "Alleen de huidige host kan het hostschap overdragen.");

        if (session.IsCancelled)
            return ServiceResult.Conflict(
                "Het hostschap kan niet worden overgedragen van een geannuleerde spelavond.");

        var newHostSignup = session.Signups.FirstOrDefault(
            s => s.MemberId == newHostId && s.IsConfirmed);

        if (newHostSignup is null)
            return ServiceResult.BadRequest(
                "De nieuwe host moet een bevestigde deelnemer zijn.");

        session.HostId = newHostId;

        await sessionRepository.SaveChangesAsync(cancellationToken);

        return ServiceResult.NoContent();
    }

    public async Task<ServiceResult<SignupDto>> SetBroughtGameAsync(
        int id,
        string memberId,
        int? gameId,
        CancellationToken cancellationToken = default)
    {
        var session = await sessionRepository.GetWithSignupsAsync(
            id, cancellationToken);

        if (session is null)
            return ServiceResult<SignupDto>.NotFound(
                "Spelavond niet gevonden.");

        var signup = session.Signups.FirstOrDefault(
            s => s.MemberId == memberId);

        if (signup is null)
            return ServiceResult<SignupDto>.NotFound(
                "Je moet aangemeld zijn om een game te koppelen.");

        Game? game = null;

        if (gameId.HasValue)
        {
            game = await sessionRepository.GetGameAsync(
                gameId.Value, cancellationToken);

            if (game is null)
                return ServiceResult<SignupDto>.NotFound(
                    "Game niet gevonden.");
        }

        signup.BroughtGameId = gameId;
        signup.BroughtGame = game;

        await sessionRepository.SaveChangesAsync(cancellationToken);

        var confirmedCount = session.Signups.Count(s => s.IsConfirmed);

        return ServiceResult<SignupDto>.Ok(
            MapSignupToDto(signup, confirmedCount));
    }

    private static void RebalanceSignups(GameSession session)
    {
        var confirmed = session.Signups
            .Where(s => s.IsConfirmed)
            .OrderBy(s => s.CreatedAt)
            .ThenBy(s => s.Id)
            .ToList();

        foreach (var signup in confirmed.Skip(session.Capacity))
            signup.IsConfirmed = false;

        PromoteWaiting(session);
    }

    private static void PromoteWaiting(GameSession session)
    {
        var confirmedCount = session.Signups.Count(s => s.IsConfirmed);
        var availableSpots = session.Capacity - confirmedCount;

        if (availableSpots <= 0)
            return;

        var waiting = session.Signups
            .Where(s => !s.IsConfirmed)
            .OrderBy(s => s.CreatedAt)
            .ThenBy(s => s.Id)
            .Take(availableSpots);

        foreach (var signup in waiting)
            signup.IsConfirmed = true;
    }

    private static SignupDto MapSignupToDto(
        Signup signup,
        int confirmedCount)
    {
        return new SignupDto
        {
            Id = signup.Id,
            MemberId = signup.MemberId,
            MemberName = signup.Member?.UserName ?? "",
            IsConfirmed = signup.IsConfirmed,
            CreatedAt = signup.CreatedAt,
            BroughtGameId = signup.BroughtGameId,
            BroughtGameTitle = signup.BroughtGame?.Title,
            BroughtGameFits = signup.BroughtGame is null
                ? null
                : confirmedCount >= signup.BroughtGame.MinPlayers &&
                  confirmedCount <= signup.BroughtGame.MaxPlayers
        };
    }

    private static SessionDto MapToDto(GameSession session)
    {
        return new SessionDto
        {
            Id = session.Id,
            HostId = session.HostId,
            HostName = session.Host?.UserName ?? "",
            Title = session.Title,
            StartsAt = session.StartsAt,
            Place = session.Place,
            Capacity = session.Capacity,
            IsCancelled = session.IsCancelled
        };
    }

    private string? ValidateSession(
        string title,
        DateTime startsAt,
        string place,
        int capacity)
    {
        if (string.IsNullOrWhiteSpace(title))
            return "Titel is verplicht.";

        if (string.IsNullOrWhiteSpace(place))
            return "Locatie is verplicht.";

        if (capacity < 1)
            return "Capaciteit moet minimaal 1 zijn.";

        if (startsAt <= timeProvider.GetUtcNow().UtcDateTime)
            return "De startdatum moet in de toekomst liggen.";

        return null;
    }
}