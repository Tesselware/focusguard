using System.IO;
using System.Text.Json;
using Tesselware.FocusGuard.Core.Models;
using Tesselware.FocusGuard.Core.Services;

namespace Tesselware.FocusGuard.ViewModels;

public sealed class RemindersPageViewModel : PageViewModel
{
    private readonly LocalPlanReader _reader;
    private bool _isBusy;
    private string? _errorMessage;

    public RemindersPageViewModel(LocalPlanReader reader)
        : base("Напоминания", "Ближайшие сигналы для важных дел")
    {
        _reader = reader;
        Reminders = Array.Empty<ReminderItem>();
        LoadCommand = new AsyncRelayCommand(LoadAsync, () => !IsBusy);
    }

    public IReadOnlyList<ReminderItem> Reminders { get; private set; }
    public AsyncRelayCommand LoadCommand { get; }
    public bool IsBusy
    {
        get => _isBusy;
        private set
        {
            if (SetProperty(ref _isBusy, value))
            {
                LoadCommand.RaiseCanExecuteChanged();
                OnPropertyChanged(nameof(IsReady));
                OnPropertyChanged(nameof(IsEmpty));
            }
        }
    }

    public string? ErrorMessage
    {
        get => _errorMessage;
        private set
        {
            if (SetProperty(ref _errorMessage, value))
            {
                OnPropertyChanged(nameof(HasError));
                OnPropertyChanged(nameof(IsReady));
                OnPropertyChanged(nameof(IsEmpty));
            }
        }
    }

    public bool HasError => !string.IsNullOrWhiteSpace(ErrorMessage);
    public bool IsReady => !IsBusy && !HasError;
    public bool IsEmpty => IsReady && Reminders.Count == 0;
    public string SourceLabel => "Источник: Data/today.json";

    public async Task LoadAsync()
    {
        if (IsBusy)
        {
            return;
        }

        IsBusy = true;
        ErrorMessage = null;
        try
        {
            var plan = await _reader.LoadTodayAsync();
            Reminders = plan.Reminders;
        }
        catch (FileNotFoundException)
        {
            Reminders = Array.Empty<ReminderItem>();
            ErrorMessage = "Локальный план не найден. Проверьте файл Data/today.json.";
        }
        catch (JsonException)
        {
            Reminders = Array.Empty<ReminderItem>();
            ErrorMessage = "Локальный план содержит ошибку формата. Исправьте JSON и загрузите данные снова.";
        }
        catch (InvalidDataException ex)
        {
            Reminders = Array.Empty<ReminderItem>();
            ErrorMessage = ex.Message;
        }
        catch (Exception)
        {
            Reminders = Array.Empty<ReminderItem>();
            ErrorMessage = "Не удалось прочитать локальные напоминания. Попробуйте загрузить данные снова.";
        }
        finally
        {
            IsBusy = false;
            OnPropertyChanged(nameof(Reminders));
            OnPropertyChanged(nameof(IsReady));
            OnPropertyChanged(nameof(IsEmpty));
        }
    }
}

public sealed class SettingsPageViewModel : PageViewModel
{
    private readonly Func<bool> _isDarkTheme;
    private readonly Action _toggleTheme;

    public SettingsPageViewModel(Func<bool> isDarkTheme, Action toggleTheme)
        : base("Настройки", "Поведение и внешний вид FocusGuard")
    {
        _isDarkTheme = isDarkTheme;
        _toggleTheme = toggleTheme;
        ToggleThemeCommand = new RelayCommand(_ => ToggleTheme());
    }

    public RelayCommand ToggleThemeCommand { get; }
    public string VersionLabel => "Версия 0.1.0";
    public string DataModeLabel => "Локальный read-only режим";
    public string DataSourceLabel => "Data/today.json рядом с приложением";
    public string PrivacyLabel => "План не отправляется в сеть и не записывается приложением.";
    public string ThemeLabel => _isDarkTheme() ? "Сейчас включена тёмная тема" : "Сейчас включена светлая тема";
    public string ToggleThemeLabel => _isDarkTheme() ? "Переключить на светлую тему" : "Переключить на тёмную тему";

    public void RefreshTheme()
    {
        OnPropertyChanged(nameof(ThemeLabel));
        OnPropertyChanged(nameof(ToggleThemeLabel));
    }

    private void ToggleTheme()
    {
        _toggleTheme();
        RefreshTheme();
    }
}
