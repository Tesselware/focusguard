using System.IO;
using System.Windows.Threading;
using Tesselware.FocusGuard.Core.Models;
using Tesselware.FocusGuard.Core.Persistence;

namespace Tesselware.FocusGuard.ViewModels;

public sealed class FocusPageViewModel : PageViewModel, IDisposable
{
    private readonly Func<DateTimeOffset> _now;
    private readonly FocusGuardStore? _store;
    private readonly DispatcherTimer _timer;
    private FocusSession? _session;
    private Guid? _completionRaisedSessionId;

    private TimeSpan DefaultDuration
    {
        get
        {
            var minutes = _store?.CurrentState.Profiles
                .FirstOrDefault(profile => profile.Id == _store.CurrentState.ActiveProfileId)?.FocusMinutes ?? 25;
            return TimeSpan.FromMinutes(Math.Clamp(minutes, 1, 240));
        }
    }

    public FocusPageViewModel(FocusGuardStore? store = null, Func<DateTimeOffset>? now = null)
        : base("Фокус", "Сессия сосредоточенной работы")
    {
        _store = store;
        _now = now ?? (() => DateTimeOffset.UtcNow);
        _timer = new DispatcherTimer(DispatcherPriority.Background)
        {
            Interval = TimeSpan.FromMilliseconds(250)
        };
        _timer.Tick += OnTimerTick;

        StartCommand = new RelayCommand(_ => StartDefault(), _ => CanStart);
        PauseCommand = new RelayCommand(_ => Pause(), _ => CanPause);
        ResumeCommand = new RelayCommand(_ => Resume(), _ => CanResume);
        FinishCommand = new RelayCommand(_ => Finish(), _ => CanFinish);
    }

    public event EventHandler<FocusSession>? SessionCompleted;

    public RelayCommand StartCommand { get; }
    public RelayCommand PauseCommand { get; }
    public RelayCommand ResumeCommand { get; }
    public RelayCommand FinishCommand { get; }
    public FocusSession? Session => _session;

    public bool CanStart => _session is null || _session.Status is FocusSessionStatus.Completed or FocusSessionStatus.Cancelled;
    public bool CanPause => _session?.Status == FocusSessionStatus.Running;
    public bool CanResume => _session?.Status == FocusSessionStatus.Paused;
    public bool CanFinish => _session?.Status is FocusSessionStatus.Running or FocusSessionStatus.Paused;
    public bool IsActive => _session?.Status is FocusSessionStatus.Running or FocusSessionStatus.Paused;

    public string TaskTitle => _session?.Title ?? "Тихий блок фокуса";

    public string StatusLabel => _session?.Status switch
    {
        FocusSessionStatus.Running => "В фокусе",
        FocusSessionStatus.Paused => "На паузе",
        FocusSessionStatus.Completed => "Сессия завершена",
        FocusSessionStatus.Cancelled => "Сессия отменена",
        FocusSessionStatus.Planned => "Готово к старту",
        _ => "Готов к фокусу"
    };

    public string StatusDescription => _session?.Status switch
    {
        FocusSessionStatus.Running => "Отсчёт идёт по целевому времени и не зависит от частоты обновления окна.",
        FocusSessionStatus.Paused => "Время остановлено. После продолжения пауза будет добавлена к целевому окончанию.",
        FocusSessionStatus.Completed => $"Сессия завершена. Можно начать новый блок на {DefaultDuration.TotalMinutes:0} минут.",
        FocusSessionStatus.Cancelled => $"Сессия отменена. Можно начать новый блок на {DefaultDuration.TotalMinutes:0} минут.",
        _ => "Запустите короткий блок и возвращайтесь к одной задаче за раз."
    };

    public string DurationLabel => _session is null
        ? $"Профиль: {ActiveProfileName} · {DefaultDuration.TotalMinutes:0} минут"
        : $"План: {FormatMinutes(_session.PlannedDuration)}";

    public string TimeLabel => FormatClock(DisplayRemaining);

    public string RemainingLabel => _session?.Status switch
    {
        FocusSessionStatus.Completed => "Сессия завершена",
        FocusSessionStatus.Cancelled => "Сессия отменена",
        FocusSessionStatus.Paused => $"Осталось {FormatClock(DisplayRemaining)}",
        FocusSessionStatus.Running => $"Осталось {FormatClock(DisplayRemaining)}",
        _ => "Готово к запуску"
    };

    public string TargetLabel
    {
        get
        {
            if (_session?.FinishedAt is not null)
            {
                return $"Завершено в {_session.FinishedAt.Value.ToLocalTime():HH:mm}";
            }

            if (_session?.TargetEndAt is not null)
            {
                return $"Целевое окончание {_session.TargetEndAt.Value.ToLocalTime():HH:mm}";
            }

            return "Целевое время появится после старта";
        }
    }

    public double ProgressPercent => _session is null ? 0 : _session.ProgressAt(_now());

    public TimeSpan DisplayRemaining => _session?.RemainingAt(_now()) ?? DefaultDuration;

    public string StartButtonLabel => CanStart ? $"Начать {DefaultDuration.TotalMinutes:0} минут" : "Сессия идёт";
    public string ActiveProfileName => _store?.CurrentState.Profiles.FirstOrDefault(profile => profile.Id == _store.CurrentState.ActiveProfileId)?.Name ?? "Классический фокус";

