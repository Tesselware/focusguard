using System.Windows;
using Tesselware.FocusGuard.ViewModels;

namespace Tesselware.FocusGuard;

public partial class MainWindow : Window
{
    private WindowsIntegrationService? _windowsIntegration;

    public MainWindow()
    {
        InitializeComponent();
        DataContext = new MainViewModel();
        SourceInitialized += OnSourceInitialized;
        StateChanged += OnStateChanged;
        Loaded += OnLoaded;
        Closed += OnClosed;
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        Loaded -= OnLoaded;
        if (DataContext is MainViewModel viewModel)
        {
            await viewModel.InitializeAsync();
            _windowsIntegration?.RefreshHotkeys();
        }
    }

    private void OnClosed(object? sender, EventArgs e)
    {
        _windowsIntegration?.Dispose();
        if (DataContext is MainViewModel viewModel)
        {
            viewModel.Dispose();
        }
    }

    private void OnSourceInitialized(object? sender, EventArgs e)
    {
        if (DataContext is MainViewModel viewModel)
        {
            _windowsIntegration = new WindowsIntegrationService(this, viewModel);
            _windowsIntegration.Initialize();
        }
    }

    private void OnStateChanged(object? sender, EventArgs e)
    {
        _windowsIntegration?.HandleWindowStateChanged();
    }
}
