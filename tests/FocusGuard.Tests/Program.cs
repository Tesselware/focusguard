using System.Text;
using Tesselware.FocusGuard.Core.Models;
using Tesselware.FocusGuard.Core.Persistence;
using Tesselware.FocusGuard.Core.Services;

namespace Tesselware.FocusGuard.Tests;

internal static class Program
{
    private static async Task<int> Main()
    {
        var tests = new (string Name, Func<Task> Run)[]
        {
            ("читает локальный план", ReadsLocalPlanAsync),
            ("отклоняет отсутствующий файл", RejectsMissingFileAsync),
            ("отклоняет некорректную цель", RejectsInvalidGoalAsync),
            ("запускает сессию по целевому времени", StartsAgainstTargetTimeAsync),
            ("замораживает остаток на паузе", FreezesRemainingDuringPauseAsync),
            ("сдвигает цель после продолжения", MovesTargetAfterResumeAsync),
            ("завершает сессию при достижении цели", CompletesAtTargetTimeAsync),
            ("запрещает недопустимые переходы", RejectsInvalidTransitionsAsync),
            ("создаёт локальное состояние и профиль", CreatesPersistentStateAsync),
            ("создаёт резервную копию и восстанавливает её", RestoresBackupAsync),
            ("сохраняет активную сессию", PersistsActiveSessionAsync),
            ("восстанавливает состояние после повреждённого файла", RecoversCorruptStateAsync)
        };

        var failures = 0;
        foreach (var test in tests)
        {
            try
            {
                await test.Run();
                Console.WriteLine($"PASS  {test.Name}");
            }
            catch (Exception exception)
            {
                failures++;
                Console.WriteLine($"FAIL  {test.Name}: {exception.Message}");
            }
        }

        Console.WriteLine();
        Console.WriteLine($"Результат: {tests.Length - failures}/{tests.Length} тестов прошло.");
        return failures == 0 ? 0 : 1;
    }

    private static async Task ReadsLocalPlanAsync()
    {
        using var fixture = new PlanFixture("""
        {
          "date": "2026-12-26",
          "goalMinutes": 120,
          "completedMinutes": 40,
          "note": "Тестовый план",
          "blocks": [{ "id": "one", "title": "Проверка", "start": "09:00", "durationMinutes": 40, "status": "completed" }],
          "reminders": [{ "id": "rem-1", "title": "Пауза", "time": "10:00", "kind": "once" }]
        }
        """);

        var plan = await new LocalPlanReader(fixture.Root).LoadTodayAsync();

        Assert.Equal(120, plan.GoalMinutes);
        Assert.Equal(40, plan.CompletedMinutes);
        Assert.Equal("Проверка", plan.Blocks[0].Title);
        Assert.True(plan.Blocks[0].IsCompleted);
        Assert.Equal("Пауза", plan.Reminders[0].Title);
    }

