using System.Text.Json;
using Hub.Core;
using Trainers.Dow4;

namespace Hub.Tests;

public static class Dow4TrainerTests
{
    public static void TestDefaultsMatchTheStandaloneApp()
    {
        var trainer = new Dow4Trainer();
        var options = Dow4Trainer.ToOptions(CheatValues.FromDefaults(trainer.Definitions));
        Check.True(options.InfiniteResources && options.NoUpkeep && options.NoTaxes && options.InfiniteCommandPoints, "economy on");
        Check.True(options.InstantTrain && options.InstantBuild && options.InstantResearch && options.InstantUpgrades, "production on");
        Check.True(options.InstantCooldowns && options.InstantReinforcement && options.InstantReserves && options.InstantVeterancy, "speed on");
        Check.True(options.RaisePopulationCap && !options.GodMode && !options.UnlockEverything, "army switches");
        Check.Equal(50000f, options.ResourceAmount, "resource amount");
        Check.Equal(500f, options.PopulationCap, "population cap");
        Check.Equal(1f, options.DamageMultiplier * options.DefenseMultiplier * options.AccuracyMultiplier * options.FireRateMultiplier, "combat sliders off");
        Check.Equal(1f, options.ArmorMultiplier * options.RangeMultiplier * options.HealingMultiplier * options.IncomeMultiplier, "support sliders off");
        Check.Equal(1f, options.XpMultiplier * options.CaptureSpeedMultiplier * options.VisionMultiplier, "other sliders off");
    }

    public static void TestEverySliderReachesItsOption()
    {
        var trainer = new Dow4Trainer();
        var values = CheatValues.FromDefaults(trainer.Definitions);
        foreach (var slider in trainer.Definitions.OfType<SliderCheat>()) values.Set(slider.Id, slider.Max);
        var options = Dow4Trainer.ToOptions(values);
        Check.Equal(500000f, options.ResourceAmount, "amount");
        Check.Equal(2000f, options.PopulationCap, "cap");
        Check.Equal(10f, options.DamageMultiplier, "damage");
        Check.Equal(10f, options.DefenseMultiplier, "defense");
        Check.Equal(5f, options.AccuracyMultiplier, "accuracy");
        Check.Equal(5f, options.FireRateMultiplier, "fire rate");
        Check.Equal(10f, options.ArmorMultiplier, "armor");
        Check.Equal(3f, options.RangeMultiplier, "range");
        Check.Equal(10f, options.HealingMultiplier, "healing");
        Check.Equal(10f, options.IncomeMultiplier, "income");
        Check.Equal(10f, options.XpMultiplier, "xp");
        Check.Equal(10f, options.CaptureSpeedMultiplier, "capture");
        Check.Equal(4f, options.VisionMultiplier, "vision");
    }

    public static void TestResetPopulationButtonIsPassedOnOnce()
    {
        var trainer = new Dow4Trainer();
        var values = CheatValues.FromDefaults(trainer.Definitions);
        values.Request("ResetPopulation");
        Check.True(Dow4Trainer.ToOptions(values).ResetPopulationRequested, "first tick");
        Check.True(!Dow4Trainer.ToOptions(values).ResetPopulationRequested, "second tick");
    }

    public static void TestEveryDefinitionReachesTheEngineOptions()
    {
        var trainer = new Dow4Trainer(() => false);
        var json = new JsonSerializerOptions { IncludeFields = true };
        string Snapshot(CheatValues values) => JsonSerializer.Serialize(Dow4Trainer.ToOptions(values), json);
        string baseline = Snapshot(CheatValues.FromDefaults(trainer.Definitions));
        // Rescan is handled by Tick, not by the options
        foreach (var definition in trainer.Definitions.Where(definition => definition.Id != "Rescan"))
        {
            var values = CheatValues.FromDefaults(trainer.Definitions);
            if (definition is ToggleCheat toggle) values.Set(toggle.Id, toggle.Default ? 0 : 1);
            else if (definition is SliderCheat slider) values.Set(slider.Id, slider.Max);
            else values.Request(definition.Id);
            Check.True(Snapshot(values) != baseline, definition.Id + " changes the options");
        }
    }

    sealed class FakeGame : IDow4Game
    {
        public bool Alive = true, Throw, Closed;
        public readonly List<CheatOptions> Ticks = [];
        public bool IsAlive => Alive;
        public DateTime LastScan => DateTime.Now;
        public bool MatchLooksEnded => false;
        public void Rescan() { }
        public TickReport Tick(CheatOptions options)
        {
            if (Throw) { Throw = false; throw new InvalidOperationException("read failed"); }
            Ticks.Add(options);
            return new TickReport { HumanSlot = 1 };
        }
        public void Close() => Closed = true;
    }

    public static void TestATickFaultWhileTheGameRunsKeepsTheSameAttach()
    {
        var game = new FakeGame();
        int attaches = 0;
        var trainer = new Dow4Trainer(() => false, (out string error) => { error = null!; attaches++; return game; }, () => DateTime.Now);
        var values = CheatValues.FromDefaults(trainer.Definitions);
        values.Set("Damage", 10);
        trainer.Tick(values);
        game.Throw = true;
        try { trainer.Tick(values); } catch (InvalidOperationException) { }
        trainer.Tick(values);
        Check.Equal(1, attaches, "same engine, so its recorded originals survive");
        Check.True(!game.Closed, "still attached");
    }

    public static void TestStandingDownForTheStandaloneAppRestoresTheGameFirst()
    {
        var game = new FakeGame();
        bool standalone = false;
        var clock = DateTime.Now;
        var trainer = new Dow4Trainer(() => standalone, (out string error) => { error = null!; return game; }, () => clock);
        var values = CheatValues.FromDefaults(trainer.Definitions);
        values.Set("Damage", 10);
        trainer.Tick(values);
        standalone = true;
        clock = clock.AddSeconds(3);
        Check.Equal(TrainerState.Waiting, trainer.Tick(values).State, "stands down");
        Check.Equal(1f, game.Ticks[^1].DamageMultiplier, "normal values written back first");
        Check.True(game.Closed, "then detached");
    }

    public static void TestRestoreWithoutAGameDoesNothing()
    {
        new Dow4Trainer().Restore();
    }
}