    public async Task RestoreAsync()
    {
        if (_store is null)
        {
            return;
        }

        _session = _store.CurrentState.ActiveSession?.Advance(_now());
        if (_session?.Status == FocusSessionStatus.Running)
        {
            _timer.Start();
        }

        if (_session?.Status == FocusSessionStatus.Completed)
        {
            Persist();
            RaiseSessionCompleted(_session);
        }

        RefreshProperties();
        await Task.CompletedTask;
    }

    public bool StartFromBlock(FocusBlock block)
    {
        ArgumentNullException.ThrowIfNull(block);
        if (!CanStart || block.IsCompleted || block.DurationMinutes <= 0)
        {
            return false;
        }

        StartSession(block.Title, TimeSpan.FromMinutes(block.DurationMinutes));
        return true;
    }

    public void RefreshFromSettings() => RefreshProperties();

    public void StartDefault()
    {
        if (CanStart)
        {
            StartSession("Тихий блок фокуса", DefaultDuration);
        }
    }

    public void Pause()
    {
        if (_session?.Status != FocusSessionStatus.Running)
        {
            return;
        }

        _session = _session.Pause(_now());
        _timer.Stop();
        Persist();
        RefreshProperties();
    }

    public void Resume()
    {
        if (_session?.Status != FocusSessionStatus.Paused)
        {
            return;
        }

        _session = _session.Resume(_now());
        if (_session.Status == FocusSessionStatus.Running)
        {
            _timer.Start();
        }

        RefreshProperties();
        Persist();
    }

    public void Finish()
    {
        if (_session is null || !CanFinish)
        {
            return;
        }

        _session = _session.Complete(_now());
        _timer.Stop();
        Persist();
        RaiseSessionCompleted(_session);
        RefreshProperties();
    }

    public void Dispose()
    {
        _timer.Stop();
        _timer.Tick -= OnTimerTick;
    }

    private void StartSession(string title, TimeSpan duration)
    {
        _session = FocusSession.Create(title, duration).Start(_now());
        _timer.Start();
        Persist();
        RefreshProperties();
    }

    private void OnTimerTick(object? sender, EventArgs e)
    {
        if (_session is null)
        {
            _timer.Stop();
            return;
        }

        _session = _session.Advance(_now());
        if (_session.Status == FocusSessionStatus.Completed)
        {
            _timer.Stop();
            Persist();
            RaiseSessionCompleted(_session);
        }

        RefreshProperties();
    }

    private void RefreshProperties()
    {
        OnPropertyChanged(nameof(Session));
        OnPropertyChanged(nameof(CanStart));
        OnPropertyChanged(nameof(CanPause));
        OnPropertyChanged(nameof(CanResume));
        OnPropertyChanged(nameof(CanFinish));
        OnPropertyChanged(nameof(IsActive));
        OnPropertyChanged(nameof(TaskTitle));
        OnPropertyChanged(nameof(StatusLabel));
        OnPropertyChanged(nameof(StatusDescription));
        OnPropertyChanged(nameof(DurationLabel));
        OnPropertyChanged(nameof(ActiveProfileName));
        OnPropertyChanged(nameof(TimeLabel));
        OnPropertyChanged(nameof(RemainingLabel));
        OnPropertyChanged(nameof(TargetLabel));
        OnPropertyChanged(nameof(ProgressPercent));
        OnPropertyChanged(nameof(DisplayRemaining));
        OnPropertyChanged(nameof(StartButtonLabel));
        StartCommand.RaiseCanExecuteChanged();
        PauseCommand.RaiseCanExecuteChanged();
        ResumeCommand.RaiseCanExecuteChanged();
        FinishCommand.RaiseCanExecuteChanged();
    }

    private void Persist()
    {
        if (_store is null)
        {
            return;
        }

        _store.CurrentState.ActiveSession = _session?.Status is FocusSessionStatus.Running or FocusSessionStatus.Paused
            ? _session
            : null;
        _ = PersistStoreAsync();
    }

    private async Task PersistStoreAsync()
    {
        try
        {
            await _store!.SaveAsync();
        }
        catch (IOException)
        {
            // Persistence errors must not interrupt a running focus session.
        }
    }

    private void RaiseSessionCompleted(FocusSession session)
    {
        if (_completionRaisedSessionId == session.Id)
        {
            return;
        }

        _completionRaisedSessionId = session.Id;
        SessionCompleted?.Invoke(this, session);
    }

    private static string FormatClock(TimeSpan value)
    {
        var totalSeconds = Math.Max(0, (int)Math.Ceiling(value.TotalSeconds));
        var hours = totalSeconds / 3600;
        var minutes = (totalSeconds % 3600) / 60;
        var seconds = totalSeconds % 60;
        return hours > 0 ? $"{hours:00}:{minutes:00}:{seconds:00}" : $"{minutes:00}:{seconds:00}";
    }

    private static string FormatMinutes(TimeSpan value)
    {
        var minutes = Math.Max(1, (int)Math.Round(value.TotalMinutes));
        return $"{minutes} мин";
    }
}
