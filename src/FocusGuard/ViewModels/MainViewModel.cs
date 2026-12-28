using System.IO;
using System.Collections.ObjectModel;
using System.Windows.Input;
using Tesselware.FocusGuard.Core.Models;
using Tesselware.FocusGuard.Core.Persistence;
using Tesselware.FocusGuard.Core.Services;

namespace Tesselware.FocusGuard.ViewModels;

public sealed class MainViewModel : ObservableObject, IDisposable
{
    private readonly FocusGuardStore _store;
    private readonly TodayPageViewModel _todayPage;
    private readonly FocusPageViewModel _focusPage;
    private readonly RemindersPageViewModel _remindersPage;
    private readonly HistoryPageViewModel _historyPage;
    private readonly SettingsPageViewModel _settingsPage;
    private readonly Dictionary<string, PageViewModel> _pages;
    private PageViewModel _currentPage;
    private bool _isDarkTheme;
    private bool _isOnboardingVisible;

    public MainViewModel()
    {
        _store = new FocusGuardStore();
        _focusPage = new FocusPageViewModel(_store);
        _focusPage.SessionCompleted += OnSessionCompleted;
        _todayPage = new TodayPageViewModel(
            new LocalPlanReader(AppContext.BaseDirectory),
            StartFocusFromToday,
            () => _focusPage.CanStart,
            () => Task.FromResult(_store.CurrentState.TodayPlan),
            _store);
        _remindersPage = new RemindersPageViewModel(_store);
        _historyPage = new HistoryPageViewModel(_store);
        _settingsPage = new SettingsPageViewModel(() => IsDarkTheme, ToggleTheme, _store);
        _pages = new Dictionary<string, PageViewModel>(StringComparer.OrdinalIgnoreCase)
        {
            ["today"] = _todayPage,
            ["focus"] = _focusPage,
            ["reminders"] = _remindersPage,
            ["history"] = _historyPage,
            ["settings"] = _settingsPage
        };

        NavigationItems = new ObservableCollection<NavigationItem>
        {
            new("today", "Сегодня", "\uE80F"),
            new("focus", "Фокус", "\uE916"),
            new("reminders", "Напоминания", "\uE7F4"),
            new("history", "История", "\uE81C"),
            new("settings", "Настройки", "\uE713")
        };
        NavigationItems[0].IsSelected = true;

        _currentPage = _todayPage;
        NavigateCommand = new RelayCommand(Navigate);
        RefreshCommand = new AsyncRelayCommand(RefreshCurrentAsync);
        ToggleThemeCommand = new RelayCommand(_ => ToggleTheme());
        CompleteOnboardingCommand = new AsyncRelayCommand(CompleteOnboardingAsync);
    }

    public FocusGuardStore Store => _store;
    public FocusPageViewModel FocusPage => _focusPage;
    public ObservableCollection<NavigationItem> NavigationItems { get; }
    public ICommand NavigateCommand { get; }
    public AsyncRelayCommand RefreshCommand { get; }
    public ICommand ToggleThemeCommand { get; }
    public AsyncRelayCommand CompleteOnboardingCommand { get; }

    public PageViewModel CurrentPage
    {
        get => _currentPage;
        private set
        {
            if (SetProperty(ref _currentPage, value))
            {
                OnPropertyChanged(nameof(PageTitle));
                OnPropertyChanged(nameof(PageSubtitle));
                OnPropertyChanged(nameof(ShowRefresh));
            }
        }
    }

    public string PageTitle => CurrentPage.Title;
    public string PageSubtitle => CurrentPage.Subtitle;
    public bool ShowRefresh => CurrentPage is TodayPageViewModel or RemindersPageViewModel or HistoryPageViewModel;
    public bool IsMinimizeToTray => _store.CurrentState.Settings.MinimizeToTray;
    public string DataDirectoryLabel => _store.DataDirectory;

    public bool IsOnboardingVisible
    {
        get => _isOnboardingVisible;
        private set => SetProperty(ref _isOnboardingVisible, value);
    }

    public bool IsDarkTheme
    {
        get => _isDarkTheme;
        private set
        {
            if (SetProperty(ref _isDarkTheme, value))
            {
                OnPropertyChanged(nameof(ThemeLabel));
            }
        }
    }

    public string ThemeLabel => IsDarkTheme ? "Светлая тема" : "Тёмная тема";

    public async Task InitializeAsync()
    {
        await _store.InitializeAsync();
        ApplyStoredTheme();
        _todayPage.ApplyPlan(_store.CurrentState.TodayPlan);
        await _focusPage.RestoreAsync();
        await _remindersPage.LoadAsync();
        await _historyPage.LoadAsync();
        _settingsPage.RefreshFromState();
        IsOnboardingVisible = !_store.CurrentState.Settings.HasCompletedOnboarding;
    }

