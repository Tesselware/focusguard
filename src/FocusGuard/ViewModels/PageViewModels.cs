using System.IO;
using System.Globalization;
using System.Text.Json;
using Tesselware.FocusGuard.Core.Models;
using Tesselware.FocusGuard.Core.Persistence;
using Tesselware.FocusGuard.Core.Services;

namespace Tesselware.FocusGuard.ViewModels;

public abstract class PageViewModel : ObservableObject
{
    protected PageViewModel(string title, string subtitle)
    {
        Title = title;
        Subtitle = subtitle;
    }

    public string Title { get; }
    public string Subtitle { get; }
}

public sealed class TodayPageViewModel : PageViewModel
{
    private readonly LocalPlanReader _reader;
    private readonly Func<Task<TodayPlan>>? _planLoader;
    private readonly Action<FocusBlock>? _startFocusAction;
    private readonly Func<bool>? _canStartFocus;
    private readonly FocusGuardStore? _store;
    private readonly CultureInfo _culture = CultureInfo.GetCultureInfo("ru-RU");
    private TodayPlan? _plan;
    private bool _isBusy;
    private string? _errorMessage;
    private string _newBlockTitle = string.Empty;
    private string _newBlockStart = "16:00";
    private string _newBlockMinutes = "25";

    public TodayPageViewModel(
        LocalPlanReader reader,
        Action<FocusBlock>? startFocusAction = null,
        Func<bool>? canStartFocus = null,
        Func<Task<TodayPlan>>? planLoader = null,
        FocusGuardStore? store = null)
        : base("Сегодня", "План фокуса и ближайшие напоминания")
    {
        _reader = reader;
        _planLoader = planLoader;
        _startFocusAction = startFocusAction;
        _canStartFocus = canStartFocus;
        _store = store;
        Blocks = new List<FocusBlock>();
        Reminders = new List<ReminderItem>();
        LoadCommand = new AsyncRelayCommand(LoadAsync, () => !IsBusy);
        StartFocusCommand = new RelayCommand(_ => StartNextFocus(), _ => CanStartFocus);
        AddBlockCommand = new AsyncRelayCommand(AddBlockAsync, () => CanAddBlock);
    }

    public IReadOnlyList<FocusBlock> Blocks { get; private set; }
    public IReadOnlyList<ReminderItem> Reminders { get; private set; }
    public AsyncRelayCommand LoadCommand { get; }
    public RelayCommand StartFocusCommand { get; }
    public AsyncRelayCommand AddBlockCommand { get; }

    public bool IsBusy
    {
        get => _isBusy;
        private set
        {
            if (SetProperty(ref _isBusy, value))
            {
                LoadCommand.RaiseCanExecuteChanged();
                StartFocusCommand.RaiseCanExecuteChanged();
                OnPropertyChanged(nameof(IsReady));
                OnPropertyChanged(nameof(IsEmpty));
                OnPropertyChanged(nameof(CanStartFocus));
                OnPropertyChanged(nameof(StartFocusLabel));
                OnPropertyChanged(nameof(CanAddBlock));
                AddBlockCommand.RaiseCanExecuteChanged();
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
                OnPropertyChanged(nameof(CanStartFocus));
                OnPropertyChanged(nameof(StartFocusLabel));
                OnPropertyChanged(nameof(CanAddBlock));
                AddBlockCommand.RaiseCanExecuteChanged();
            }
        }
    }

    public bool HasError => !string.IsNullOrWhiteSpace(ErrorMessage);
    public bool IsReady => !IsBusy && !HasError && _plan is not null;
    public bool IsEmpty => IsReady && Blocks.Count == 0;
    public bool CanStartFocus => IsReady && Blocks.Any(block => !block.IsCompleted) && (_canStartFocus?.Invoke() ?? true);
    public string StartFocusLabel => CanStartFocus ? "Начать следующий блок" : "Нет доступных блоков";
    public bool CanAddBlock => _store is not null
        && !IsBusy
        && !string.IsNullOrWhiteSpace(NewBlockTitle)
        && TimeOnly.TryParse(NewBlockStart, out _)
        && int.TryParse(NewBlockMinutes, out var minutes)
        && minutes is >= 1 and <= 240;

    public string NewBlockTitle
    {
        get => _newBlockTitle;
        set
        {
            if (SetProperty(ref _newBlockTitle, value))
            {
                OnPropertyChanged(nameof(CanAddBlock));
                AddBlockCommand.RaiseCanExecuteChanged();
            }
        }
    }

    public string NewBlockStart
    {
        get => _newBlockStart;
        set
        {
            if (SetProperty(ref _newBlockStart, value))
            {
                OnPropertyChanged(nameof(CanAddBlock));
                AddBlockCommand.RaiseCanExecuteChanged();
            }
        }
    }

    public string NewBlockMinutes
    {
        get => _newBlockMinutes;
        set
        {
            if (SetProperty(ref _newBlockMinutes, value))
            {
                OnPropertyChanged(nameof(CanAddBlock));
                AddBlockCommand.RaiseCanExecuteChanged();
            }
        }
    }

