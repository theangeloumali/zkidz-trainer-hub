using Trainers.CoH3;
using System.Collections.Generic;
using System.Linq;

namespace Hub.Tests;

public static class Coh3CheatScriptTests {
  static CheatOptions AllOn() {
    return new CheatOptions { InfiniteResources = true, InstantTrain = true, InstantBuild = true, InstantResearch = true, NoUpkeep = true, RaisePopCap = true };
  }

  static string Joined(List<string> lines) { return string.Join("\n", lines); }

  static int IndexOfLine(List<string> lines, string fragment) { return lines.FindIndex(line => line.Contains(fragment)); }

  public static void TestEveryLineFitsTheConsoleAndIsAscii() {
    foreach (var line in CheatScript.Apply(AllOn()).Concat(CheatScript.RefillCampaignMovement()).Concat(CheatScript.AddCompanySkillPoints(5)).Concat(CheatScript.FinishConstruction())) {
      Check.True(line.Length <= CheatScript.MaxLineLength, "line too long (" + line.Length + "): " + line);
      Check.True(line.All(c => c >= 32 && c < 127), "non-ASCII or control char in: " + line);
    }
  }

  public static void TestPreludeComesFirstAndBindsTheLocalPlayer() {
    var lines = CheatScript.Apply(new CheatOptions());
    Check.True(lines[0].Contains("ZKP=Game_GetLocalPlayer()"), "first line binds ZKP: " + lines[0]);
  }

  public static void TestInstantTrainingAppliesTheProductionSpeedModifier() {
    var lines = CheatScript.Apply(new CheatOptions { InstantTrain = true });
    Check.True(Joined(lines).Contains("\"production_speed_player_modifier\",1000"), Joined(lines));
  }

  public static void TestEachCheatIsRemovedBeforeItIsReappliedSoNothingStacks() {
    var lines = CheatScript.Apply(new CheatOptions { InstantTrain = true });
    int off = IndexOfLine(lines, "ZKC_Off(\"train\")"), on = IndexOfLine(lines, "production_speed_player_modifier");
    Check.True(off >= 0 && off <= on, "train is removed before it is applied");
  }

  public static void TestATurnedOffCheatOnlyRemovesItsModifiers() {
    var text = Joined(CheatScript.Apply(new CheatOptions()));
    foreach (var key in new[] { "res", "train", "build", "research", "upkeep" })
      Check.True(text.Contains("ZKC_Off(\"" + key + "\")"), "removes " + key);
    Check.True(!text.Contains("production_speed_player_modifier") && !text.Contains("Player_SetResource"), "applies nothing");
  }

  public static void TestInstantBuildingShrinksConstructionCostTicksOnEveryBuilding() {
    var text = Joined(CheatScript.Apply(new CheatOptions { InstantBuild = true }));
    Check.True(text.Contains("BP_GetEntityBlueprintsWithType({\"building\"})"), text);
    Check.True(text.Contains("\"cost_ticks_modifier\",0.001"), text);
  }

  public static void TestInstantResearchSpeedsUpEveryUpgradeBlueprint() {
    var text = Joined(CheatScript.Apply(new CheatOptions { InstantResearch = true }));
    Check.True(text.Contains("PBG_Upgrade") && text.Contains("MAT_Upgrade"), text);
    Check.True(text.Contains("\"upgrade_production_speed_modifier\",1000"), text);
  }

  public static void TestNoUpkeepZeroesManpowerUpkeep() {
    var text = Joined(CheatScript.Apply(new CheatOptions { NoUpkeep = true }));
    Check.True(text.Contains("\"player_upkeep_manpower\",0"), text);
  }

  public static void TestInfiniteResourcesRaisesTheCapThenFillsEveryResource() {
    var text = Joined(CheatScript.Apply(new CheatOptions { InfiniteResources = true, ResourceAmount = 250000 }));
    Check.True(text.Contains("Modify_PlayerResourceCap(ZKP,r,250000,MUT_Addition)"), text);
    Check.True(text.Contains("Player_SetResource(ZKP,r,250000)"), text);
    Check.True(text.Contains("RT_Manpower") && text.Contains("RT_Munition") && text.Contains("RT_Fuel"), text);
  }

  public static void TestResourceAmountIsClampedToASafeRange() {
    Check.True(Joined(CheatScript.Apply(new CheatOptions { InfiniteResources = true, ResourceAmount = 5 })).Contains("Player_SetResource(ZKP,r,1000)"), "low clamp");
    Check.True(Joined(CheatScript.Apply(new CheatOptions { InfiniteResources = true, ResourceAmount = 2000000000 })).Contains("Player_SetResource(ZKP,r,9999999)"), "high clamp");
  }

  public static void TestPopCapUsesTheOverrideClamped() {
    Check.True(Joined(CheatScript.Apply(new CheatOptions { RaisePopCap = true, PopCap = 500 })).Contains("Player_SetPopCapOverride(ZKP,500)"), "500");
    Check.True(Joined(CheatScript.Apply(new CheatOptions { RaisePopCap = true, PopCap = 99999 })).Contains("Player_SetPopCapOverride(ZKP,1000)"), "clamped");
    Check.True(!Joined(CheatScript.Apply(new CheatOptions())).Contains("Player_SetPopCapOverride"), "off sets no override");
  }

  public static void TestTurningPopCapOffClearsOnlyTheOverrideWeSet() {
    var text = Joined(CheatScript.Apply(new CheatOptions()));
    Check.True(text.Contains("if ZKC.pop then Player_ClearPopCapOverride(ZKP) ZKC.pop=nil end"), text);
    Check.True(Joined(CheatScript.Apply(new CheatOptions { RaisePopCap = true })).Contains("ZKC.pop=true"), "remembers it set one");
  }

  public static void TestRefillCampaignMovementResetsMovementAndActionPoints() {
    var text = Joined(CheatScript.RefillCampaignMovement());
    Check.True(text.Contains("Squad_ResetMovementPoints(s)") && text.Contains("Squad_SetActionPoint(s,1)") && text.Contains("Squad_ResetSupply(s)"), text);
    Check.True(text.Contains("Player_GetSquads(ZKP)"), text);
  }

  public static void TestFinishConstructionCompletesEveryUnfinishedBuildingWeOwn() {
    var text = Joined(CheatScript.FinishConstruction());
    Check.True(text.Contains("EGroup_ForEach(Player_GetEntities(ZKP)"), text);
    Check.True(text.Contains("if Entity_GetBuildingProgress(e)<1 then Entity_ForceConstruct(e) end"), text);
  }

  public static void TestSkillPointsAreAddedToEachCompanysRequisition() {
    var text = Joined(CheatScript.AddCompanySkillPoints(5));
    Check.True(text.Contains("Squad_SetResource(s,RT_Requisition,Squad_GetResource(s,RT_Requisition)+5)"), text);
  }
}
