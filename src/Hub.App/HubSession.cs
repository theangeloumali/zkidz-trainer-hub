using System.Collections.Concurrent;
using System.Net.Http;
using Hub.Core;
using Hub.Core.Mods;
using Trainers.CoH3;
using Trainers.Dow4;
using Trainers.Gladius;
using Trainers.Rotr;

namespace Hub.App;

/// <summary>What the window shows, without WPF: each trainer with its saved values and worker, plus the mods.</summary>
public sealed class HubSession
{
    readonly Settings settings;
    readonly Dictionary<string, CheatValues> values = [];
    readonly ConcurrentDictionary<string, TrainerStatus> statuses = new();
    readonly List<TrainerWorker> workers = [];
    readonly Timer saveSoon;

    public HubSession(IReadOnlyList<ITrainer> trainers, Settings settings, ReleaseClient releases, ModService mods, SteamLibrary? steam, bool isElevated)
    {
        Trainers = trainers;
        this.settings = settings;
        Releases = releases;
        Mods = mods;
        Steam = steam;
        IsElevated = isElevated;
        saveSoon = new Timer(_ => settings.Save());
        foreach (var trainer in trainers)
            values[trainer.GameId] = CheatValues.FromDefaults(trainer.Definitions, definition => settings.Recall(trainer.GameId, definition.Id));
    }

    /// <summary>One Steam lookup and one HTTP client, shared by the trainers' pages, the mods and the update check.</summary>
    public static HubSession CreateDefault()
    {
        var steam = SteamLibrary.Detect();
        var releases = new ReleaseClient(new HttpClient());
        bool elevated = Elevation.IsProcessElevated();
        return new([new Dow4Trainer(), new Coh3Trainer(), new RotrHubTrainer(), new GladiusTrainer()], new Settings(Settings.DefaultPath),
            releases, ModService.CreateDefault(releases, steam, elevated), steam, elevated);
    }

    public IReadOnlyList<ITrainer> Trainers { get; }
    public ReleaseClient Releases { get; }
    public IReadOnlyList<string> ModGames { get; } = ModCatalog.All.Select(mod => mod.GameId).Distinct().ToList();
    public ModService Mods { get; }
    public SteamLibrary? Steam { get; }
    public bool IsElevated { get; }

    /// <summary>Raised on a worker thread with the game id whose status changed.</summary>
    public event Action<string>? StatusChanged;

    public bool ElevationMissing(ITrainer trainer) => trainer.NeedsElevation && !IsElevated;
    public ITrainer? TrainerFor(string gameId) => Trainers.FirstOrDefault(trainer => trainer.GameId == gameId);
    public TrainerStatus? Status(string gameId) => statuses.TryGetValue(gameId, out var status) ? status : null;
    public double Value(string gameId, string cheatId) => values[gameId].Value(cheatId);
    public bool IsOn(string gameId, string cheatId) => values[gameId].IsOn(cheatId);
    public void Request(string gameId, string cheatId) => values[gameId].Request(cheatId);

    public void SetValue(string gameId, string cheatId, double value)
    {
        values[gameId].Set(cheatId, value);
        settings.Remember(gameId, cheatId, value);
        saveSoon.Change(TimeSpan.FromMilliseconds(500), Timeout.InfiniteTimeSpan); // one write after the slider settles
    }

    /// <summary>A trainer that needs administrator is not started without it: it could not reach its game anyway.</summary>
    public void Start()
    {
        foreach (var trainer in Trainers.Where(trainer => !ElevationMissing(trainer)))
        {
            var worker = new TrainerWorker(trainer, values[trainer.GameId]);
            worker.StatusChanged += status =>
            {
                if (statuses.TryGetValue(trainer.GameId, out var previous) && previous == status) return;
                statuses[trainer.GameId] = status;
                StatusChanged?.Invoke(trainer.GameId);
            };
            workers.Add(worker);
            worker.Start();
        }
    }

    /// <summary>Puts every game back to normal; trainers restore in parallel so closing stays quick.</summary>
    public void Shutdown()
    {
        Parallel.ForEach(workers, worker => worker.StopAndRestore());
        workers.Clear();
        saveSoon.Dispose();
        settings.Save();
    }
}
