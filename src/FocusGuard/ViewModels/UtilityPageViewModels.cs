using System.Diagnostics;
using System.IO;
using System.Text.Json;
using Tesselware.FocusGuard.Core.Models;
using Tesselware.FocusGuard.Core.Persistence;
using Tesselware.FocusGuard.Core.Services;

namespace Tesselware.FocusGuard.ViewModels;

public sealed class RemindersPageViewModel : PageViewModel
{
    private readonly FocusGuardStore? _store;
    private readonly LocalPlanReader? _reader;
    private bool _isBusy;
    private string? _errorMessage;
    private ReminderItem? _deletedReminder;
    private int _deletedIndex = -1;
    private string _newTitle = string.Empty;
    private string _newTime = "09:00";
    private string _newKind = "once";
    private string _newNote = string.Empty;

    public RemindersPageViewModel(FocusGuardStore store)
        : base("Напоминания", "Ближайшие сигналы для важных дел")
    {
        _store = store;
        Reminders = Array.Empty<ReminderItem>();
        LoadCommand = new AsyncRelayCommand(LoadAsync, () => !IsBusy);
        AddCommand = new AsyncRelayCommand(AddReminderAsync, () => CanAdd);
        DeleteCommand = new RelayCommand(parameter => _ = DeleteReminderAsync(parameter as ReminderItem));
        UndoDeleteCommand = new AsyncRelayCommand(UndoDeleteAsync, () => HasUndo);
    }

    public RemindersPageViewModel(LocalPlanReader reader)
        : this(new FocusGuardStore())
    {
        _reader = reader;
        _store = null;
    }

    public IReadOnlyList<ReminderItem> Reminders { get; private set; }
    public AsyncRelayCommand LoadCommand { get; }
    public AsyncRelayCommand AddCommand { get; }
    public RelayCommand DeleteCommand { get; }
    public AsyncRelayCommand UndoDeleteCommand { get; }

    public string NewTitle
    {
        get => _newTitle;
        set
        {
            if (SetProperty(ref _newTitle, value))
            {
                OnPropertyChanged(nameof(CanAdd));
                AddCommand.RaiseCanExecuteChanged();
            }
        }
    }

    public string NewTime
    {
        get => _newTime;
        set
        {
            if (SetProperty(ref _newTime, value))
            {
                OnPropertyChanged(nameof(CanAdd));
                AddCommand.RaiseCanExecuteChanged();
            }
        }
    }

    public string NewKind
    {
        get => _newKind;
        set => SetProperty(ref _newKind, value);
    }

    public string NewNote
    {
        get => _newNote;
        set => SetProperty(ref _newNote, value);
    }

    public bool CanAdd => _store is not null
        && !IsBusy
        && !string.IsNullOrWhiteSpace(NewTitle)
        && TimeOnly.TryParse(NewTime, out _);

    public bool HasUndo => _deletedReminder is not null;
    public string SourceLabel => _store is null ? "Источник: Data/today.json" : $"Данные: {_store.DataDirectory}";

