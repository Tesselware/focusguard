using System.Text.Json.Serialization;

namespace Tesselware.FocusGuard.Core.Models;

public sealed class FocusGuardState
{
    public int SchemaVersion { get; set; } = 1;
    public TodayPlan TodayPlan { get; set; } = CreateEmptyPlan();
    public List<ReminderItem> Reminders { get; set; } = new();
    public List<FocusProfile> Profiles { get; set; } = new();
    public string ActiveProfileId { get; set; } = "classic-25";
    public List<FocusHistoryEntry> History { get; set; } = new();
    public FocusSession? ActiveSession { get; set; }
    public FocusGuardSettings Settings { get; set; } = new();

    private static TodayPlan CreateEmptyPlan()
    {
        return new TodayPlan(
            DateOnly.FromDateTime(DateTime.Today),
            240,
            0,
            null,
            Array.Empty<FocusBlock>(),
            Array.Empty<ReminderItem>());
    }
}

public sealed record FocusProfile(
    string Id,
    string Name,
    int FocusMinutes,
    int ShortBreakMinutes,
    int LongBreakMinutes,
    bool IsFavorite,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt)
{
    public static FocusProfile CreateDefault(DateTimeOffset now) => new(
        "classic-25",
        "Классический фокус",
        25,
        5,
        15,
        true,
        now,
        now);
}

public sealed record FocusHistoryEntry(
    Guid SessionId,
    string Title,
    int PlannedDurationMinutes,
    FocusSessionStatus Status,
    DateTimeOffset? StartedAt,
    DateTimeOffset? FinishedAt,
    int ActiveMinutes,
    DateTimeOffset RecordedAt);

public sealed class FocusGuardSettings
{
    public bool HasCompletedOnboarding { get; set; }
    public string Theme { get; set; } = "system";
    public string Language { get; set; } = "ru";
    public bool LaunchAtLogin { get; set; }
    public bool MinimizeToTray { get; set; } = true;
    public bool HotkeysEnabled { get; set; } = true;
    public bool NotificationsEnabled { get; set; } = true;
    public bool ReducedMotion { get; set; }
    public int NotificationLeadMinutes { get; set; } = 1;
}
