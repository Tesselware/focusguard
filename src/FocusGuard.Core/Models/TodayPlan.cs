using System.Text.Json.Serialization;

namespace Tesselware.FocusGuard.Core.Models;

public sealed record TodayPlan(
    DateOnly Date,
    int GoalMinutes,
    int CompletedMinutes,
    string? Note,
    IReadOnlyList<FocusBlock> Blocks,
    IReadOnlyList<ReminderItem> Reminders);

public sealed record FocusBlock(
    string Id,
    string Title,
    string Start,
    int DurationMinutes,
    string Status)
{
    [JsonIgnore]
    public bool IsCompleted => string.Equals(Status, "completed", StringComparison.OrdinalIgnoreCase);

    [JsonIgnore]
    public string StatusLabel => IsCompleted ? "Завершено" : "Запланировано";
}

public sealed record ReminderItem(
    string Id,
    string Title,
    string Time,
    string Kind,
    bool IsEnabled = true,
    string? Note = null)
{
    [JsonIgnore]
    public string KindLabel => string.Equals(Kind, "daily", StringComparison.OrdinalIgnoreCase)
        ? "Каждый день"
        : "Одноразовое";
}
