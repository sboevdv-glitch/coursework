using System.Collections.ObjectModel;
using BoardGameJournal.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace BoardGameJournal.ViewModels;

public partial class SessionsViewModel : ViewModelBase
{
    private readonly SessionService _sessionService;
    private readonly GameService _gameService;
    private readonly PlayerService _playerService;
    private readonly IDialogService _dialogService;
    private readonly Func<int, Task> _openSession;
    private readonly Func<Task> _newSession;

    public SessionsViewModel(
        SessionService sessionService,
        GameService gameService,
        PlayerService playerService,
        IDialogService dialogService,
        Func<int, Task> openSession,
        Func<Task> newSession)
    {
        _sessionService = sessionService;
        _gameService = gameService;
        _playerService = playerService;
        _dialogService = dialogService;
        _openSession = openSession;
        _newSession = newSession;
    }

    public ObservableCollection<SessionListItem> Sessions { get; } = new();

    public ObservableCollection<GameOption> GameFilters { get; } = new();

    public ObservableCollection<PlayerOption> PlayerFilters { get; } = new();

    [ObservableProperty]
    private GameOption? _selectedGameFilter;

    [ObservableProperty]
    private PlayerOption? _selectedPlayerFilter;

    [ObservableProperty]
    private DateTime? _dateFrom;

    [ObservableProperty]
    private DateTime? _dateTo;

    [ObservableProperty]
    private SessionListItem? _selectedSession;

    [ObservableProperty]
    private string _errorMessage = string.Empty;

    [ObservableProperty]
    private bool _isBusy;

    public bool HasError => !string.IsNullOrWhiteSpace(ErrorMessage);

    public bool HasSessions => Sessions.Count > 0;

    public bool HasNoSessions => Sessions.Count == 0;

    public async Task InitializeAsync()
    {
        await LoadFilterOptionsAsync();
        await LoadSessionsAsync();
    }

    [RelayCommand]
    private async Task RefreshAsync()
    {
        await LoadFilterOptionsAsync();
        await LoadSessionsAsync();
    }

    [RelayCommand]
    private async Task ApplyFiltersAsync()
    {
        if (DateFrom.HasValue && DateTo.HasValue && DateFrom.Value.Date > DateTo.Value.Date)
        {
            ErrorMessage = "Начало периода не может быть позже конца периода.";
            return;
        }

        await LoadSessionsAsync();
    }

    [RelayCommand]
    private async Task ClearFiltersAsync()
    {
        SelectedGameFilter = GameFilters.FirstOrDefault();
        SelectedPlayerFilter = PlayerFilters.FirstOrDefault();
        DateFrom = null;
        DateTo = null;
        await LoadSessionsAsync();
    }

    [RelayCommand]
    private Task NewSessionAsync() => _newSession();

    [RelayCommand]
    private Task EditSessionAsync(SessionListItem? item)
    {
        var session = item ?? SelectedSession;
        return session is null ? Task.CompletedTask : _openSession(session.Id);
    }

    [RelayCommand]
    private async Task DeleteSessionAsync(SessionListItem? item)
    {
        var session = item ?? SelectedSession;
        if (session is null)
        {
            return;
        }

        var confirmed = _dialogService.Confirm(
            "Удаление встречи",
            $"Удалить встречу «{session.GameTitle}» от {session.PlayedAtText}?\nУчастники этой встречи также будут удалены, статистика пересчитается.");

        if (!confirmed)
        {
            return;
        }

        try
        {
            IsBusy = true;
            ErrorMessage = string.Empty;
            await _sessionService.DeleteAsync(session.Id);
            await LoadSessionsAsync();
        }
        catch (Exception ex)
        {
            ErrorMessage = ex.Message;
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task LoadFilterOptionsAsync()
    {
        var selectedGameId = SelectedGameFilter?.Id ?? 0;
        var selectedPlayerId = SelectedPlayerFilter?.Id ?? 0;

        var games = await _gameService.GetOptionsAsync(includeArchived: true);
        var players = await _playerService.GetOptionsAsync(includeArchived: true);

        GameFilters.Clear();
        GameFilters.Add(new GameOption(0, "Все игры", 0, 0, false));
        foreach (var game in games)
        {
            GameFilters.Add(game);
        }

        PlayerFilters.Clear();
        PlayerFilters.Add(new PlayerOption(0, "Все игроки", string.Empty, false));
        foreach (var player in players)
        {
            PlayerFilters.Add(player);
        }

        SelectedGameFilter = GameFilters.FirstOrDefault(g => g.Id == selectedGameId) ?? GameFilters[0];
        SelectedPlayerFilter = PlayerFilters.FirstOrDefault(p => p.Id == selectedPlayerId) ?? PlayerFilters[0];
    }

    private async Task LoadSessionsAsync()
    {
        try
        {
            IsBusy = true;
            ErrorMessage = string.Empty;

            var selectedId = SelectedSession?.Id;
            var filter = new SessionFilter(
                SelectedGameFilter is { Id: > 0 } game ? game.Id : null,
                SelectedPlayerFilter is { Id: > 0 } player ? player.Id : null,
                DateFrom?.Date,
                DateTo?.Date);

            var items = await _sessionService.GetHistoryAsync(filter);

            Sessions.Clear();
            foreach (var item in items)
            {
                Sessions.Add(item);
            }

            SelectedSession = Sessions.FirstOrDefault(s => s.Id == selectedId);

            OnPropertyChanged(nameof(HasSessions));
            OnPropertyChanged(nameof(HasNoSessions));
        }
        catch (Exception ex)
        {
            ErrorMessage = ex.Message;
        }
        finally
        {
            IsBusy = false;
        }
    }

    partial void OnErrorMessageChanged(string value)
    {
        OnPropertyChanged(nameof(HasError));
    }
}
