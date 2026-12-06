namespace BoardGameJournal.Services;

/// <summary>Ошибка бизнес-правила, которую можно показать пользователю.</summary>
public sealed class ValidationException : Exception
{
    public ValidationException(string error)
        : this(new[] { error })
    {
    }

    public ValidationException(IEnumerable<string> errors)
        : base(string.Join(Environment.NewLine, errors))
    {
        Errors = errors.Where(e => !string.IsNullOrWhiteSpace(e)).Distinct().ToList();
    }

    public IReadOnlyList<string> Errors { get; }
}
