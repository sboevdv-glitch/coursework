namespace BoardGameJournal.Models;

/// <summary>Участник игровых встреч.</summary>
public class Player
{
    public int Id { get; set; }

    public string DisplayName { get; set; } = string.Empty;

    public string Nickname { get; set; } = string.Empty;

    /// <summary>Псевдоним, приведённый к нижнему регистру и без лишних пробелов.</summary>
    public string NormalizedNickname { get; set; } = string.Empty;

    public bool IsArchived { get; set; }

    public List<SessionParticipant> Participations { get; set; } = new();
}
