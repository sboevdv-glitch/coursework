using System.Collections.ObjectModel;
using BoardGameJournal.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace BoardGameJournal.ViewModels;

public partial class GameCardViewModel : ViewModelBase
{
    private readonly GameService _gameService;
    private readonly SessionService _sessionService;
    private readonly IDialogService _dialogService;
    private readonly int _gameId;
    private readonly Func<Task> _onBack;
    private readonly Func<Task> _onEdit;
    private readonly Func<Task> _onNewSession;
    private readonly Func<int, Task> _onOpenSession;

    public GameCardViewModel(
        GameService gameService,
        SessionService sessionService,
        IDialogService dialogService,
        int gameId,
        Func<Task> onBack,
        Func<Task> onEdit,
        Func<Task> onNewSession,
        Func<int, Task> onOpenSession)
    {
        _gameService = gameService;
        _sessionService = sessionService;
        _dialogService = dialogService;
        _gameId = gameId;
        _onBack = onBack;
        _onEdit = onEdit;
        _onNewSession = onNewSession;
        _onOpenSession = onOpenSession;
    }

    public ObservableCollection<SessionCardItem> Sessions { get; } = new();

    [ObservableProperty]
    private GameListItem? _game;

    [ObservableProperty]
    private string _errorMessage = string.Empty;

    [ObservableProperty]
    private bool _isBusy;

    public bool HasError => !string.IsNullOrWhiteSpace(ErrorMessage);

    public bool HasSessions => Sessions.Count > 0;

    public bool HasNoSessions => Sessions.Count == 0;

    public async Task InitializeAsync()
    {
        try
        {
            IsBusy = true;
            ErrorMessage = string.Empty;

            Game = await _gameService.GetDetailsAsync(_gameId);
            if (Game is null)
            {
                ErrorMessage = "Игра не найдена.";
                return;
            }

            Sessions.Clear();
            var items = await _sessionService.GetForGameAsync(_gameId);
            foreach (var item in items)
            {
                Sessions.Add(item);
            }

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

    [RelayCommand]
    private Task BackAsync() => _onBack();

    [RelayCommand]
    private Task EditGameAsync() => _onEdit();

    [RelayCommand]
    private Task NewSessionAsync() => _onNewSession();

    [RelayCommand]
    private Task OpenSessionAsync(SessionCardItem? item)
    {
        return item is null ? Task.CompletedTask : _onOpenSession(item.Id);
    }

    [RelayCommand]
    private async Task ToggleArchiveAsync()
    {
        if (Game is null)
        {
            return;
        }

        try
        {
            if (!Game.IsArchived)
            {
                var confirmed = _dialogService.Confirm(
                    "Архивирование игры",
                    $"Скрыть «{Game.Title}» из нового выбора? История встреч сохранится.");

                if (!confirmed)
                {
                    return;
                }
            }

            await _gameService.SetArchivedAsync(Game.Id, !Game.IsArchived);
            await InitializeAsync();
        }
        catch (Exception ex)
        {
            ErrorMessage = ex.Message;
        }
    }

    partial void OnErrorMessageChanged(string value)
    {
        OnPropertyChanged(nameof(HasError));
    }
}
