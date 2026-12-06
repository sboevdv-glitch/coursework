namespace BoardGameJournal.Models;

/// <summary>Категория настольных игр (справочник).</summary>
public class Category
{
    public int Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public List<BoardGame> Games { get; set; } = new();
}