    public bool IsBusy
    {
        get => _isBusy;
        private set
        {
            if (SetProperty(ref _isBusy, value))
            {
                LoadCommand.RaiseCanExecuteChanged();
                AddCommand.RaiseCanExecuteChanged();
                OnPropertyChanged(nameof(IsReady));
                OnPropertyChanged(nameof(IsEmpty));
                OnPropertyChanged(nameof(CanAdd));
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
            if (_store is not null)
            {
                Reminders = _store.CurrentState.Reminders
                    .OrderBy(reminder => reminder.Time, StringComparer.Ordinal)
                    .ToList();
            }
            else if (_reader is not null)
            {
                var plan = await _reader.LoadTodayAsync();
                Reminders = plan.Reminders;
            }
            else
            {
                Reminders = Array.Empty<ReminderItem>();
            }
        }
        catch (FileNotFoundException)
        {
            Reminders = Array.Empty<ReminderItem>();
            ErrorMessage = "Локальный план не найден. Проверьте файл Data/today.json.";
        }
        catch (JsonException)
        {
            Reminders = Array.Empty<ReminderItem>();
            ErrorMessage = "Локальный план содержит ошибку формата. Исправьте данные и загрузите снова.";
        }
        catch (InvalidDataException ex)
        {
            Reminders = Array.Empty<ReminderItem>();
            ErrorMessage = ex.Message;
        }
        catch (Exception)
        {
            Reminders = Array.Empty<ReminderItem>();
            ErrorMessage = "Не удалось прочитать напоминания. Попробуйте загрузить данные снова.";
        }
        finally
        {
            IsBusy = false;
            OnPropertyChanged(nameof(Reminders));
            OnPropertyChanged(nameof(IsReady));
            OnPropertyChanged(nameof(IsEmpty));
        }
    }

    private async Task AddReminderAsync()
    {
        if (_store is null || !CanAdd || !TimeOnly.TryParse(NewTime, out _))
        {
            return;
        }

        try
        {
            var reminder = new ReminderItem(
                Guid.NewGuid().ToString("N"),
                NewTitle.Trim(),
                NewTime.Trim(),
                NewKind,
                true,
                string.IsNullOrWhiteSpace(NewNote) ? null : NewNote.Trim());
            _store.CurrentState.Reminders.Add(reminder);
            _store.CurrentState.TodayPlan = _store.CurrentState.TodayPlan with
            {
                Reminders = _store.CurrentState.Reminders.ToList()
            };
            await _store.SaveAsync();
            NewTitle = string.Empty;
            NewNote = string.Empty;
            await LoadAsync();
        }
        catch (IOException)
        {
            ErrorMessage = "Не удалось сохранить напоминание. Проверьте доступ к локальным данным.";
        }
    }

    private async Task DeleteReminderAsync(ReminderItem? reminder)
    {
        if (_store is null || reminder is null)
        {
            return;
        }

        var index = _store.CurrentState.Reminders.FindIndex(item => item.Id == reminder.Id);
        if (index < 0)
        {
            return;
        }

        try
        {
            _deletedReminder = _store.CurrentState.Reminders[index];
            _deletedIndex = index;
            _store.CurrentState.Reminders.RemoveAt(index);
            _store.CurrentState.TodayPlan = _store.CurrentState.TodayPlan with
            {
                Reminders = _store.CurrentState.Reminders.ToList()
            };
            await _store.SaveAsync();
            await LoadAsync();
            OnPropertyChanged(nameof(HasUndo));
            UndoDeleteCommand.RaiseCanExecuteChanged();
        }
        catch (IOException)
        {
            ErrorMessage = "Не удалось удалить напоминание. Данные не изменены.";
        }
    }

    private async Task UndoDeleteAsync()
    {
        if (_store is null || _deletedReminder is null)
        {
            return;
        }

        var insertAt = Math.Clamp(_deletedIndex, 0, _store.CurrentState.Reminders.Count);
        _store.CurrentState.Reminders.Insert(insertAt, _deletedReminder);
        _store.CurrentState.TodayPlan = _store.CurrentState.TodayPlan with
        {
            Reminders = _store.CurrentState.Reminders.ToList()
        };
        await _store.SaveAsync();
        _deletedReminder = null;
        _deletedIndex = -1;
        await LoadAsync();
        OnPropertyChanged(nameof(HasUndo));
        UndoDeleteCommand.RaiseCanExecuteChanged();
    }
}

public sealed class HistoryPageViewModel : PageViewModel
{
    private readonly FocusGuardStore _store;
    private bool _isBusy;

    public HistoryPageViewModel(FocusGuardStore store)
        : base("История", "Завершённые сессии и ритм дня")
    {
        _store = store;
        Entries = Array.Empty<FocusHistoryEntry>();
        LoadCommand = new AsyncRelayCommand(LoadAsync, () => !IsBusy);
    }

