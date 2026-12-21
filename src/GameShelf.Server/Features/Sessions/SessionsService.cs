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
}

public sealed class SessionsService(
    IGameSessionRepository sessionRepository) : ISessionsService
{
    public async Task<ServiceResult<List<SessionDto>>> GetAllAsync(
        CancellationToken cancellationToken = default)
    {
        var sessions = await sessionRepository.GetAllAsync(cancellationToken);

        var result = sessions.Select(MapToDto).ToList();

        return ServiceResult<List<SessionDto>>.Ok(result);
    }

    public async Task<ServiceResult<SessionDto>> GetByIdAsync(
        int id,
        CancellationToken cancellationToken = default)
    {
        var session = await sessionRepository.GetByIdAsync(
            id,
            cancellationToken);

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
            dto.Title,
            dto.StartsAt,
            dto.Place,
            dto.Capacity);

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

        var createdSession = await sessionRepository.GetByIdAsync(
            session.Id,
            cancellationToken);

        return ServiceResult<SessionDto>.Created(
            MapToDto(createdSession!),
            $"/api/sessions/{createdSession!.Id}");
    }

    public async Task<ServiceResult<SessionDto>> UpdateAsync(
        int id,
        string userId,
        UpdateSessionDto dto,
        CancellationToken cancellationToken = default)
    {
        var session = await sessionRepository.FindByIdAsync(
            id,
            cancellationToken);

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
            dto.Title,
            dto.StartsAt,
            dto.Place,
            dto.Capacity);

        if (validationError is not null)
            return ServiceResult<SessionDto>.BadRequest(validationError);

        session.Title = dto.Title.Trim();
        session.StartsAt = dto.StartsAt;
        session.Place = dto.Place.Trim();
        session.Capacity = dto.Capacity;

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
            id,
            cancellationToken);

        if (session is null)
            return ServiceResult.NotFound(
                "Spelavond niet gevonden.");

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

    private static string? ValidateSession(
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

        if (startsAt <= DateTime.UtcNow)
            return "De startdatum moet in de toekomst liggen.";

        return null;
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
}