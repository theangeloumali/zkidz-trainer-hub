using Hub.Core;

namespace Trainers.Gladius;

/// <summary>Warhammer 40,000: Gladius, single-player only: your faction's stockpiles and units, plus the game's Debug Panel.</summary>
public sealed class GladiusTrainer : ITrainer
{
    internal const string ProcessName = "Gladius";
    const string WaitingForGladius = "Start Gladius and a single-player game.";
    static readonly TimeSpan AttachInterval = TimeSpan.FromSeconds(1), RescanInterval = TimeSpan.FromSeconds(5), NoteDuration = TimeSpan.FromSeconds(8);

    readonly Func<IGameMemory?> attach;
    readonly Func<int, IReadOnlyList<NetworkEndpoint>?> endpoints;
    readonly Action toggleDebugPanel;
    readonly Func<DateTime> now;
    readonly string configPath;
    readonly Func<bool> isElevated;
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
    string? easyStartNote;
    DateTime nextAttach, nextIdentify, nextScan, easyStartNoteUntil;

    public GladiusTrainer() : this(() => GameMemory.TryAttach(ProcessName), NetworkEndpoints.List, DebugPanel.Toggle, () => DateTime.UtcNow, EasyStart.DefaultConfigPath, () => Environment.IsPrivilegedProcess) { }

    internal GladiusTrainer(Func<IGameMemory?> attach, Func<int, IReadOnlyList<NetworkEndpoint>?> endpoints, Action toggleDebugPanel, Func<DateTime> now, string configPath, Func<bool> isElevated)
    {
        this.attach = attach;
        this.endpoints = endpoints;
        this.toggleDebugPanel = toggleDebugPanel;
        this.now = now;
        this.configPath = configPath;
        this.isElevated = isElevated;
    }

    public string GameId => "gladius";
    public bool NeedsElevation => false;

    public IReadOnlyList<CheatDefinition> Definitions { get; } =
    [
        new ActionCheat("OpenDebugPanel", "Debug Panel", "The game's own editor (Ctrl+D): add units, buildings, upgrades and resources, finish actions, lift the fog of war. Achievements stay on while the hub is running; Ctrl+D without the hub still turns them off.", "In-game editor", "Open / Close"),
        new ToggleCheat("InfiniteResources", "Infinite resources", "Each resource your faction uses, research included, is refilled to the amount when it falls under half. The resource bar shows it after the next change.", "Economy", false),
        new SliderCheat("ResourceAmount", "Amount", "What Infinite resources refills to and Give adds.", "Economy", 1000, 1_000_000, 1000, 100_000, ""),
        new ActionCheat("GiveResources", "Give resources now", "Adds the amount once to every resource your faction uses.", "Economy", "Give"),
        new ToggleCheat("GodMode", "God mode", "Your units heal back to their best health since this was turned on, after every attack. One attack big enough to wipe out a full-health unit still kills it.", "Army", false),
        new ToggleCheat("UnlimitedMovement", "Unlimited movement", "Your units' movement refills to its best since this was turned on, so they can move again.", "Army", false),
        new ToggleCheat("UnlimitedActions", "Unlimited actions", "Your units' actions refill to their best since this was turned on, so they can attack again.", "Army", false),
        new ToggleCheat("MaxMorale", "Max morale", "Your units' morale never drops below its best so far.", "Army", false),
        .. EasyStart.Presets.Select(preset => new ActionCheat(preset.Key, preset.Value.Title, preset.Value.Description, EasyStartGroup, "Set")),
        new ActionCheat("Rescan", "Rescan now", "Finds the game again, e.g. right after loading a save.", "Trainer", "Rescan"),
    ];

    // "Easy Start" upper-cased renders as EASYSTART: the header font kerns Y into the space
    const string EasyStartGroup = "Next new game (set while Gladius is closed)";

    public TrainerStatus Tick(CheatValues values)
    {
        string? preset = EasyStart.Presets.Keys.FirstOrDefault(values.TakeRequest);
        // look for the process now, so a Gladius that just started is not written over
        if (preset is not null) nextAttach = default;
        var status = TickGame(values);
        if (preset is not null)
        {
            // memory is null only when attach found no Gladius process; an elevated write to Documents could follow a planted link
            easyStartNote = isElevated() ? EasyStart.NotAsAdministrator : memory is null ? EasyStart.Apply(configPath, preset) : EasyStart.CloseGladiusFirst;
            easyStartNoteUntil = now() + NoteDuration;
        }
        return easyStartNote is not null && now() < easyStartNoteUntil ? status with { Activity = easyStartNote } : status;
    }

    TrainerStatus TickGame(CheatValues values)
    {
        bool openDebugPanel = values.TakeRequest("OpenDebugPanel"), rescan = values.TakeRequest("Rescan"), give = values.TakeRequest("GiveResources");
        if (memory is null || !memory.IsAlive)
        {
            Restore();
            // listing every process is not free, so a closed Gladius is looked for once a second
            if (now() < nextAttach) return new(TrainerState.Waiting, WaitingForGladius);
            nextAttach = now() + AttachInterval;
            memory = attach();
            if (memory is null) return new(TrainerState.Waiting, WaitingForGladius);
        }
        if (Refusal() is { } refusal) return new(TrainerState.Error, refusal);

        if (!ShowsPeHeader(memory))
            return new(TrainerState.Error, "Gladius's memory can't be read. If Gladius runs as administrator, start the hub as administrator too.");
        // a Gladius still starting can show an unreadable build header, so identify again each second
        if (game is null && now() >= nextIdentify)
        {
            nextIdentify = now() + AttachInterval;
            var build = GladiusBuild.Identify(memory);
            game = build is null ? null : new GladiusGame(memory, build);
        }
        if (game is null)
            return new(TrainerState.Error, $"This Gladius version isn't supported. The trainer reads version {GladiusBuild.SupportedVersions}.");
        game.KeepAchievementsOn();
        if (openDebugPanel) toggleDebugPanel();

        if (rescan || (!game.HasWorld && now() >= nextScan))
        {
            nextScan = now() + RescanInterval;
            ClearUnitHolds();
            game.FindWorld();
            // a scan takes long enough for a lobby to open meanwhile
            if (Refusal() is { } afterScan) return new(TrainerState.Error, afterScan);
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

    // Access denied reads as zeros (or throws on MainModule), which must not look like an unknown version.
    static bool ShowsPeHeader(IGameMemory memory)
    {
        try { return memory.Read(memory.ModuleBase, 2) is [(byte)'M', (byte)'Z']; }
        catch (Exception error) when (error is System.ComponentModel.Win32Exception or InvalidOperationException) { return false; }
    }

    // Checked every tick. Multiplayer sockets latch until Gladius restarts; an unreadable socket table refuses only that tick.
    string? Refusal()
    {
        var sockets = endpoints(memory!.ProcessId);
        string? reason = refusal ?? SinglePlayerGuard.RefusalReason(sockets);
        if (refusal is null && reason is not null && sockets is not null) refusal = reason += " Restart Gladius to use the trainer again.";
        if (reason is not null)
        {
            ClearUnitHolds();
            game?.RestoreAchievementsCheck();
        }
        return reason;
    }

    public void Restore()
    {
        ClearUnitHolds();
        if (memory?.IsAlive == true) game?.RestoreAchievementsCheck();
        memory?.Close();
        memory = null;
        game = null;
        refusal = null;
        nextIdentify = nextScan = default;
    }

    void ClearUnitHolds()
    {
        foreach (var (_, hold) in unitHolds) hold.Clear();
    }
}
