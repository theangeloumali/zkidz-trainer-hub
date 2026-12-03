using System;
using System.Collections.Generic;
using System.Diagnostics;
using Hub.Core;

namespace Trainers.Dow4;

/// <summary>The attached game: the live process behind CheatEngine, or a fake in tests.</summary>
internal interface IDow4Game
{
    bool IsAlive { get; }
    DateTime LastScan { get; }
    bool MatchLooksEnded { get; }
    void Rescan();
    TickReport Tick(CheatOptions options);
    void Close();
}

/// <summary>Returns null with no error while the game isn't running.</summary>
internal delegate IDow4Game Dow4Attacher(out string error);

/// <summary>Dawn of War IV: the DoW4 Cheats engine behind the hub's trainer contract.</summary>
public sealed class Dow4Trainer : ITrainer
{
    const int RescanSeconds = 90, MinSecondsBetweenAutoRescans = 30;

    const int StandaloneCheckSeconds = 2; // listing every process each 250 ms tick is wasted work
    readonly Func<bool> standaloneRunning;
    readonly Dow4Attacher attach;
    readonly Func<DateTime> now;
    DateTime nextStandaloneCheck;
    bool standaloneOpen;
    IDow4Game game;
    int trained, built, researched, upgraded;

    public Dow4Trainer() : this(StandaloneAppRunning) { }

    public Dow4Trainer(Func<bool> standaloneRunning) : this(standaloneRunning, AttachLive, () => DateTime.Now) { }

    internal Dow4Trainer(Func<bool> standaloneRunning, Dow4Attacher attach, Func<DateTime> now)
    {
        this.standaloneRunning = standaloneRunning;
        this.attach = attach;
        this.now = now;
    }

    public string GameId => "dow4";
    public bool NeedsElevation => false;