    public IReadOnlyList<FocusHistoryEntry> Entries { get; private set; }
    public AsyncRelayCommand LoadCommand { get; }
    public bool IsBusy
    {
        get => _isBusy;
        private set
        {
            if (SetProperty(ref _isBusy, value))
            {
                LoadCommand.RaiseCanExecuteChanged();
            }
        }
    }

    public int SessionCount => Entries.Count;
    public int TotalMinutes => Entries.Sum(entry => entry.ActiveMinutes);
    public bool IsEmpty => Entries.Count == 0;

    public Task LoadAsync()
    {
        IsBusy = true;
        Entries = _store.CurrentState.History
            .OrderByDescending(entry => entry.RecordedAt)
            .ToList();
        OnPropertyChanged(nameof(Entries));
        OnPropertyChanged(nameof(SessionCount));
        OnPropertyChanged(nameof(TotalMinutes));
        OnPropertyChanged(nameof(IsEmpty));
        IsBusy = false;
        return Task.CompletedTask;
    }
}

public sealed class SettingsPageViewModel : PageViewModel
{
    private readonly Func<bool> _isDarkTheme;
    private readonly Action _toggleTheme;
    private readonly FocusGuardStore _store;
    private string _newProfileName = string.Empty;
    private string _newProfileMinutes = "25";
    private string? _statusMessage;

    public SettingsPageViewModel(Func<bool> isDarkTheme, Action toggleTheme, FocusGuardStore store)
        : base("Настройки", "Поведение и внешний вид FocusGuard")
    {
        _isDarkTheme = isDarkTheme;
        _toggleTheme = toggleTheme;
        _store = store;
        ToggleThemeCommand = new RelayCommand(_ => ToggleTheme());
        AddProfileCommand = new AsyncRelayCommand(AddProfileAsync, () => CanAddProfile);
        SelectProfileCommand = new RelayCommand(parameter => _ = SelectProfileAsync(parameter as FocusProfile));
        OpenDataFolderCommand = new RelayCommand(_ => OpenDataFolder());
        RestoreBackupCommand = new AsyncRelayCommand(RestoreBackupAsync, () => HasBackup);
    }

    public RelayCommand ToggleThemeCommand { get; }
    public AsyncRelayCommand AddProfileCommand { get; }
    public RelayCommand SelectProfileCommand { get; }
    public RelayCommand OpenDataFolderCommand { get; }
    public AsyncRelayCommand RestoreBackupCommand { get; }

    public string VersionLabel => "Версия 0.2.0";
    public string DataModeLabel => "Локальный режим с сохранением";
    public string DataSourceLabel => _store.DataDirectory;
    public string PrivacyLabel => "План, история и настройки остаются на этом устройстве.";
    public string ThemeLabel => _isDarkTheme() ? "Сейчас включена тёмная тема" : "Сейчас включена светлая тема";
    public string ToggleThemeLabel => _isDarkTheme() ? "Переключить на светлую тему" : "Переключить на тёмную тему";
    public string BackupLabel => HasBackup ? "Последняя резервная копия доступна" : "Резервная копия появится после первого изменения";
    public bool HasBackup => _store.HasBackup;
    public string? StatusMessage
    {
        get => _statusMessage;
        private set => SetProperty(ref _statusMessage, value);
    }

    public IReadOnlyList<FocusProfile> Profiles => _store.CurrentState.Profiles;
    public FocusProfile? ActiveProfile => _store.CurrentState.Profiles.FirstOrDefault(profile => profile.Id == _store.CurrentState.ActiveProfileId);

    public string NewProfileName
    {
        get => _newProfileName;
        set
        {
            if (SetProperty(ref _newProfileName, value))
            {
                OnPropertyChanged(nameof(CanAddProfile));
                AddProfileCommand.RaiseCanExecuteChanged();
            }
        }
    }

    public string NewProfileMinutes
    {
        get => _newProfileMinutes;
        set
        {
            if (SetProperty(ref _newProfileMinutes, value))
            {
                OnPropertyChanged(nameof(CanAddProfile));
                AddProfileCommand.RaiseCanExecuteChanged();
            }
        }
    }

