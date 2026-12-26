using System.Text.Json;
using Tesselware.FocusGuard.Core.Models;

namespace Tesselware.FocusGuard.Core.Services;

public sealed class LocalPlanReader
{
    private static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true
    };

    private readonly string _baseDirectory;

    public LocalPlanReader(string baseDirectory)
    {
        _baseDirectory = baseDirectory ?? throw new ArgumentNullException(nameof(baseDirectory));
    }

    public string PlanPath => Path.Combine(_baseDirectory, "Data", "today.json");

    public async Task<TodayPlan> LoadTodayAsync(CancellationToken cancellationToken = default)
    {
        if (!File.Exists(PlanPath))
        {
            throw new FileNotFoundException(
                "Локальный план на сегодня не найден.",
                PlanPath);
        }

        await using var stream = new FileStream(
            PlanPath,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read,
            bufferSize: 4096,
            options: FileOptions.Asynchronous | FileOptions.SequentialScan);

        var plan = await JsonSerializer.DeserializeAsync<TodayPlan>(
            stream,
            SerializerOptions,
            cancellationToken);

        if (plan is null)
        {
            throw new InvalidDataException("Файл локального плана пуст.");
        }

        Validate(plan);
        return plan;
    }

    private static void Validate(TodayPlan plan)
    {
        if (plan.GoalMinutes <= 0)
        {
            throw new InvalidDataException("Цель фокуса должна быть больше нуля.");
        }

        if (plan.CompletedMinutes < 0 || plan.CompletedMinutes > plan.GoalMinutes)
        {
            throw new InvalidDataException("Выполненное время выходит за пределы дневной цели.");
        }

        if (plan.Blocks is null)
        {
            throw new InvalidDataException("В локальном плане отсутствует список блоков.");
        }

        if (plan.Reminders is null)
        {
            throw new InvalidDataException("В локальном плане отсутствует список напоминаний.");
        }
    }
}
