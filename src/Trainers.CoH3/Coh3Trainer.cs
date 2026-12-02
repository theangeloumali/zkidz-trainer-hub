using System;
using System.Collections.Generic;
using System.Linq;
using Hub.Core;

namespace Trainers.CoH3;

/// <summary>Company of Heroes 3: types SCAR into the -dev console, applied when a map loads or on request.</summary>
public sealed class Coh3Trainer : ITrainer
{
    static readonly TimeSpan AutoApplyDelay = TimeSpan.FromSeconds(4); // let the map's own scripts set resources first

    readonly GameLog log;
    readonly Func<bool> isRunning;
    readonly Func<List<string>, bool> send;
    readonly Func<DateTime> now;
    readonly string[] inGameActions;
    readonly Func<bool> isElevated;
    GameLogState appliedState;
    int appliedStarts;
    DateTime? applyAt;
    string activity = "Nothing sent yet.";

    public Coh3Trainer() : this(GameLog.DefaultPath) { }

    public Coh3Trainer(string logPath, Func<bool> isRunning = null, Func<List<string>, bool> send = null, Func<DateTime> now = null, Func<bool> isElevated = null)
    {
        this.isElevated = isElevated ?? Elevation.IsProcessElevated;
        log = new GameLog(logPath);
        this.isRunning = isRunning ?? (() => GameConsole.IsRunning);
        this.send = send ?? (lines => GameConsole.Send(lines));
        this.now = now ?? (() => DateTime.Now);
        inGameActions = Definitions.OfType<ActionCheat>().Select(action => action.Id).Where(id => id != "Launch").ToArray();
    }

    public string GameId => "coh3";
    public bool NeedsElevation => false;

    public IReadOnlyList<CheatDefinition> Definitions { get; } =
    [
        new ActionCheat("Launch", "Launch in dev mode", "Starts CoH3 with -dev, which turns its console on. Cheats need it.", "Game", "Launch"),
        new ToggleCheat("AutoApply", "Apply when a map loads", "Types the cheats into the console a few seconds after a battle or the campaign map loads.", "Game", true),
        new ActionCheat("ApplyNow", "Apply now", "Types the cheats into the console right away.", "Game", "Apply"),
        new ToggleCheat("InfiniteResources", "Infinite manpower, munitions & fuel", "Raises the cap and fills all three.", "Economy", true),
        new SliderCheat("ResourceAmount", "Amount", "Manpower, munitions and fuel to fill to.", "Economy", 1000, 9999999, 100000, 999999, ""),
        new ToggleCheat("NoUpkeep", "No unit upkeep", "Your army stops draining manpower income.", "Economy", true),
        new ToggleCheat("InstantTrain", "Instant unit training", "Production finishes almost at once.", "Speed", true),
        new ToggleCheat("InstantBuild", "Instant building construction", "Buildings go up almost at once.", "Speed", true),
        new ToggleCheat("InstantResearch", "Instant research & upgrades", "Upgrades finish almost at once.", "Speed", true),
        new ActionCheat("FinishConstruction", "Finish all construction", "Completes every building you've already placed.", "Speed", "Finish"),
        new ToggleCheat("RaisePopCap", "Raise population cap", "Overrides the normal cap.", "Army", false),
        new SliderCheat("PopCap", "Cap", "Population cap while raised.", "Army", 50, 1000, 50, 500, ""),
        new ActionCheat("RefillCampaign", "Refill movement, actions & supply", "Campaign map only: every company can move and act again.", "Campaign", "Refill"),
        new ActionCheat("SkillPoints", "+5 skill points per company", "Campaign map only.", "Campaign", "Add"),
    ];

    public static CheatOptions ToOptions(CheatValues values) => new CheatOptions
    {
        InfiniteResources = values.IsOn("InfiniteResources"),
        ResourceAmount = (int)values.Value("ResourceAmount"),
        NoUpkeep = values.IsOn("NoUpkeep"),
        InstantTrain = values.IsOn("InstantTrain"),
        InstantBuild = values.IsOn("InstantBuild"),
        InstantResearch = values.IsOn("InstantResearch"),
        RaisePopCap = values.IsOn("RaisePopCap"),
        PopCap = (int)values.Value("PopCap"),
    };

    public TrainerStatus Tick(CheatValues values)
    {
        if (values.TakeRequest("Launch")) activity = Launch();
        log.Poll();
        var state = log.State;
        // the game rewrites its log on each launch, which starts the battle count over
        if (!ReferenceEquals(state, appliedState)) { appliedState = state; appliedStarts = 0; }
        bool running = isRunning();
        if (running && state.DevMode && state.IsPlayable)
        {
            if (state.GameStarts > appliedStarts) { appliedStarts = state.GameStarts; applyAt = values.IsOn("AutoApply") ? now() + AutoApplyDelay : null; }
            if (applyAt.HasValue && now() >= applyAt.Value) { applyAt = null; Send(CheatScript.Apply(ToOptions(values)), "Auto-apply"); }
            if (values.TakeRequest("ApplyNow")) Send(CheatScript.Apply(ToOptions(values)), "Apply now");
            if (values.TakeRequest("FinishConstruction")) Send(CheatScript.FinishConstruction(), "Finish construction");
            CampaignAction(values, state, "RefillCampaign", CheatScript.RefillCampaignMovement, "Refill");
            CampaignAction(values, state, "SkillPoints", () => CheatScript.AddCompanySkillPoints(5), "+5 skill points");
        }
        else foreach (string id in inGameActions)
            if (values.TakeRequest(id)) activity = "Load a battle or the campaign map in dev mode first.";
        return new TrainerStatus(StateOf(running, state), Describe(running, state), activity);
    }

    // An elevated hub would start the game as administrator, from a folder any program of this user can change.
    string Launch() => isElevated()
        ? "The hub is running as administrator, so it won't start CoH3. Start the hub normally, or add -dev to CoH3's launch options in Steam."
        : GameConsole.Launch() ?? "Launching Company of Heroes 3 in dev mode...";

    // Modifiers live in the game session and end with it; typing into the game on close would steal focus.
    public void Restore() { }

    void CampaignAction(CheatValues values, GameLogState state, string id, Func<List<string>> lines, string what)
    {
        if (!values.TakeRequest(id)) return;
        if (state.IsCampaignMap) Send(lines(), what);
        else activity = what + " only works on the campaign map.";
    }

    void Send(List<string> lines, string what) =>
        activity = send(lines) ? $"{what}: sent at {now():HH:mm:ss}" : "Couldn't reach the game window. Click the game once, then try again.";

    static TrainerState StateOf(bool running, GameLogState state) =>
        !running ? TrainerState.Waiting : !state.DevMode ? TrainerState.Error : state.IsPlayable ? TrainerState.Active : TrainerState.Waiting;

    static string Describe(bool running, GameLogState state)
    {
        if (!running) return "Company of Heroes 3 isn't running. Press Launch.";
        if (!state.DevMode) return "CoH3 is running without -dev, so its console is off. Close it and press Launch.";
        if (!state.IsPlayable) return "Dev mode on. Load a campaign or a battle.";
        return state.IsCampaignMap ? "On the campaign map." : "In a battle.";
    }
}