    private static async Task RejectsMissingFileAsync()
    {
        var root = Path.Combine(Path.GetTempPath(), "focusguard-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            await Assert.ThrowsAsync<FileNotFoundException>(() => new LocalPlanReader(root).LoadTodayAsync());
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    private static async Task RejectsInvalidGoalAsync()
    {
        using var fixture = new PlanFixture("""
        {
          "date": "2026-12-26",
          "goalMinutes": 0,
          "completedMinutes": 0,
          "blocks": [],
          "reminders": []
        }
        """);

        await Assert.ThrowsAsync<InvalidDataException>(() => new LocalPlanReader(fixture.Root).LoadTodayAsync());
    }

    private static Task StartsAgainstTargetTimeAsync()
    {
        var start = Utc(2026, 12, 26, 9, 0);
        var session = FocusSession.Create("Собрать план", TimeSpan.FromMinutes(25)).Start(start);

        Assert.Equal(FocusSessionStatus.Running, session.Status);
        Assert.Equal(start, session.StartedAt);
        Assert.Equal(start.AddMinutes(25), session.TargetEndAt);
        Assert.Equal(TimeSpan.FromMinutes(20), session.RemainingAt(start.AddMinutes(5)));
        Assert.Equal(20d, Math.Round(session.ProgressAt(start.AddMinutes(5)), 0));
        return Task.CompletedTask;
    }

    private static Task FreezesRemainingDuringPauseAsync()
    {
        var start = Utc(2026, 12, 26, 9, 0);
        var session = FocusSession.Create("Собрать план", TimeSpan.FromMinutes(25))
            .Start(start)
            .Pause(start.AddMinutes(5));

        Assert.Equal(FocusSessionStatus.Paused, session.Status);
        Assert.Equal(TimeSpan.FromMinutes(20), session.RemainingAt(start.AddMinutes(30)));
        return Task.CompletedTask;
    }

    private static Task MovesTargetAfterResumeAsync()
    {
        var start = Utc(2026, 12, 26, 9, 0);
        var resumed = FocusSession.Create("Собрать план", TimeSpan.FromMinutes(25))
            .Start(start)
            .Pause(start.AddMinutes(5))
            .Resume(start.AddMinutes(15));

        Assert.Equal(FocusSessionStatus.Running, resumed.Status);
        Assert.Equal(TimeSpan.FromMinutes(10), resumed.AccumulatedPause);
        Assert.Equal(start.AddMinutes(35), resumed.TargetEndAt);
        Assert.Equal(TimeSpan.FromMinutes(20), resumed.RemainingAt(start.AddMinutes(15)));
        return Task.CompletedTask;
    }

    private static Task CompletesAtTargetTimeAsync()
    {
        var start = Utc(2026, 12, 26, 9, 0);
        var running = FocusSession.Create("Собрать план", TimeSpan.FromMinutes(25)).Start(start);
        var completed = running.Advance(start.AddMinutes(26));

        Assert.Equal(FocusSessionStatus.Completed, completed.Status);
        Assert.Equal(start.AddMinutes(25), completed.FinishedAt);
        Assert.Equal(TimeSpan.Zero, completed.RemainingAt(start.AddMinutes(40)));
        Assert.Equal(100d, completed.ProgressAt(start.AddMinutes(40)));
        return Task.CompletedTask;
    }

    private static Task RejectsInvalidTransitionsAsync()
    {
        var start = Utc(2026, 12, 26, 9, 0);
        var planned = FocusSession.Create("Собрать план", TimeSpan.FromMinutes(25));

        Assert.Throws<InvalidOperationException>(() => planned.Pause(start));
        Assert.Throws<InvalidOperationException>(() => planned.Resume(start));

        var completed = planned.Start(start).Complete(start.AddMinutes(2));
        Assert.Throws<InvalidOperationException>(() => completed.Start(start.AddMinutes(3)));
        Assert.Throws<InvalidOperationException>(() => completed.Complete(start.AddMinutes(3)));
        return Task.CompletedTask;
    }

    private static async Task CreatesPersistentStateAsync()
    {
        using var fixture = new PlanFixture("""
        {
          "date": "2026-12-26",
          "goalMinutes": 120,
          "completedMinutes": 10,
          "blocks": [],
          "reminders": [{ "id": "rem-1", "title": "Пауза", "time": "10:00", "kind": "once" }]
        }
        """);
        var store = CreateStore(fixture);

        await store.InitializeAsync();

        Assert.Equal(1, store.CurrentState.Profiles.Count);
        Assert.Equal(1, store.CurrentState.Reminders.Count);
        Assert.True(!store.CurrentState.Settings.HasCompletedOnboarding);
        Assert.True(File.Exists(store.StatePath));
    }

    private static async Task RestoresBackupAsync()
    {
        using var fixture = new PlanFixture("""
        {
          "date": "2026-12-26",
          "goalMinutes": 120,
          "completedMinutes": 10,
          "blocks": [],
          "reminders": []
        }
        """);
        var store = CreateStore(fixture);
        await store.InitializeAsync();
        store.CurrentState.Settings.Theme = "dark";
        await store.SaveAsync();
        store.CurrentState.Settings.Theme = "light";
        await store.SaveAsync();

        Assert.True(store.HasBackup);
        await store.RestoreBackupAsync();

        Assert.Equal("dark", store.CurrentState.Settings.Theme);
    }

    private static async Task PersistsActiveSessionAsync()
    {
        using var fixture = new PlanFixture("""
        {
          "date": "2026-12-26",
          "goalMinutes": 120,
          "completedMinutes": 10,
          "blocks": [],
          "reminders": []
        }
        """);
        var store = CreateStore(fixture);
        await store.InitializeAsync();
        var started = FocusSession.Create("Сессия", TimeSpan.FromMinutes(25))
            .Start(Utc(2026, 12, 26, 9, 0));
        store.CurrentState.ActiveSession = started;
        await store.SaveAsync();

        var restoredStore = CreateStore(fixture);
        await restoredStore.InitializeAsync();

        Assert.Equal(FocusSessionStatus.Running, restoredStore.CurrentState.ActiveSession?.Status);
        Assert.Equal(started.TargetEndAt, restoredStore.CurrentState.ActiveSession?.TargetEndAt);
    }

    private static async Task RecoversCorruptStateAsync()
    {
        using var fixture = new PlanFixture("""
        {
          "date": "2026-12-26",
          "goalMinutes": 120,
          "completedMinutes": 10,
          "blocks": [],
          "reminders": []
        }
        """);
        var store = CreateStore(fixture);
        await store.InitializeAsync();
        store.CurrentState.Settings.Theme = "dark";
        await store.SaveAsync();
        store.CurrentState.Settings.Theme = "light";
        await store.SaveAsync();
        File.WriteAllText(store.StatePath, "{ broken json");

        var recovered = CreateStore(fixture);
        await recovered.InitializeAsync();

        Assert.Equal("dark", recovered.CurrentState.Settings.Theme);
        Assert.True(Directory.GetFiles(Path.Combine(fixture.Root, "state"), "focusguard-state.json.corrupt-*").Length == 1);
    }

    private static FocusGuardStore CreateStore(PlanFixture fixture)
    {
        return new FocusGuardStore(
            Path.Combine(fixture.Root, "Data", "today.json"),
            Path.Combine(fixture.Root, "state"));
    }

    private static DateTimeOffset Utc(int year, int month, int day, int hour, int minute)
    {
        return new DateTimeOffset(year, month, day, hour, minute, 0, TimeSpan.Zero);
    }

    private sealed class PlanFixture : IDisposable
    {
        public PlanFixture(string json)
        {
            Root = Path.Combine(Path.GetTempPath(), "focusguard-tests", Guid.NewGuid().ToString("N"));
            var dataDirectory = Path.Combine(Root, "Data");
            Directory.CreateDirectory(dataDirectory);
            File.WriteAllText(Path.Combine(dataDirectory, "today.json"), json, Encoding.UTF8);
        }

        public string Root { get; }

        public void Dispose()
        {
            if (Directory.Exists(Root))
            {
                Directory.Delete(Root, recursive: true);
            }
        }
    }

    private static class Assert
    {
        public static void Throws<TException>(Action action)
            where TException : Exception
        {
            try
            {
                action();
            }
            catch (TException)
            {
                return;
            }

            throw new InvalidOperationException($"Ожидалось исключение {typeof(TException).Name}.");
        }

        public static void True(bool value)
        {
            if (!value)
            {
                throw new InvalidOperationException("Ожидалось true.");
            }
        }

        public static void Equal<T>(T expected, T actual)
        {
            if (!EqualityComparer<T>.Default.Equals(expected, actual))
            {
                throw new InvalidOperationException($"Ожидалось {expected}, получено {actual}.");
            }
        }

        public static async Task<TException> ThrowsAsync<TException>(Func<Task> action)
            where TException : Exception
        {
            try
            {
                await action();
            }
            catch (TException exception)
            {
                return exception;
            }

            throw new InvalidOperationException($"Ожидалось исключение {typeof(TException).Name}.");
        }
    }
}

