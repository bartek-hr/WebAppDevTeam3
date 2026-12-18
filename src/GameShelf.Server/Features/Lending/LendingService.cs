using GameShelf.Server.Models;
using GameShelf.Server.Repositories;
using GameShelf.Server.Shared;

namespace GameShelf.Server.Features.Lending;

public interface ILendingService
{
    Task<IReadOnlyList<BoxDto>> GetBoxesAsync(CancellationToken cancellationToken = default);
    Task<ServiceResult<BoxDto>> CreateBoxAsync(string callerId, CreateBoxRequest request, CancellationToken cancellationToken = default);
    Task<ServiceResult<BoxDto>> UpdateBoxAsync(string callerId, int boxId, UpdateBoxRequest request, CancellationToken cancellationToken = default);
    Task<ServiceResult> DeleteBoxAsync(string callerId, int boxId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<LoanRequestDto>> GetRequestsAsync(string callerId, CancellationToken cancellationToken = default);
    Task<ServiceResult<LoanRequestDto>> CreateRequestAsync(string callerId, int boxId, CancellationToken cancellationToken = default);
    Task<ServiceResult<LoanRequestDto>> ApproveRequestAsync(string callerId, int requestId, CancellationToken cancellationToken = default);
    Task<ServiceResult<LoanRequestDto>> RejectRequestAsync(string callerId, int requestId, CancellationToken cancellationToken = default);
}

// Status codes follow Features/README.md: a state conflict is 409 Conflict
public sealed class LendingService(
    IBoxRepository boxRepository,
    ILoanRequestRepository loanRequestRepository,
    ILoanRepository loanRepository,
    IGameRepository gameRepository,
    TimeProvider timeProvider) : ILendingService
{
    public const int MaxConditionLength = 500;

    private const string BoxNotListed = "Deze doos staat niet op de uitleenlijst.";
    private const string NotYourBox = "Je kunt alleen je eigen dozen aanpassen.";
    private const string RequestNotFound = "Deze aanvraag bestaat niet.";
    private const string NotBoxOwner = "Alleen de eigenaar van de doos kan deze aanvraag goedkeuren of afwijzen.";
    private const string AlreadyDecided = "Over deze aanvraag is al beslist.";
    private const string ApprovedAwaitingLoan = "Er is al een aanvraag goedgekeurd die nog geen lening is.";

    public async Task<IReadOnlyList<BoxDto>> GetBoxesAsync(CancellationToken cancellationToken = default)
    {
        var boxes = await boxRepository.GetListedAsync(cancellationToken);
        var onLoan = await loanRepository.GetActiveLoanBoxIdsAsync(cancellationToken);
        return boxes.Select(box => box.ToDto(onLoan.Contains(box.Id))).ToList();
    }

    public async Task<ServiceResult<BoxDto>> CreateBoxAsync(
        string callerId,
        CreateBoxRequest request,
        CancellationToken cancellationToken = default)
    {
        if (request.GameId is not > 0)
            return ServiceResult<BoxDto>.BadRequest("Kies een game");

        if (!TryGetCondition(request.Condition, out var condition, out var conditionError))
            return ServiceResult<BoxDto>.BadRequest(conditionError);

        var game = await gameRepository.GetByIdAsync(request.GameId.Value, cancellationToken);
        if (game is null)
            return ServiceResult<BoxDto>.NotFound("Deze game staat niet in de catalogus.");

        // The game does not have to be in the owner's collection
        var box = new Box { OwnerId = callerId, GameId = game.Id, Condition = condition };
        await boxRepository.AddAsync(box, cancellationToken);
        return ServiceResult<BoxDto>.Created(box.ToDto(false, game));
    }

    public async Task<ServiceResult<BoxDto>> UpdateBoxAsync(
        string callerId,
        int boxId,
        UpdateBoxRequest request,
        CancellationToken cancellationToken = default)
    {
        var box = await boxRepository.FindListedByIdAsync(boxId, cancellationToken);
        if (box is null)
            return ServiceResult<BoxDto>.NotFound(BoxNotListed);

        if (box.OwnerId != callerId)
            return ServiceResult<BoxDto>.Forbidden(NotYourBox);

        if (await loanRepository.HasActiveLoanAsync(box.Id, cancellationToken))
            return ServiceResult<BoxDto>.Conflict("Deze doos is uitgeleend en kan pas worden aangepast als hij terug is.");

        if (!TryGetCondition(request.Condition, out var condition, out var conditionError))
            return ServiceResult<BoxDto>.BadRequest(conditionError);

        box.Condition = condition;
        await boxRepository.SaveChangesAsync(cancellationToken);
        return ServiceResult<BoxDto>.Ok(box.ToDto(false));
    }

    public async Task<ServiceResult> DeleteBoxAsync(string callerId, int boxId, CancellationToken cancellationToken = default)
    {
        var box = await boxRepository.FindListedByIdAsync(boxId, cancellationToken);
        if (box is null)
            return ServiceResult.NotFound(BoxNotListed);

        if (box.OwnerId != callerId)
            return ServiceResult.Forbidden(NotYourBox);

        if (await loanRepository.HasActiveLoanAsync(box.Id, cancellationToken))
            return ServiceResult.Conflict("Deze doos is uitgeleend en kan pas van de lijst als hij terug is.");

        if (await loanRequestRepository.HasApprovedAwaitingLoanAsync(box.Id, cancellationToken))
            return ServiceResult.Conflict(ApprovedAwaitingLoan);

        // Soft delete: history stays, and the removal and the rejections are saved together
        box.IsRemoved = true;
        var pending = await loanRequestRepository.FindPendingForBoxAsync(box.Id, cancellationToken: cancellationToken);
        foreach (var request in pending)
            request.Status = LoanRequestStatus.Rejected;

        await boxRepository.SaveChangesAsync(cancellationToken);
        return ServiceResult.NoContent();
    }

    public async Task<IReadOnlyList<LoanRequestDto>> GetRequestsAsync(string callerId, CancellationToken cancellationToken = default)
    {
        var requests = await loanRequestRepository.GetForMemberAsync(callerId, cancellationToken);
        return requests.Select(request => request.ToDto()).ToList();
    }

    public async Task<ServiceResult<LoanRequestDto>> CreateRequestAsync(
        string callerId,
        int boxId,
        CancellationToken cancellationToken = default)
    {
        var box = await boxRepository.FindListedByIdAsync(boxId, cancellationToken);
        if (box is null)
            return ServiceResult<LoanRequestDto>.NotFound(BoxNotListed);

        if (box.OwnerId == callerId)
            return ServiceResult<LoanRequestDto>.Forbidden("Je kunt je eigen doos niet aanvragen.");

        if (await loanRepository.HasActiveLoanAsync(box.Id, cancellationToken))
            return ServiceResult<LoanRequestDto>.Conflict("Deze doos is uitgeleend en kan pas worden aangevraagd als hij terug is.");

        if (await loanRequestRepository.HasPendingRequestAsync(box.Id, callerId, cancellationToken))
            return ServiceResult<LoanRequestDto>.Conflict("Je hebt deze doos al aangevraagd.");

        var loanRequest = new LoanRequest
        {
            BoxId = box.Id,
            RequesterId = callerId,
            Status = LoanRequestStatus.Pending,
            CreatedOn = timeProvider.ClubToday(),
        };
        await loanRequestRepository.AddAsync(loanRequest, cancellationToken);
        return ServiceResult<LoanRequestDto>.Created(loanRequest.ToDto(box));
    }

    public async Task<ServiceResult<LoanRequestDto>> ApproveRequestAsync(
        string callerId,
        int requestId,
        CancellationToken cancellationToken = default)
    {
        var loanRequest = await loanRequestRepository.FindByIdWithBoxAsync(requestId, cancellationToken);
        if (loanRequest is null)
            return ServiceResult<LoanRequestDto>.NotFound(RequestNotFound);

        if (loanRequest.Box.OwnerId != callerId)
            return ServiceResult<LoanRequestDto>.Forbidden(NotBoxOwner);

        if (loanRequest.Box.IsRemoved)
            return ServiceResult<LoanRequestDto>.NotFound(BoxNotListed);

        if (loanRequest.Status != LoanRequestStatus.Pending)
            return ServiceResult<LoanRequestDto>.Conflict(AlreadyDecided);

        if (await loanRepository.HasActiveLoanAsync(loanRequest.BoxId, cancellationToken))
            return ServiceResult<LoanRequestDto>.Conflict("Deze doos is uitgeleend en kan pas weer worden uitgeleend als hij terug is.");

        if (await loanRequestRepository.HasApprovedAwaitingLoanAsync(loanRequest.BoxId, cancellationToken))
            return ServiceResult<LoanRequestDto>.Conflict(ApprovedAwaitingLoan);

        // Approving one request rejects the other pending requests for the box, saved in one go
        loanRequest.Status = LoanRequestStatus.Approved;
        var otherPending = await loanRequestRepository.FindPendingForBoxAsync(
            loanRequest.BoxId,
            excludeRequestId: loanRequest.Id,
            cancellationToken: cancellationToken);
        foreach (var other in otherPending.Where(other => other.Id != loanRequest.Id))
            other.Status = LoanRequestStatus.Rejected;

        await loanRequestRepository.SaveChangesAsync(cancellationToken);
        return ServiceResult<LoanRequestDto>.Ok(loanRequest.ToDto());
    }

    public async Task<ServiceResult<LoanRequestDto>> RejectRequestAsync(
        string callerId,
        int requestId,
        CancellationToken cancellationToken = default)
    {
        var loanRequest = await loanRequestRepository.FindByIdWithBoxAsync(requestId, cancellationToken);
        if (loanRequest is null)
            return ServiceResult<LoanRequestDto>.NotFound(RequestNotFound);

        if (loanRequest.Box.OwnerId != callerId)
            return ServiceResult<LoanRequestDto>.Forbidden(NotBoxOwner);

        if (loanRequest.Box.IsRemoved)
            return ServiceResult<LoanRequestDto>.NotFound(BoxNotListed);

        if (loanRequest.Status == LoanRequestStatus.Rejected)
            return ServiceResult<LoanRequestDto>.Conflict(AlreadyDecided);

        // Rejecting an approved request revokes the approval, as long as the box was not handed over yet.
        // That frees the box for another approval and for removing it from the list.
        if (loanRequest.Status == LoanRequestStatus.Approved
            && await loanRepository.HasLoanForRequestAsync(loanRequest.Id, cancellationToken))
            return ServiceResult<LoanRequestDto>.Conflict("Deze aanvraag is al een lening en kan niet meer worden ingetrokken.");

        loanRequest.Status = LoanRequestStatus.Rejected;
        await loanRequestRepository.SaveChangesAsync(cancellationToken);
        return ServiceResult<LoanRequestDto>.Ok(loanRequest.ToDto());
    }

    // The condition is always stored trimmed
    private static bool TryGetCondition(string? value, out string condition, out string error)
    {
        condition = value?.Trim() ?? "";
        error = "";

        if (condition.Length == 0)
            error = "Beschrijf de staat van de doos";
        else if (condition.Length > MaxConditionLength)
            error = $"Maximaal {MaxConditionLength} tekens";

        return error.Length == 0;
    }
}
