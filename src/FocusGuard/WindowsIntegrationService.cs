using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using Tesselware.FocusGuard.Core.Models;
using Tesselware.FocusGuard.ViewModels;
using Forms = System.Windows.Forms;

namespace Tesselware.FocusGuard;

public sealed class WindowsIntegrationService : IDisposable
{
    private const int WmHotKey = 0x0312;
    private const int HotKeyId = 0xF061;
    private const uint ModAlt = 0x0001;
    private const uint ModControl = 0x0002;
    private const uint VirtualKeyF = 0x46;

    private readonly MainWindow _window;
    private readonly MainViewModel _viewModel;
    private readonly DispatcherTimer _reminderTimer;
    private readonly HashSet<string> _firedReminderKeys = new(StringComparer.Ordinal);
    private Forms.NotifyIcon? _trayIcon;
    private Forms.ToolStripMenuItem? _focusMenuItem;
    private HwndSource? _source;
    private bool _hotKeyRegistered;
    private bool _disposed;

    public WindowsIntegrationService(MainWindow window, MainViewModel viewModel)
    {
        _window = window;
        _viewModel = viewModel;
        _reminderTimer = new DispatcherTimer(DispatcherPriority.Background)
        {
            Interval = TimeSpan.FromSeconds(30)
        };
        _reminderTimer.Tick += OnReminderTimerTick;
    }

    public void Initialize()
    {
        if (_disposed)
        {
            return;
        }

        var handle = new WindowInteropHelper(_window).Handle;
        _source = HwndSource.FromHwnd(handle);
        _source?.AddHook(WindowMessageHook);
        RegisterHotKey(handle);
        CreateTrayIcon();
        _viewModel.FocusPage.SessionCompleted += OnSessionCompleted;
        _reminderTimer.Start();
    }

    public void ShowWindow()
    {
        _window.Show();
        if (_window.WindowState == WindowState.Minimized)
        {
            _window.WindowState = WindowState.Normal;
        }

        _window.Activate();
        _window.Focus();
    }

    public void RefreshHotkeys()
    {
        var handle = new WindowInteropHelper(_window).Handle;
        if (_hotKeyRegistered)
        {
            UnregisterHotKey(handle, HotKeyId);
            _hotKeyRegistered = false;
        }

        RegisterHotKey(handle);
    }

    public void HandleWindowStateChanged()
    {
        if (_window.WindowState == WindowState.Minimized && _viewModel.IsMinimizeToTray)
        {
            _window.Hide();
            _trayIcon?.ShowBalloonTip(1800, "FocusGuard", "Приложение продолжает работать в tray.", Forms.ToolTipIcon.Info);
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _reminderTimer.Stop();
        _reminderTimer.Tick -= OnReminderTimerTick;
        _viewModel.FocusPage.SessionCompleted -= OnSessionCompleted;
        if (_source is not null)
        {
            _source.RemoveHook(WindowMessageHook);
        }

        if (_hotKeyRegistered)
        {
            UnregisterHotKey(new WindowInteropHelper(_window).Handle, HotKeyId);
            _hotKeyRegistered = false;
        }

        if (_trayIcon is not null)
        {
            _trayIcon.Visible = false;
            _trayIcon.Dispose();
            _trayIcon = null;
        }
    }

    private void CreateTrayIcon()
    {
        _trayIcon = new Forms.NotifyIcon
        {
            Icon = System.Drawing.SystemIcons.Application,
            Visible = true,
            Text = "FocusGuard"
        };
        _trayIcon.DoubleClick += (_, _) => ShowWindow();

        var menu = new Forms.ContextMenuStrip();
        menu.Items.Add("Открыть FocusGuard", null, (_, _) => ShowWindow());
        _focusMenuItem = new Forms.ToolStripMenuItem("Старт или пауза");
        _focusMenuItem.Click += (_, _) => _viewModel.ToggleFocusFromHotkey();
        menu.Items.Add(_focusMenuItem);
        menu.Items.Add("Завершить фокус", null, (_, _) => _viewModel.CompleteFocusFromTray());
        menu.Items.Add(new Forms.ToolStripSeparator());
        menu.Items.Add("Выйти", null, (_, _) =>
        {
            _window.Dispatcher.Invoke(() => _window.Close());
        });
        _trayIcon.ContextMenuStrip = menu;
    }

    private void RegisterHotKey(IntPtr handle)
    {
        if (!_viewModel.Store.CurrentState.Settings.HotkeysEnabled)
        {
            return;
        }

        _hotKeyRegistered = RegisterHotKey(handle, HotKeyId, ModControl | ModAlt, VirtualKeyF);
    }

    private IntPtr WindowMessageHook(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (message == WmHotKey && wParam.ToInt32() == HotKeyId && _viewModel.Store.CurrentState.Settings.HotkeysEnabled)
        {
            _viewModel.ToggleFocusFromHotkey();
            handled = true;
        }

        return IntPtr.Zero;
    }

    private void OnSessionCompleted(object? sender, FocusSession session)
    {
        if (!_viewModel.Store.CurrentState.Settings.NotificationsEnabled)
        {
            return;
        }

        _trayIcon?.ShowBalloonTip(
            5000,
            "Фокус завершён",
            $"{session.Title}\nМожно сделать короткую паузу.",
            Forms.ToolTipIcon.Info);
    }

    private void OnReminderTimerTick(object? sender, EventArgs e)
    {
        if (!_viewModel.Store.CurrentState.Settings.NotificationsEnabled)
        {
            return;
        }

        var now = DateTime.Now;
        foreach (var reminder in _viewModel.Store.CurrentState.Reminders.Where(item => item.IsEnabled))
        {
            if (!TimeOnly.TryParse(reminder.Time, out var time) || time.Hour != now.Hour || time.Minute != now.Minute)
            {
                continue;
            }

            var key = $"{now:yyyy-MM-dd}:{reminder.Id}:{reminder.Time}";
            if (!_firedReminderKeys.Add(key))
            {
                continue;
            }

            _trayIcon?.ShowBalloonTip(4500, "Напоминание", reminder.Title, Forms.ToolTipIcon.Info);
        }

        if (_firedReminderKeys.Count > 200)
        {
            _firedReminderKeys.Clear();
        }
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool UnregisterHotKey(IntPtr hWnd, int id);
}
