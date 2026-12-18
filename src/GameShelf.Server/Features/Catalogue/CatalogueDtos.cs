using System.ComponentModel.DataAnnotations;

namespace GameShelf.Server.Features.Catalogue;

// The response is GameDto from Features/Collection: one shape for a game across the whole API

// The same limits and messages as the form in the frontend (features/catalogue/gameSchema.ts).
// The fields are nullable, so a missing field gives our own message.
public sealed record CreateGameRequest(
    [Required(ErrorMessage = "Vul een titel in")]
    [StringLength(200, ErrorMessage = "Maximaal 200 tekens")]
    string? Title,

    [Required(ErrorMessage = "Vul een uitgever in")]
    [StringLength(100, ErrorMessage = "Maximaal 100 tekens")]
    string? Publisher,

    // The upper limit (next year) depends on today, so it lives in the service
    [Required(ErrorMessage = "Vul een jaartal in")]
    int? ReleaseYear,

    [Required(ErrorMessage = "Kies of typ een categorie")]
    [StringLength(50, ErrorMessage = "Maximaal 50 tekens")]
    string? Category,

    [Required(ErrorMessage = "Vul een aantal in")]
    [Range(1, 100, ErrorMessage = "Het aantal spelers ligt tussen 1 en 100")]
    int? MinPlayers,

    [Required(ErrorMessage = "Vul een aantal in")]
    [Range(1, 100, ErrorMessage = "Het aantal spelers ligt tussen 1 en 100")]
    int? MaxPlayers,

    [Required(ErrorMessage = "Vul de speelduur in")]
    [Range(1, 1440, ErrorMessage = "De speelduur ligt tussen 1 en 1440 minuten")]
    int? PlayingTimeMinutes,

    string? BoxImageUrl = null);
