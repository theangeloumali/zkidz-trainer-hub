using Hub.Core;

namespace Trainers.Gladius;

/// <summary>Warhammer 40,000: Gladius, single-player only: your faction's stockpiles and units, plus the game's Debug Panel.</summary>
public sealed class GladiusTrainer : ITrainer
{
    internal const string ProcessName = "Gladius";
    static readonly TimeSpan GuardInterval = TimeSpan.FromSeconds(2), RescanInterval = TimeSpan.FromSeconds(5);

    readonly Func<IGameMemory?> attach;
    readonly Func<int, IReadOnlyList<NetworkEndpoint>?> endpoints;
    readonly Action toggleDebugPanel;
    readonly Func<DateTime> now;
    readonly (string Id, StatHold Hold)[] unitHolds =
    [
        ("GodMode", new(GladiusGame.UnitHitpoints)),
        ("UnlimitedMovement", new(GladiusGame.UnitMovement)),
        ("UnlimitedActions", new(GladiusGame.UnitActionPoints)),
        ("MaxMorale", new(GladiusGame.UnitMorale)),
    ];
    IGameMemory? memory;
    GladiusGame? game;
    string? refusal;
    DateTime nextGuardCheck, nextScan;

    public GladiusTrainer() : this(() => GameMemory.TryAttach(ProcessName), NetworkEndpoints.List, DebugPanel.Toggle, () => DateTime.UtcNow) { }

    internal GladiusTrainer(Func<IGameMemory?> attach, Func<int, IReadOnlyList<NetworkEndpoint>?> endpoints, Action toggleDebugPanel, Func<DateTime> now)
    {
        this.attach = attach;
        this.endpoints = endpoints;
        this.toggleDebugPanel = toggleDebugPanel;
        this.now = now;
    }

    public string GameId => "gladius";
    public bool NeedsElevation => false;

    public IReadOnlyList<CheatDefinition> Definitions { get; } =
    [
        new ActionCheat("OpenDebugPanel", "Debug Panel", "The game's own editor (Ctrl+D): add units, buildings, upgrades and resources, finish actions, lift the fog of war. Turns achievements off for that game.", "In-game editor", "Open / Close"),
        new ToggleCheat("InfiniteResources", "Infinite resources", "Each resource your faction uses, research included, is refilled to the amount when it falls under half. The resource bar shows it after the next change.", "Economy", false),
        new SliderCheat("ResourceAmount", "Amount", "What Infinite resources refills to and Give adds.", "Economy", 1000, 1_000_000, 1000, 100_000, ""),
        new ActionCheat("GiveResources", "Give resources now", "Adds the amount once to every resource your faction uses.", "Economy", "Give"),
        new ToggleCheat("GodMode", "God mode", "Your units heal back to full after every attack. One attack big enough to wipe out a full-health unit still kills it.", "Army", false),
        new ToggleCheat("UnlimitedMovement", "Unlimited movement", "Your units can always move again.", "Army", false),
        new ToggleCheat("UnlimitedActions", "Unlimited actions", "Your units can attack again right after attacking.", "Army", false),
        new ToggleCheat("MaxMorale", "Max morale", "Your units' morale never drops below its best so far.", "Army", false),
        new ActionCheat("Rescan", "Rescan now", "Finds the game again, e.g. right after loading a save.", "Trainer", "Rescan"),
    ];

    public TrainerStatus Tick(CheatValues values)
    {
        if (values.TakeRequest("OpenDebugPanel")) toggleDebugPanel();
        bool rescan = values.TakeRequest("Rescan"), give = values.TakeRequest("GiveResources");
        if (memory is null || !memory.IsAlive)
        {
            Restore();
            memory = attach();
            if (memory is null) return new(TrainerState.Waiting, "Start Gladius and a single-player game.");
            var build = GladiusBuild.Identify(memory);
            game = build is null ? null : new GladiusGame(memory, build);
        }
        if (game is null)
            return new(TrainerState.Error, $"This Gladius version isn't supported. The trainer reads version {GladiusBuild.SupportedVersions}.");

        if (now() >= nextGuardCheck)
        {
            refusal = SinglePlayerGuard.RefusalReason(endpoints(memory.ProcessId));
            nextGuardCheck = now() + GuardInterval;
        }
        if (refusal is not null)
        {
            ClearUnitHolds();
            return new(TrainerState.Error, refusal);
        }

        if (rescan || (!game.HasWorld && now() >= nextScan))
        {
            nextScan = now() + RescanInterval;
            ClearUnitHolds();
            game.FindWorld();
        }
        if (!game.HasWorld) return new(TrainerState.Waiting, "Start or load a single-player game.");

        double amount = values.Value("ResourceAmount");
        if (values.IsOn("InfiniteResources")) game.TopUpResources(amount);
        if (give) game.AddResources(amount);
        var units = game.YourUnits();
        foreach (var (id, hold) in unitHolds)
            if (values.IsOn(id)) hold.Apply(memory, units);
            else hold.Clear();
        return new(TrainerState.Active, "In a single-player game. Only your faction is changed; the AI plays by the normal rules.", $"Your units: {units.Count}");
    }

    public void Restore()
    {
        ClearUnitHolds();
        memory?.Close();
        memory = null;
        game = null;
        refusal = null;
        nextGuardCheck = nextScan = default;
    }

    void ClearUnitHolds()
    {
        foreach (var (_, hold) in unitHolds) hold.Clear();
    }
}