    public void ApplyPlan(TodayPlan plan)
    {
        ArgumentNullException.ThrowIfNull(plan);
        _plan = plan;
        Blocks = plan.Blocks;
        Reminders = plan.Reminders;
        ErrorMessage = null;
        OnPropertyChanged(nameof(Blocks));
        OnPropertyChanged(nameof(Reminders));
        OnPropertyChanged(nameof(DateLabel));
        OnPropertyChanged(nameof(ProgressLabel));
        OnPropertyChanged(nameof(RemainingLabel));
        OnPropertyChanged(nameof(ProgressPercent));
        OnPropertyChanged(nameof(Note));
        OnPropertyChanged(nameof(IsReady));
        OnPropertyChanged(nameof(IsEmpty));
        OnPropertyChanged(nameof(CanStartFocus));
        OnPropertyChanged(nameof(StartFocusLabel));
        OnPropertyChanged(nameof(CanAddBlock));
        StartFocusCommand.RaiseCanExecuteChanged();
        AddBlockCommand.RaiseCanExecuteChanged();
    }

    public string DateLabel => _plan is null
        ? "Сегодня"
        : Capitalize(_plan.Date.ToDateTime(TimeOnly.MinValue).ToString("dddd, d MMMM", _culture));

    public string ProgressLabel => _plan is null
        ? "—"
        : $"{_plan.CompletedMinutes} из {_plan.GoalMinutes} мин";

    public string RemainingLabel
    {
        get
        {
            if (_plan is null)
            {
                return "План загружается";
            }

            var remaining = Math.Max(0, _plan.GoalMinutes - _plan.CompletedMinutes);
            return remaining == 0 ? "Цель выполнена" : $"Осталось {remaining} мин до цели";
        }
    }

    public double ProgressPercent => _plan is null
        ? 0
        : Math.Min(100, Math.Round((double)_plan.CompletedMinutes / _plan.GoalMinutes * 100, 1));

    public string Note => _plan?.Note ?? "Локальный план появится после загрузки.";

    public async Task LoadAsync()
    {
        if (IsBusy)
        {
            return;
        }

        IsBusy = true;
        ErrorMessage = null;
        OnPropertyChanged(nameof(DateLabel));
        OnPropertyChanged(nameof(ProgressLabel));
        OnPropertyChanged(nameof(RemainingLabel));
        OnPropertyChanged(nameof(ProgressPercent));
        OnPropertyChanged(nameof(Note));

        try
        {
            var plan = _planLoader is null
                ? await _reader.LoadTodayAsync()
                : await _planLoader();
            ApplyPlan(plan);
        }
        catch (FileNotFoundException)
        {
            _plan = null;
            Blocks = Array.Empty<FocusBlock>();
            Reminders = Array.Empty<ReminderItem>();
            ErrorMessage = "Локальный план не найден. Проверьте, что файл Data/today.json находится рядом с приложением.";
        }
        catch (JsonException)
        {
            _plan = null;
            Blocks = Array.Empty<FocusBlock>();
            Reminders = Array.Empty<ReminderItem>();
            ErrorMessage = "Локальный план содержит ошибку формата. Исправьте JSON и загрузите данные снова.";
        }
        catch (InvalidDataException ex)
        {
            _plan = null;
            Blocks = Array.Empty<FocusBlock>();
            Reminders = Array.Empty<ReminderItem>();
            ErrorMessage = ex.Message;
        }
        catch (Exception)
        {
            _plan = null;
            Blocks = Array.Empty<FocusBlock>();
            Reminders = Array.Empty<ReminderItem>();
            ErrorMessage = "Не удалось прочитать локальный план. Попробуйте загрузить данные снова.";
        }
        finally
        {
            IsBusy = false;
            OnPropertyChanged(nameof(Blocks));
            OnPropertyChanged(nameof(Reminders));
            OnPropertyChanged(nameof(DateLabel));
            OnPropertyChanged(nameof(ProgressLabel));
            OnPropertyChanged(nameof(RemainingLabel));
            OnPropertyChanged(nameof(ProgressPercent));
            OnPropertyChanged(nameof(Note));
            OnPropertyChanged(nameof(IsReady));
            OnPropertyChanged(nameof(IsEmpty));
            OnPropertyChanged(nameof(CanStartFocus));
            OnPropertyChanged(nameof(StartFocusLabel));
            OnPropertyChanged(nameof(CanAddBlock));
            StartFocusCommand.RaiseCanExecuteChanged();
            AddBlockCommand.RaiseCanExecuteChanged();
        }
    }

    private async Task AddBlockAsync()
    {
        if (_store is null || _plan is null || !CanAddBlock || !TimeOnly.TryParse(NewBlockStart, out _) || !int.TryParse(NewBlockMinutes, out var minutes))
        {
            return;
        }

        try
        {
            var block = new FocusBlock(
                Guid.NewGuid().ToString("N"),
                NewBlockTitle.Trim(),
                NewBlockStart.Trim(),
                minutes,
                "scheduled");
            var blocks = _store.CurrentState.TodayPlan.Blocks.ToList();
            blocks.Add(block);
            _store.CurrentState.TodayPlan = _store.CurrentState.TodayPlan with { Blocks = blocks };
            await _store.SaveAsync();
            NewBlockTitle = string.Empty;
            ApplyPlan(_store.CurrentState.TodayPlan);
        }
        catch (IOException)
        {
            ErrorMessage = "Не удалось сохранить блок. Проверьте доступ к локальным данным.";
        }
    }

    private void StartNextFocus()
    {
        var nextBlock = Blocks.FirstOrDefault(block => !block.IsCompleted);
        if (nextBlock is not null && CanStartFocus)
        {
            _startFocusAction?.Invoke(nextBlock);
        }
    }

    private static string Capitalize(string value)
    {
        return string.IsNullOrWhiteSpace(value)
            ? value
            : char.ToUpper(value[0], CultureInfo.GetCultureInfo("ru-RU")) + value[1..];
    }
}