    public IReadOnlyList<CheatDefinition> Definitions { get; } =
    [
    // Economy
    new ToggleCheat("InfiniteResources", "Infinite Requisition & Power", "Refills when either drops under half the amount.", "Economy", true),
    new SliderCheat("ResourceAmount", "Amount", "Requisition and Power to refill to.", "Economy", 10000, 500000, 10000, 50000, ""),
    new ToggleCheat("NoUpkeep", "No unit upkeep", "Your army stops draining income.", "Economy", true),
    new ToggleCheat("NoTaxes", "No resource taxes", "Income arrives untaxed.", "Economy", true),
    new ToggleCheat("InfiniteCommandPoints", "Infinite command points", "Stays at 100, so stratagems are always affordable.", "Economy", true),
    new SliderCheat("Income", "Income", "Multiplies what your generators produce. 1× is off.", "Economy", 1, 10, 0.5, 1, "×"),
    // Speed
    new ToggleCheat("InstantTrain", "Instant unit training", "Queued squads and vehicles finish at once.", "Speed", true),
    new ToggleCheat("InstantBuild", "Instant construction", "Buildings complete as soon as they're placed.", "Speed", true),
    new ToggleCheat("InstantResearch", "Instant research", "Research completes immediately.", "Speed", true),
    new ToggleCheat("InstantUpgrades", "Instant upgrades & wargear", "Upgrades and wargear complete immediately.", "Speed", true),
    new ToggleCheat("InstantCooldowns", "Instant ability cooldowns", "Abilities and stratagems are ready again right after use.", "Speed", true),
    new ToggleCheat("InstantReinforcement", "Instant reinforcement", "Squads refill to full strength in about a second.", "Speed", true),
    new ToggleCheat("InstantReserves", "Instant reserves", "Reserve units are ready to deploy at once instead of after up to 45 s.", "Speed", true),
    // Army
    new ToggleCheat("RaisePopulationCap", "Raise population cap", "Field more units than the normal 200.", "Army", true),
    new SliderCheat("PopulationCap", "Cap", "Population cap while raised.", "Army", 200, 2000, 50, 500, ""),
    new ActionCheat("ResetPopulation", "Reset population", "Sets your used population to 0, so the cap stops blocking new units.", "Army", "Reset"),
    new ToggleCheat("GodMode", "God mode", "Your units and buildings take no damage and stay at full health.", "Army", false),
    new ToggleCheat("InstantVeterancy", "Instant veterancy", "Your units rank up to max, with the veterancy bonuses.", "Army", true),
    new SliderCheat("Xp", "XP gained", "Multiplies the experience your units earn. 1× is off.", "Army", 1, 10, 0.5, 1, "×"),
    new SliderCheat("Damage", "Damage dealt", "Multiplies your weapons' damage. 1× is off.", "Army", 1, 10, 0.5, 1, "×"),
    new SliderCheat("Defense", "Defense", "Your units take 1/N damage. 1× is off.", "Army", 1, 10, 0.5, 1, "×"),
    new SliderCheat("Accuracy", "Accuracy", "Your units hit more often. 1× is off.", "Army", 1, 5, 0.25, 1, "×"),
    new SliderCheat("Armor", "Armor", "Multiplies your units' armor. 1× is off.", "Army", 1, 10, 0.5, 1, "×"),
    new SliderCheat("FireRate", "Fire rate", "Your weapons fire faster. 1× is off.", "Army", 1, 5, 0.25, 1, "×"),
    new SliderCheat("Range", "Attack range", "Your units shoot from farther away. 1× is off.", "Army", 1, 3, 0.25, 1, "×"),
    new SliderCheat("Healing", "Healing", "Your units heal faster and for more. 1× is off.", "Army", 1, 10, 0.5, 1, "×"),
    new SliderCheat("Capture", "Capture speed", "Your units take points faster. 1× is off.", "Army", 1, 10, 0.5, 1, "×"),
    new SliderCheat("Vision", "Vision range", "Your units see farther through the fog. 1× is off.", "Army", 1, 4, 0.25, 1, "×"),
    // Rules
    new ToggleCheat("UnlockEverything", "Unlock everything", "Experimental: skips tech requirements. Not verified yet.", "Rules", false),
    new ActionCheat("Rescan", "Rescan now", "Finds the current match again, e.g. right after loading a save.", "Rules", "Rescan"),
    ];

    public static CheatOptions ToOptions(CheatValues values) => new CheatOptions
    {
        InfiniteResources = values.IsOn("InfiniteResources"),
        ResourceAmount = (float)values.Value("ResourceAmount"),
        NoUpkeep = values.IsOn("NoUpkeep"),
        NoTaxes = values.IsOn("NoTaxes"),
        InfiniteCommandPoints = values.IsOn("InfiniteCommandPoints"),
        IncomeMultiplier = (float)values.Value("Income"),
        InstantTrain = values.IsOn("InstantTrain"),
        InstantBuild = values.IsOn("InstantBuild"),
        InstantResearch = values.IsOn("InstantResearch"),
        InstantUpgrades = values.IsOn("InstantUpgrades"),
        InstantCooldowns = values.IsOn("InstantCooldowns"),
        InstantReinforcement = values.IsOn("InstantReinforcement"),
        InstantReserves = values.IsOn("InstantReserves"),
        RaisePopulationCap = values.IsOn("RaisePopulationCap"),
        PopulationCap = (float)values.Value("PopulationCap"),
        ResetPopulationRequested = values.TakeRequest("ResetPopulation"),
        GodMode = values.IsOn("GodMode"),
        InstantVeterancy = values.IsOn("InstantVeterancy"),
        XpMultiplier = (float)values.Value("Xp"),
        DamageMultiplier = (float)values.Value("Damage"),
        DefenseMultiplier = (float)values.Value("Defense"),
        AccuracyMultiplier = (float)values.Value("Accuracy"),
        ArmorMultiplier = (float)values.Value("Armor"),
        FireRateMultiplier = (float)values.Value("FireRate"),
        RangeMultiplier = (float)values.Value("Range"),
        HealingMultiplier = (float)values.Value("Healing"),
        CaptureSpeedMultiplier = (float)values.Value("Capture"),
        VisionMultiplier = (float)values.Value("Vision"),
        UnlockEverything = values.IsOn("UnlockEverything"),
    };

