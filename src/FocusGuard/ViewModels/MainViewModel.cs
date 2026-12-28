using System.Collections.ObjectModel;
using System.Windows.Input;
using Tesselware.FocusGuard.Core.Services;

namespace Tesselware.FocusGuard.ViewModels;

public sealed class MainViewModel : ObservableObject, IDisposable
{
    private readonly TodayPageViewModel _todayPage;
    private readonly FocusPageViewModel _focusPage;
    private readonly RemindersPageViewModel _remindersPage;
    private readonly SettingsPageViewModel _settingsPage;
    private readonly Dictionary<string, PageViewModel> _pages;
    private PageViewModel _currentPage;
    private bool _isDarkTheme;

    public MainViewModel()
    {
        _focusPage = new FocusPageViewModel();
        _todayPage = new TodayPageViewModel(
            new LocalPlanReader(AppContext.BaseDirectory),
            StartFocusFromToday,
            () => _focusPage.CanStart);
        _remindersPage = new RemindersPageViewModel(new LocalPlanReader(AppContext.BaseDirectory));
        _settingsPage = new SettingsPageViewModel(() => IsDarkTheme, ToggleTheme);
        _pages = new Dictionary<string, PageViewModel>(StringComparer.OrdinalIgnoreCase)
        {
            ["today"] = _todayPage,
            ["focus"] = _focusPage,
            ["reminders"] = _remindersPage,
            ["settings"] = _settingsPage
        };

        NavigationItems = new ObservableCollection<NavigationItem>
        {
            new("today", "Сегодня", "\uE80F"),
            new("focus", "Фокус", "\uE916"),
            new("reminders", "Напоминания", "\uE7F4"),
            new("settings", "Настройки", "\uE713")
        };
        NavigationItems[0].IsSelected = true;

        _currentPage = _todayPage;
        NavigateCommand = new RelayCommand(Navigate);
        RefreshCommand = new AsyncRelayCommand(RefreshCurrentAsync);
        ToggleThemeCommand = new RelayCommand(_ => ToggleTheme());
    }

    public ObservableCollection<NavigationItem> NavigationItems { get; }
    public ICommand NavigateCommand { get; }
    public AsyncRelayCommand RefreshCommand { get; }
    public ICommand ToggleThemeCommand { get; }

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
    public bool ShowRefresh => CurrentPage is TodayPageViewModel or RemindersPageViewModel;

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
        await _focusPage.RestoreAsync();
        await _todayPage.LoadAsync();
        await _remindersPage.LoadAsync();
    }

    private void Navigate(object? parameter)
    {
        if (parameter is not NavigationItem item || !_pages.TryGetValue(item.Key, out var page))
        {
            return;
        }

        SelectPage(item.Key, page);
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

        CurrentPage = knownPage ?? page;
    }

    private Task RefreshCurrentAsync()
    {
        return CurrentPage switch
        {
            TodayPageViewModel todayPage => todayPage.LoadAsync(),
            RemindersPageViewModel remindersPage => remindersPage.LoadAsync(),
            _ => Task.CompletedTask
        };
    }

    private void ToggleTheme()
    {
        ThemeManager.Toggle();
        IsDarkTheme = ThemeManager.IsDark;
        _settingsPage.RefreshTheme();
    }

    private void StartFocusFromToday(Tesselware.FocusGuard.Core.Models.FocusBlock block)
    {
        if (_focusPage.StartFromBlock(block))
        {
            SelectPage("focus", _focusPage);
        }
    }

    public void Dispose()
    {
        _focusPage.Dispose();
    }
}