    public bool CanAddProfile => !string.IsNullOrWhiteSpace(NewProfileName)
        && int.TryParse(NewProfileMinutes, out var minutes)
        && minutes is >= 1 and <= 240;
    public bool HotkeysEnabled
    {
        get => _store.CurrentState.Settings.HotkeysEnabled;
        set
        {
            if (_store.CurrentState.Settings.HotkeysEnabled != value)
            {
                _store.CurrentState.Settings.HotkeysEnabled = value;
                OnPropertyChanged();
                _ = SavePreferencesAsync();
            }
        }
    }

    public bool NotificationsEnabled
    {
        get => _store.CurrentState.Settings.NotificationsEnabled;
        set
        {
            if (_store.CurrentState.Settings.NotificationsEnabled != value)
            {
                _store.CurrentState.Settings.NotificationsEnabled = value;
                OnPropertyChanged();
                _ = SavePreferencesAsync();
            }
        }
    }

    public void RefreshFromState()
    {
        OnPropertyChanged(nameof(ThemeLabel));
        OnPropertyChanged(nameof(ToggleThemeLabel));
        OnPropertyChanged(nameof(BackupLabel));
        OnPropertyChanged(nameof(HasBackup));
        OnPropertyChanged(nameof(Profiles));
        OnPropertyChanged(nameof(ActiveProfile));
        OnPropertyChanged(nameof(HotkeysEnabled));
        OnPropertyChanged(nameof(NotificationsEnabled));
        RestoreBackupCommand.RaiseCanExecuteChanged();
    }

    private void ToggleTheme()
    {
        _toggleTheme();
        RefreshFromState();
    }

    private async Task AddProfileAsync()
    {
        if (!CanAddProfile || !int.TryParse(NewProfileMinutes, out var minutes))
        {
            return;
        }

        var now = DateTimeOffset.UtcNow;
        var profile = new FocusProfile(
            Guid.NewGuid().ToString("N"),
            NewProfileName.Trim(),
            minutes,
            5,
            15,
            false,
            now,
            now);
        _store.CurrentState.Profiles.Add(profile);
        _store.CurrentState.ActiveProfileId = profile.Id;
        await _store.SaveAsync();
        NewProfileName = string.Empty;
        RefreshFromState();
        StatusMessage = "Профиль сохранён.";
    }

    private async Task SelectProfileAsync(FocusProfile? profile)
    {
        if (profile is null)
        {
            return;
        }

        _store.CurrentState.ActiveProfileId = profile.Id;
        await _store.SaveAsync();
        RefreshFromState();
        StatusMessage = $"Выбран профиль «{profile.Name}».";
    }

    private void OpenDataFolder()
    {
        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = "explorer.exe",
                Arguments = $"\"{_store.DataDirectory}\"",
                UseShellExecute = true
            });
        }
        catch
        {
            StatusMessage = "Не удалось открыть папку данных.";
        }
    }

    private async Task RestoreBackupAsync()
    {
        var confirmation = System.Windows.MessageBox.Show(
            "Текущее состояние будет сохранено рядом с данными, а последняя резервная копия станет активной. Продолжить?",
            "Восстановить резервную копию",
            System.Windows.MessageBoxButton.YesNo,
            System.Windows.MessageBoxImage.Warning);
        if (confirmation != System.Windows.MessageBoxResult.Yes)
        {
            return;
        }

        try
        {
            await _store.RestoreBackupAsync();
            RefreshFromState();
            StatusMessage = "Последняя резервная копия восстановлена.";
        }
        catch (Exception exception) when (exception is IOException or InvalidDataException or FileNotFoundException)
        {
            StatusMessage = "Резервную копию не удалось восстановить.";
        }
    }

    private async Task SavePreferencesAsync()
    {
        try
        {
            await _store.SaveAsync();
        }
        catch (IOException)
        {
            StatusMessage = "Настройки не удалось сохранить.";
        }
    }
}
