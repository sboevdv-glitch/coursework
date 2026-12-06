namespace BoardGameJournal.Models;

/// <summary>Участие игрока в конкретной встрече и его результат.</summary>
public class SessionParticipant
{
    public int SessionId { get; set; }

    public GameSession Session { get; set; } = null!;

    public int PlayerId { get; set; }

    public Player Player { get; set; } = null!;

    /// <summary>Очки; null означает «результат не записан» и отличается от 0.</summary>
    public int? Score { get; set; }

    public bool IsWinner { get; set; }
}
