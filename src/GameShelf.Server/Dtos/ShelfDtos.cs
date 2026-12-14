using System.ComponentModel.DataAnnotations;
using GameShelf.Server.Features.Collection;

namespace GameShelf.Server.Dtos;

public record ShelfDto(
    int Id,
    string OwnerId,
    string Name,
    string Description,
    bool IsPublic,
    List<int> RecordIds);

public record ShelfDetailDto(
    int Id,
    string OwnerId,
    string Name,
    string Description,
    bool IsPublic,
    List<int> RecordIds,
    List<CollectionRecordDto> Records);

public record SaveShelfRequest(
    string? Name,
    string? Description,
    bool IsPublic) : IValidatableObject
{
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        var trimmedName = Name?.Trim() ?? string.Empty;
        if (trimmedName.Length == 0)
            yield return new ValidationResult("Geef je plank een naam.", [nameof(Name)]);
        else if (trimmedName.Length > 100)
            yield return new ValidationResult("Gebruik maximaal 100 tekens.", [nameof(Name)]);

        var trimmedDescription = Description?.Trim() ?? string.Empty;
        if (trimmedDescription.Length > 2000)
            yield return new ValidationResult("Gebruik maximaal 2000 tekens.", [nameof(Description)]);
    }
}

public record AddShelfRecordRequest(int RecordId);
