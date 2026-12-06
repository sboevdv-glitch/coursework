namespace BoardGameJournal.Models;

/// <summary>Одна сыгранная партия одной игры.</summary>
public class GameSession
{
    public int Id { get; set; }

    public int GameId { get; set; }

    public BoardGame Game { get; set; } = null!;

    /// <summary>Момент окончания/начала партии в UTC.</summary>
    public DateTime PlayedAtUtc { get; set; }

    public int? DurationMinutes { get; set; }

    public string? Notes { get; set; }

    /// <summary>Снимок минимального числа игроков, действовавшего при записи.</summary>
    public int MinPlayersAtPlay { get; set; }

    /// <summary>Снимок максимального числа игроков, действовавшего при записи.</summary>
    public int MaxPlayersAtPlay { get; set; }

    public List<SessionParticipant> Participants { get; set; } = new();
}
