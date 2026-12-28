using System.Text.Json;
using System.Text.Json.Serialization;
using Tesselware.FocusGuard.Core.Models;

namespace Tesselware.FocusGuard.Core.Persistence;

public sealed class FocusGuardStore
{
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly string _seedPath;
    private readonly JsonSerializerOptions _jsonOptions = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) }
    };

    public FocusGuardStore(string? seedPath = null, string? dataDirectory = null)
    {
        _seedPath = seedPath ?? Path.Combine(AppContext.BaseDirectory, "Data", "today.json");
        DataDirectory = dataDirectory
            ?? Environment.GetEnvironmentVariable("FOCUSGUARD_DATA_DIRECTORY")
            ?? Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Tesselware",
                "FocusGuard");
        StatePath = Path.Combine(DataDirectory, "focusguard-state.json");
        BackupPath = Path.Combine(DataDirectory, "focusguard-state.backup.json");
    }

    public string DataDirectory { get; }
    public string StatePath { get; }
    public string BackupPath { get; }
    public FocusGuardState CurrentState { get; private set; } = new();
    public bool HasBackup => File.Exists(BackupPath);

    public async Task<FocusGuardState> InitializeAsync(CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            if (File.Exists(StatePath))
            {
                try
                {
                    CurrentState = await ReadStateAsync(StatePath, cancellationToken);
                    Normalize(CurrentState);
                    return CurrentState;
                }
                catch (JsonException)
                {
                    return await RecoverFromCorruptStateAsync(cancellationToken);
                }
                catch (InvalidDataException)
                {
                    return await RecoverFromCorruptStateAsync(cancellationToken);
                }
            }

            var seed = await ReadSeedAsync(cancellationToken);
            CurrentState = FocusGuardStateFactory.FromSeed(seed);
            await SaveCoreAsync(cancellationToken);
            return CurrentState;
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task SaveAsync(CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            Normalize(CurrentState);
            await SaveCoreAsync(cancellationToken);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task RestoreBackupAsync(CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            if (!File.Exists(BackupPath))
            {
                throw new FileNotFoundException("Резервная копия состояния не найдена.", BackupPath);
            }

            if (File.Exists(StatePath))
            {
                File.Copy(StatePath, StatePath + ".before-restore", overwrite: true);
            }

            File.Copy(BackupPath, StatePath, overwrite: true);
            CurrentState = await ReadStateAsync(StatePath, cancellationToken);
            Normalize(CurrentState);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task ResetToSeedAsync(CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            var seed = await ReadSeedAsync(cancellationToken);
            CurrentState = FocusGuardStateFactory.FromSeed(seed);
            await SaveCoreAsync(cancellationToken);
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task SaveCoreAsync(CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(DataDirectory);
        var temporaryPath = StatePath + ".tmp";
        var json = JsonSerializer.Serialize(CurrentState, _jsonOptions);
        await File.WriteAllTextAsync(temporaryPath, json, cancellationToken);

        if (File.Exists(StatePath))
        {
            File.Copy(StatePath, BackupPath, overwrite: true);
            File.Replace(temporaryPath, StatePath, null, ignoreMetadataErrors: true);
        }
        else
        {
            File.Move(temporaryPath, StatePath);
        }
    }

    private async Task<FocusGuardState> ReadStateAsync(string path, CancellationToken cancellationToken)
    {
        await using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 4096, FileOptions.Asynchronous | FileOptions.SequentialScan);
        var state = await JsonSerializer.DeserializeAsync<FocusGuardState>(stream, _jsonOptions, cancellationToken);
        return state ?? throw new InvalidDataException("Файл состояния FocusGuard пуст.");
    }

    private async Task<FocusGuardState> RecoverFromCorruptStateAsync(CancellationToken cancellationToken)
    {
        var corruptPath = StatePath + ".corrupt-" + DateTimeOffset.UtcNow.ToString("yyyyMMddHHmmss");
        File.Move(StatePath, corruptPath, overwrite: true);
        if (File.Exists(BackupPath))
        {
            CurrentState = await ReadStateAsync(BackupPath, cancellationToken);
            Normalize(CurrentState);
            await SaveCoreAsync(cancellationToken);
            return CurrentState;
        }

        var seed = await ReadSeedAsync(cancellationToken);
        CurrentState = FocusGuardStateFactory.FromSeed(seed);
        await SaveCoreAsync(cancellationToken);
        return CurrentState;
    }

    private async Task<TodayPlan> ReadSeedAsync(CancellationToken cancellationToken)
    {
        if (!File.Exists(_seedPath))
        {
            return new TodayPlan(
                DateOnly.FromDateTime(DateTime.Today),
                240,
                0,
                "Создайте первый блок фокуса.",
                Array.Empty<FocusBlock>(),
                Array.Empty<ReminderItem>());
        }

        await using var stream = new FileStream(_seedPath, FileMode.Open, FileAccess.Read, FileShare.Read, 4096, FileOptions.Asynchronous | FileOptions.SequentialScan);
        var seed = await JsonSerializer.DeserializeAsync<TodayPlan>(stream, _jsonOptions, cancellationToken);
        return seed ?? throw new InvalidDataException("Файл начального плана пуст.");
    }

    private static void Normalize(FocusGuardState state)
    {
        state.SchemaVersion = Math.Max(1, state.SchemaVersion);
        state.Reminders ??= new List<ReminderItem>();
        state.Profiles ??= new List<FocusProfile>();
        state.History ??= new List<FocusHistoryEntry>();
        state.Settings ??= new FocusGuardSettings();
        if (state.Profiles.Count == 0)
        {
            state.Profiles.Add(FocusProfile.CreateDefault(DateTimeOffset.UtcNow));
        }

        if (string.IsNullOrWhiteSpace(state.ActiveProfileId) || state.Profiles.All(profile => profile.Id != state.ActiveProfileId))
        {
            state.ActiveProfileId = state.Profiles[0].Id;
        }

        if (state.TodayPlan is null)
        {
            state.TodayPlan = new TodayPlan(
                DateOnly.FromDateTime(DateTime.Today),
                240,
                0,
                null,
                Array.Empty<FocusBlock>(),
                Array.Empty<ReminderItem>());
        }
    }
}

public static class FocusGuardStateFactory
{
    public static FocusGuardState FromSeed(TodayPlan seed)
    {
        var now = DateTimeOffset.UtcNow;
        return new FocusGuardState
        {
            SchemaVersion = 1,
            TodayPlan = seed,
            Reminders = seed.Reminders.ToList(),
            Profiles = new List<FocusProfile> { FocusProfile.CreateDefault(now) },
            ActiveProfileId = "classic-25",
            History = new List<FocusHistoryEntry>(),
            ActiveSession = null,
            Settings = new FocusGuardSettings()
        };
    }
}