    public void ToggleFocusFromHotkey()
    {
        SelectPage("focus");
        if (_focusPage.CanStart)
        {
            _focusPage.StartDefault();
        }
        else if (_focusPage.CanPause)
        {
            _focusPage.Pause();
        }
        else if (_focusPage.CanResume)
        {
            _focusPage.Resume();
        }
    }

    public void CompleteFocusFromTray() => _focusPage.Finish();

    private void Navigate(object? parameter)
    {
        if (parameter is NavigationItem item)
        {
            SelectPage(item.Key);
        }
    }

    private void SelectPage(string key, PageViewModel? knownPage = null)
    {
        if (!_pages.TryGetValue(key, out var page))
        {
            return;
        }

        foreach (var navigationItem in NavigationItems)
        {
            navigationItem.IsSelected = string.Equals(navigationItem.Key, key, StringComparison.OrdinalIgnoreCase);
        }

        if (string.Equals(key, "focus", StringComparison.OrdinalIgnoreCase))
        {
            _focusPage.RefreshFromSettings();
        }

        CurrentPage = knownPage ?? page;
    }

    private Task RefreshCurrentAsync()
    {
        return CurrentPage switch
        {
            TodayPageViewModel => RefreshTodayAsync(),
            RemindersPageViewModel remindersPage => remindersPage.LoadAsync(),
            HistoryPageViewModel historyPage => historyPage.LoadAsync(),
            _ => Task.CompletedTask
        };
    }

    private Task RefreshTodayAsync()
    {
        _todayPage.ApplyPlan(_store.CurrentState.TodayPlan);
        return Task.CompletedTask;
    }

    private void ToggleTheme()
    {
        ThemeManager.Toggle();
        IsDarkTheme = ThemeManager.IsDark;
        _store.CurrentState.Settings.Theme = IsDarkTheme ? "dark" : "light";
        _ = SaveStoreAsync();
        _settingsPage.RefreshFromState();
    }

    private void ApplyStoredTheme()
    {
        var isDark = string.Equals(_store.CurrentState.Settings.Theme, "dark", StringComparison.OrdinalIgnoreCase);
        ThemeManager.Apply(isDark);
        IsDarkTheme = isDark;
    }

    private void StartFocusFromToday(FocusBlock block)
    {
        if (_focusPage.StartFromBlock(block))
        {
            SelectPage("focus", _focusPage);
        }
    }

    private void OnSessionCompleted(object? sender, FocusSession session)
    {
        var finishedAt = session.FinishedAt ?? DateTimeOffset.UtcNow;
        var activeMinutes = Math.Max(1, (int)Math.Round(session.ElapsedAt(finishedAt).TotalMinutes));
        if (!_store.CurrentState.History.Any(entry => entry.SessionId == session.Id))
        {
            _store.CurrentState.History.Add(new FocusHistoryEntry(
                session.Id,
                session.Title,
                (int)Math.Round(session.PlannedDuration.TotalMinutes),
                session.Status,
                session.StartedAt,
                session.FinishedAt,
                activeMinutes,
                DateTimeOffset.UtcNow));
        }

        var matchingBlock = _store.CurrentState.TodayPlan.Blocks
            .FirstOrDefault(block => !block.IsCompleted && string.Equals(block.Title, session.Title, StringComparison.OrdinalIgnoreCase));
        var updatedBlocks = matchingBlock is null
            ? _store.CurrentState.TodayPlan.Blocks
            : _store.CurrentState.TodayPlan.Blocks
                .Select(block => block.Id == matchingBlock.Id ? block with { Status = "completed" } : block)
                .ToList();
        var updatedCompleted = Math.Min(
            _store.CurrentState.TodayPlan.GoalMinutes,
            _store.CurrentState.TodayPlan.CompletedMinutes + activeMinutes);
        _store.CurrentState.TodayPlan = _store.CurrentState.TodayPlan with
        {
            CompletedMinutes = updatedCompleted,
            Blocks = updatedBlocks
        };
        _todayPage.ApplyPlan(_store.CurrentState.TodayPlan);
        _ = SaveStoreAsync();
        _ = _historyPage.LoadAsync();
    }

    private async Task SaveStoreAsync()
    {
        try
        {
            await _store.SaveAsync();
        }
        catch (IOException)
        {
            // UI remains usable while an error is surfaced by the next explicit refresh.
        }
    }

    private async Task CompleteOnboardingAsync()
    {
        _store.CurrentState.Settings.HasCompletedOnboarding = true;
        await SaveStoreAsync();
        IsOnboardingVisible = false;
    }

    public void Dispose()
    {
        _focusPage.SessionCompleted -= OnSessionCompleted;
        _focusPage.Dispose();
    }
}
