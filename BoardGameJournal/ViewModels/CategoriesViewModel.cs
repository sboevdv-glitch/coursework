using System.Collections.ObjectModel;
using BoardGameJournal.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace BoardGameJournal.ViewModels;

public partial class CategoriesViewModel : ViewModelBase
{
    private readonly CategoryService _categoryService;
    private readonly IDialogService _dialogService;
    private int? _editingId;

    public CategoriesViewModel(CategoryService categoryService, IDialogService dialogService)
    {
        _categoryService = categoryService;
        _dialogService = dialogService;
    }

    public ObservableCollection<CategoryOption> Categories { get; } = new();

    [ObservableProperty]
    private CategoryOption? _selectedCategory;

    [ObservableProperty]
    private bool _isEditorOpen;

    [ObservableProperty]
    private string _editorHeading = "Новая категория";

    [ObservableProperty]
    private string _formName = string.Empty;

    [ObservableProperty]
    private string _errorMessage = string.Empty;

    [ObservableProperty]
    private bool _isBusy;

    public bool HasError => !string.IsNullOrWhiteSpace(ErrorMessage);

    public bool HasCategories => Categories.Count > 0;

    public bool HasNoCategories => Categories.Count == 0;

    public Task InitializeAsync() => LoadAsync();

    [RelayCommand]
    private Task RefreshAsync() => LoadAsync();

    [RelayCommand]
    private void NewCategory()
    {
        _editingId = null;
        EditorHeading = "Новая категория";
        FormName = string.Empty;
        ErrorMessage = string.Empty;
        IsEditorOpen = true;
    }

    [RelayCommand(CanExecute = nameof(CanEditCategory))]
    private void EditCategory()
    {
        if (SelectedCategory is null)
        {
            return;
        }

        _editingId = SelectedCategory.Id;
        EditorHeading = "Переименование категории";
        FormName = SelectedCategory.Name;
        ErrorMessage = string.Empty;
        IsEditorOpen = true;
    }

    [RelayCommand]
    private void EditCategoryItem(CategoryOption? item)
    {
        if (item is null)
        {
            return;
        }

        SelectedCategory = item;
        EditCategory();
    }

    [RelayCommand]
    private async Task SaveCategoryAsync()
    {
        try
        {
            IsBusy = true;
            ErrorMessage = string.Empty;

            int savedId;
            if (_editingId is int id)
            {
                await _categoryService.RenameAsync(id, FormName);
                savedId = id;
            }
            else
            {
                savedId = await _categoryService.CreateAsync(FormName);
            }

            IsEditorOpen = false;
            await LoadAsync();
            SelectedCategory = Categories.FirstOrDefault(c => c.Id == savedId) ?? SelectedCategory;
        }
        catch (ValidationException ex)
        {
            ErrorMessage = FormatErrors(ex.Errors);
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
    private void CancelEdit()
    {
        IsEditorOpen = false;
        ErrorMessage = string.Empty;
    }

    [RelayCommand]
    private async Task DeleteCategoryAsync(CategoryOption? item)
    {
        var category = item ?? SelectedCategory;
        if (category is null)
        {
            return;
        }

        var confirmed = _dialogService.Confirm(
            "Удаление категории",
            $"Удалить категорию «{category.Name}»?\nУдаление возможно только для категории без игр.");

        if (!confirmed)
        {
            return;
        }

        try
        {
            IsBusy = true;
            ErrorMessage = string.Empty;
            await _categoryService.DeleteAsync(category.Id);
            await LoadAsync();
        }
        catch (ValidationException ex)
        {
            ErrorMessage = FormatErrors(ex.Errors);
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

    private async Task LoadAsync()
    {
        try
        {
            IsBusy = true;
            ErrorMessage = string.Empty;

            var selectedId = SelectedCategory?.Id;
            var items = await _categoryService.GetAllAsync();

            Categories.Clear();
            foreach (var item in items)
            {
                Categories.Add(item);
            }

            SelectedCategory = Categories.FirstOrDefault(c => c.Id == selectedId);
            OnPropertyChanged(nameof(HasCategories));
            OnPropertyChanged(nameof(HasNoCategories));
            EditCategoryCommand.NotifyCanExecuteChanged();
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

    private bool CanEditCategory() => SelectedCategory is not null;

    partial void OnSelectedCategoryChanged(CategoryOption? value)
    {
        EditCategoryCommand.NotifyCanExecuteChanged();
    }

    partial void OnErrorMessageChanged(string value)
    {
        OnPropertyChanged(nameof(HasError));
    }

    private static string FormatErrors(IEnumerable<string> errors)
    {
        return string.Join(Environment.NewLine, errors.Select(e => "• " + e));
    }
}
