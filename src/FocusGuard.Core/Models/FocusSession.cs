namespace Tesselware.FocusGuard.Core.Models;

public enum FocusSessionStatus
{
    Planned,
    Running,
    Paused,
    Completed,
    Cancelled
}

public sealed record FocusSession(
    Guid Id,
    string Title,
    TimeSpan PlannedDuration,
    FocusSessionStatus Status,
    DateTimeOffset? StartedAt,
    DateTimeOffset? TargetEndAt,
    DateTimeOffset? PausedAt,
    TimeSpan AccumulatedPause,
    DateTimeOffset? FinishedAt)
{
    public static FocusSession Create(string title, TimeSpan plannedDuration, Guid? id = null)
    {
        if (string.IsNullOrWhiteSpace(title))
        {
            throw new ArgumentException("Название сессии не может быть пустым.", nameof(title));
        }

        if (plannedDuration <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(plannedDuration), "Длительность сессии должна быть больше нуля.");
        }

        return new FocusSession(
            id ?? Guid.NewGuid(),
            title.Trim(),
            plannedDuration,
            FocusSessionStatus.Planned,
            StartedAt: null,
            TargetEndAt: null,
            PausedAt: null,
            AccumulatedPause: TimeSpan.Zero,
            FinishedAt: null);
    }

    public FocusSession Start(DateTimeOffset now)
    {
        EnsureStatus(FocusSessionStatus.Planned, "Начать можно только запланированную сессию.");

        return this with
        {
            Status = FocusSessionStatus.Running,
            StartedAt = now,
            TargetEndAt = now + PlannedDuration,
            PausedAt = null,
            FinishedAt = null
        };
    }

    public FocusSession Pause(DateTimeOffset now)
    {
        EnsureStatus(FocusSessionStatus.Running, "Поставить на паузу можно только активную сессию.");
        EnsureAfterStart(now);

        if (TargetEndAt is not null && now >= TargetEndAt.Value)
        {
            return Complete(TargetEndAt.Value);
        }

        return this with
        {
            Status = FocusSessionStatus.Paused,
            PausedAt = now
        };
    }

    public FocusSession Resume(DateTimeOffset now)
    {
        EnsureStatus(FocusSessionStatus.Paused, "Продолжить можно только сессию на паузе.");

        if (PausedAt is null || TargetEndAt is null)
        {
            throw new InvalidOperationException("У сессии на паузе отсутствует целевое время.");
        }

        if (now < PausedAt.Value)
        {
            throw new ArgumentException("Время продолжения не может быть раньше начала паузы.", nameof(now));
        }

        var remaining = TargetEndAt.Value - PausedAt.Value;
        if (remaining <= TimeSpan.Zero)
        {
            return Complete(PausedAt.Value);
        }

        return this with
        {
            Status = FocusSessionStatus.Running,
            PausedAt = null,
            AccumulatedPause = AccumulatedPause + (now - PausedAt.Value),
            TargetEndAt = now + remaining
        };
    }

    public FocusSession Complete(DateTimeOffset now)
    {
        if (Status is not (FocusSessionStatus.Running or FocusSessionStatus.Paused))
        {
            throw new InvalidOperationException("Завершить можно только активную сессию или сессию на паузе.");
        }

        EnsureAfterStart(now);
        if (Status == FocusSessionStatus.Paused && PausedAt is not null && now < PausedAt.Value)
        {
            throw new ArgumentException("Время завершения не может быть раньше начала паузы.", nameof(now));
        }

        return this with
        {
            Status = FocusSessionStatus.Completed,
            FinishedAt = now,
            PausedAt = null
        };
    }

    public FocusSession Cancel(DateTimeOffset now)
    {
        if (Status is FocusSessionStatus.Completed or FocusSessionStatus.Cancelled)
        {
            throw new InvalidOperationException("Завершённую сессию нельзя отменить повторно.");
        }

        if (Status is FocusSessionStatus.Running or FocusSessionStatus.Paused)
        {
            EnsureAfterStart(now);
        }

        return this with
        {
            Status = FocusSessionStatus.Cancelled,
            FinishedAt = now,
            PausedAt = null
        };
    }

    public FocusSession Advance(DateTimeOffset now)
    {
        if (Status != FocusSessionStatus.Running || TargetEndAt is null || now < TargetEndAt.Value)
        {
            return this;
        }

        return Complete(TargetEndAt.Value);
    }

    public TimeSpan RemainingAt(DateTimeOffset now)
    {
        return Status switch
        {
            FocusSessionStatus.Planned => PlannedDuration,
            FocusSessionStatus.Running => RemainingUntil(TargetEndAt, now),
            FocusSessionStatus.Paused => RemainingUntilPause(TargetEndAt, PausedAt),
            FocusSessionStatus.Completed => TimeSpan.Zero,
            FocusSessionStatus.Cancelled => TimeSpan.Zero,
            _ => TimeSpan.Zero
        };
    }

    public TimeSpan ElapsedAt(DateTimeOffset now)
    {
        var elapsed = PlannedDuration - RemainingAt(now);
        return elapsed < TimeSpan.Zero ? TimeSpan.Zero : elapsed;
    }

    public double ProgressAt(DateTimeOffset now)
    {
        if (Status == FocusSessionStatus.Completed)
        {
            return 100;
        }

        if (Status == FocusSessionStatus.Cancelled || PlannedDuration <= TimeSpan.Zero)
        {
            return 0;
        }

        var ratio = ElapsedAt(now).TotalMilliseconds / PlannedDuration.TotalMilliseconds;
        return Math.Clamp(ratio * 100, 0, 100);
    }

    private void EnsureStatus(FocusSessionStatus expected, string message)
    {
        if (Status != expected)
        {
            throw new InvalidOperationException(message);
        }
    }

    private void EnsureAfterStart(DateTimeOffset now)
    {
        if (StartedAt is not null && now < StartedAt.Value)
        {
            throw new ArgumentException("Время перехода не может быть раньше начала сессии.", nameof(now));
        }
    }

    private static TimeSpan RemainingUntil(DateTimeOffset? targetEndAt, DateTimeOffset now)
    {
        if (targetEndAt is null)
        {
            throw new InvalidOperationException("У активной сессии отсутствует целевое время.");
        }

        var remaining = targetEndAt.Value - now;
        return remaining < TimeSpan.Zero ? TimeSpan.Zero : remaining;
    }

    private static TimeSpan RemainingUntilPause(DateTimeOffset? targetEndAt, DateTimeOffset? pausedAt)
    {
        if (targetEndAt is null || pausedAt is null)
        {
            throw new InvalidOperationException("У сессии на паузе отсутствует время паузы.");
        }

        var remaining = targetEndAt.Value - pausedAt.Value;
        return remaining < TimeSpan.Zero ? TimeSpan.Zero : remaining;
    }
}