    public TrainerStatus Tick(CheatValues values)
    {
        // two trainers writing one game would undo each other, so the open standalone app keeps it
        if (now() >= nextStandaloneCheck)
        {
            standaloneOpen = standaloneRunning();
            nextStandaloneCheck = now().AddSeconds(StandaloneCheckSeconds);
        }
        if (standaloneOpen)
        {
            Restore(); // otherwise the app would take the hub's scaled values for the game's own
            return new TrainerStatus(TrainerState.Waiting, "DoW4 Cheats is open, so the hub leaves this game to it. Close DoW4 Cheats to use the hub here.");
        }
        if (game != null && !game.IsAlive) Detach();
        if (game == null)
        {
            game = attach(out string error);
            if (game == null) return error == null
                ? new TrainerStatus(TrainerState.Waiting, "Waiting for Dawn of War IV to start.")
                : new TrainerStatus(TrainerState.Error, error);
        }

        double sinceScan = (now() - game.LastScan).TotalSeconds;
        bool newMatchLikely = game.MatchLooksEnded && sinceScan > MinSecondsBetweenAutoRescans;
        if (values.TakeRequest("Rescan") || newMatchLikely || sinceScan > RescanSeconds) game.Rescan();

        TickReport report;
        // a new engine would record the scaled values as the originals, so keep this one while the game runs
        try { report = game.Tick(ToOptions(values)); }
        catch { if (!game.IsAlive) Detach(); throw; }
        trained += report.Trained; built += report.Built; researched += report.Researched; upgraded += report.Upgraded;
        string activity = $"Finished instantly: {trained} units · {built} buildings · {researched} research · {upgraded} upgrades";
        if (report.HumanSlot < 0) return new TrainerStatus(TrainerState.Waiting, "Start or load a match, then press Rescan now.", activity);
        double nextScan = RescanSeconds - (now() - game.LastScan).TotalSeconds;
        return new TrainerStatus(TrainerState.Active, $"Applied to your army (slot {report.HumanSlot}). Next rescan in {nextScan:0} s.", activity);
    }

    // Several passes: each one puts back what the previous one could reach (see DoW4 Cheats' CheatWorker).
    public void Restore()
    {
        if (game == null) return;
        var normal = new CheatOptions();
        try { for (int pass = 0; pass < 9; pass++) game.Tick(normal); }
        catch { } // game already closed: nothing to restore
        Detach();
    }

    static bool StandaloneAppRunning()
    {
        var processes = Process.GetProcessesByName("DoW4 Cheats");
        foreach (var process in processes) process.Dispose();
        return processes.Length > 0;
    }

    void Detach()
    {
        game?.Close();
        game = null;
    }

    static IDow4Game AttachLive(out string error)
    {
        error = null;
        var memory = GameMemory.TryAttach("DawnOfWar4");
        if (memory == null) return null;
        var engine = new CheatEngine(memory);
        if (engine.Initialize()) return new LiveGame(memory, engine);
        memory.Close();
        error = "Couldn't read this game version. A patch may have changed it.";
        return null;
    }

    sealed class LiveGame(GameMemory memory, CheatEngine engine) : IDow4Game
    {
        public bool IsAlive => memory.IsAlive;
        public DateTime LastScan => engine.LastScan;
        public bool MatchLooksEnded => engine.MatchLooksEnded;
        public void Rescan() => engine.Rescan();
        public TickReport Tick(CheatOptions options) => engine.Tick(options);
        public void Close() => memory.Close();
    }
}
