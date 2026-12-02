using System;
using System.Collections.Generic;

namespace Trainers.CoH3;

public sealed class CheatOptions {
  public bool InfiniteResources, InstantTrain, InstantBuild, InstantResearch, NoUpkeep, RaisePopCap;
  public int ResourceAmount = 999999, PopCap = 500;
}

// Builds the SCAR lines typed into the game's console. Modifier names and calls come from Relic's own
// skirmish options (scar/winconditions/options.scar) and campaign map scripts (scar/metamap/).
public static class CheatScript {
  public const int MaxLineLength = 200;
  static readonly string[] CheatKeys = { "res", "train", "build", "research", "upkeep" };

  // ZKC holds this session's modifier IDs per cheat; ZKC_Off removes them so re-applying never stacks.
  static readonly string[] Prelude = {
    "ZKP=Game_GetLocalPlayer() ZKC=ZKC or {}",
    "function ZKC_Off(k) for _,ids in ipairs(ZKC[k] or {}) do for _,m in ipairs(ids) do Modifier_Remove(m) end end ZKC[k]=nil end",
    "function ZKC_Keep(k,x) if type(x)~=\"table\" then x={x} end ZKC[k]=ZKC[k] or {} table.insert(ZKC[k],x) end",
    "function ZKC_Mod(k,t,n,v,b) ZKC_Keep(k,Modifier_ApplyToPlayer(Modifier_Create(t,n,MUT_Multiplication,false,v,b or \"\"),ZKP,0)) end",
  };

  public static List<string> Apply(CheatOptions options) {
    var lines = new List<string>(Prelude);
    lines.Add(string.Join(" ", Array.ConvertAll(CheatKeys, key => "ZKC_Off(\"" + key + "\")")));
    if (options.InfiniteResources) {
      int amount = Clamp(options.ResourceAmount, 1000, 9999999);
      lines.Add(string.Format("for _,r in ipairs({{RT_Manpower,RT_Munition,RT_Fuel}}) do ZKC_Keep(\"res\",Modify_PlayerResourceCap(ZKP,r,{0},MUT_Addition)) Player_SetResource(ZKP,r,{0}) end", amount));
    }
    if (options.InstantTrain) lines.Add("ZKC_Mod(\"train\",MAT_Player,\"production_speed_player_modifier\",1000)");
    if (options.InstantBuild) lines.Add("for _,b in pairs(BP_GetEntityBlueprintsWithType({\"building\"})) do ZKC_Mod(\"build\",MAT_EntityType,\"cost_ticks_modifier\",0.001,b) end");
    if (options.InstantResearch) lines.Add("for j=0,BP_GetPropertyBagGroupCount(PBG_Upgrade)-1 do ZKC_Mod(\"research\",MAT_Upgrade,\"upgrade_production_speed_modifier\",1000,BP_GetUpgradeBlueprint(BP_GetPropertyBagGroupPathName(PBG_Upgrade,j))) end");
    if (options.NoUpkeep) lines.Add("ZKC_Mod(\"upkeep\",MAT_Player,\"player_upkeep_manpower\",0)");
    lines.Add(options.RaisePopCap
      ? "Player_SetPopCapOverride(ZKP," + Clamp(options.PopCap, 50, 1000) + ") ZKC.pop=true"
      : "if ZKC.pop then Player_ClearPopCapOverride(ZKP) ZKC.pop=nil end");
    return lines;
  }

  public static List<string> RefillCampaignMovement() {
    return ForEachOwnSquad("Squad_ResetMovementPoints(s) Squad_SetActionPoint(s,1) Squad_ResetSupply(s)");
  }

  public static List<string> AddCompanySkillPoints(int points) {
    return ForEachOwnSquad("Squad_SetResource(s,RT_Requisition,Squad_GetResource(s,RT_Requisition)+" + points + ")");
  }

  // Completes construction sites already placed, e.g. campaign emplacements that would take several turns.
  public static List<string> FinishConstruction() {
    return new List<string> { Prelude[0], "EGroup_ForEach(Player_GetEntities(ZKP),function(g,i,e) if Entity_GetBuildingProgress(e)<1 then Entity_ForceConstruct(e) end end)" };
  }

  static List<string> ForEachOwnSquad(string body) {
    return new List<string> { Prelude[0], "SGroup_ForEach(Player_GetSquads(ZKP),function(g,i,s) " + body + " end)" };
  }

  static int Clamp(int value, int min, int max) { return Math.Max(min, Math.Min(max, value)); }
}
