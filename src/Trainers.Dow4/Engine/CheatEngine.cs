using System;
using System.Collections.Generic;
using System.Linq;
using Hub.Core;

namespace Trainers.Dow4;

public sealed class CheatOptions {
  public bool InfiniteResources, InstantTrain, InstantBuild, InstantResearch, InstantUpgrades, InstantCooldowns, InstantReinforcement, InstantReserves, InstantVeterancy, GodMode, InfiniteCommandPoints, NoUpkeep, NoTaxes, UnlockEverything, RaisePopulationCap;
  public float ResourceAmount = 50000;
  public float PopulationCap = 500;
  public float DamageMultiplier = 1, DefenseMultiplier = 1, XpMultiplier = 1, CaptureSpeedMultiplier = 1, VisionMultiplier = 1;
  public float AccuracyMultiplier = 1, ArmorMultiplier = 1, RangeMultiplier = 1, FireRateMultiplier = 1, HealingMultiplier = 1, IncomeMultiplier = 1;
  // set by the UI button, cleared once a wallet was reset
  public volatile bool ResetPopulationRequested;
}

public sealed class TickReport {
  public int HumanSlot = -1, Trained, Built, Researched, Upgraded, Promoted;
}

// Applies the cheats to the human player's battle slot only; AI slots are never written.
public sealed class CheatEngine {
  // BattleSlotResources keys: 0 Requisition, 1 Power, 2 population (Balance = free, Limit = cap), 6 command points
  const int RequisitionKey = 0, PowerKey = 1, PopulationKey = 2, CommandPointsKey = 6;
  const float CommandPointsAmount = 100;
  const byte I4 = 0x08, R4 = 0x0C;

  // root class -> field that proves we found the right class
  static readonly Dictionary<string, string> RootClasses = new Dictionary<string, string> {
    { "ResourceSystem", "_resources" }, { "ProductionSystem", "_productionProgress" }, { "ResearchSystem", "_researchProgress" },
    { "UpgradeSystem", "_upgradeProgress" }, { "StructureSystem", "_structureStates" }, { "BattleSlot", "RegisteredOperators" },
    { "StructureSharedState", "RemainingPointsUntilNextPhase" }, { "Archetypes", "Tables" }, { "VeterancySystem", "_models" },
    { "StratagemSystem", "_stratagems" },
  };

  readonly GameMemory memory;
  readonly Il2Cpp il2cpp;
  readonly Dictionary<long, string> classNames = new Dictionary<long, string>();
  readonly Dictionary<long, Dictionary<string, FieldInfo>> fieldCache = new Dictionary<long, Dictionary<string, FieldInfo>>();
  Dictionary<string, List<long>> rootClasses;
  Dictionary<string, FieldInfo> sharedStateFields;
  Dictionary<string, List<long>> roots = new Dictionary<string, List<long>>();
  StatMultipliers statMultipliers;
  VeterancyBooster veterancyBooster;
  int tickCount;
  // the stat pass walks every ECS table, so it runs every 8th tick (~2 s)
  const int StatPassEveryTicks = 8;

  public DateTime LastScan { get; private set; }

  // Wallets of a live match change constantly (income); when none have for a while, the match we know has ended.
  const int StaleTicks = 24;
  double lastWalletSum = double.NaN;
  int unchangedTicks;
  public bool MatchLooksEnded { get { return unchangedTicks >= StaleTicks; } }

  public CheatEngine(GameMemory memory) {
    this.memory = memory;
    il2cpp = new Il2Cpp(memory);
    statMultipliers = new StatMultipliers(memory, il2cpp, ClassName);
    veterancyBooster = new VeterancyBooster(memory, il2cpp, ClassName, FieldsOf);
  }

  public bool Initialize() {
    if (!il2cpp.LocateMetadata()) return false;
    rootClasses = il2cpp.FindClasses(RootClasses);
    var shared = rootClasses["StructureSharedState"];
    sharedStateFields = shared.Count > 0 ? il2cpp.Fields(shared[0]) : null;
    return rootClasses.Where(kv => kv.Key != "StructureSharedState").All(kv => kv.Value.Count > 0);
  }

  // Finds every system and battle slot object (old matches included; they are inert, writes to them do nothing).
  public void Rescan() {
    var klassToName = new Dictionary<long, string>();
    foreach (var kv in rootClasses) foreach (var klass in kv.Value) klassToName[klass] = kv.Key;
    var objects = il2cpp.FindObjects(klassToName.Keys, 256);
    var found = new Dictionary<string, List<long>>();
    foreach (var name in RootClasses.Keys) found[name] = new List<long>();
    foreach (var kv in objects) {
      string name = klassToName[kv.Key];
      foreach (var obj in kv.Value) if (IsValidRoot(name, obj)) found[name].Add(obj);
    }
    roots = found;
    LastScan = DateTime.Now;
    unchangedTicks = 0; lastWalletSum = double.NaN;
  }

  bool IsValidRoot(string name, long obj) {
    var fields = FieldsOf(obj);
    FieldInfo marker;
    if (fields == null || !fields.TryGetValue(RootClasses[name], out marker)) return false;
    if (name == "Archetypes") return ClassName(memory.Pointer(obj + marker.Offset)) == "List`1";
    if (name == "BattleSlot") {
      int id = memory.Int(obj + fields["Id"].Offset);
      return id >= 0 && id < 16 && ClassName(memory.Pointer(obj + marker.Offset)) == "List`1";
    }
    return ClassName(memory.Pointer(obj + marker.Offset)).Length > 0;
  }

  string ClassName(long obj) {
    if (obj < 0x10000) return "";
    long klass = memory.Pointer(obj);
    if (klass < 0x10000) return "";
    string name;
    if (!classNames.TryGetValue(klass, out name)) { name = il2cpp.ClassNameOf(klass); classNames[klass] = name; }
    return name;
  }

  Dictionary<string, FieldInfo> FieldsOf(long obj) {
    long klass = memory.Pointer(obj);
    if (klass < 0x10000) return null;
    Dictionary<string, FieldInfo> fields;
    if (!fieldCache.TryGetValue(klass, out fields)) { fields = il2cpp.Fields(klass); fieldCache[klass] = fields; }
    return fields;
  }

  // Re-checks the class right before every read/write: a stale pointer may now hold another object.
  bool Is(long obj, string className) { return ClassName(obj) == className; }

  // 0 when the object no longer has that field (a stale pointer now holding something else).
  long PointerField(long obj, string field) {
    var fields = FieldsOf(obj); FieldInfo info;
    return fields != null && fields.TryGetValue(field, out info) ? memory.Pointer(obj + info.Offset) : 0;
  }

  double ReadNumber(long address, FieldInfo field) {
    return field.TypeCode == R4 ? memory.Float(address) : field.TypeCode == I4 ? memory.Int(address) : double.NaN;
  }

  bool WriteNumber(long address, FieldInfo field, double value) {
    if (field.TypeCode == R4) return memory.WriteFloat(address, (float)value);
    if (field.TypeCode == I4) return memory.WriteInt(address, (int)Math.Ceiling(value));
    return false;
  }

  // Raises progress to its target; returns true when a write happened.
  bool CompleteProgress(long obj, string progressName, double target) {
    var field = FieldsOf(obj)[progressName];
    double progress = ReadNumber(obj + field.Offset, field);
    if (double.IsNaN(progress) || target <= 0 || target > 1e6 || progress >= target) return false;
    return WriteNumber(obj + field.Offset, field, target);
  }

  // System.Collections.Generic.Dictionary<int, TRef>: 24-byte entries {hash, next, key, pad, value*} after a 0x20 array header.
  IEnumerable<KeyValuePair<int, long>> IntKeyedEntries(long dictionary) {
    if (ClassName(dictionary) != "Dictionary`2") yield break;
    long entries = memory.Pointer(dictionary + 0x18); int count = memory.Int(dictionary + 0x20);
    if (entries == 0 || count <= 0 || count > 1024) yield break;
    var raw = memory.Read(entries + 0x20, count * 24);
    for (int i = 0; i < count; i++) yield return new KeyValuePair<int, long>(BitConverter.ToInt32(raw, i * 24 + 8), BitConverter.ToInt64(raw, i * 24 + 16));
  }

  IEnumerable<long> PoolEntries(long system, string poolField, string modelClass) {
    if (!memory.IsAlive) yield break;
    long pool = PointerField(system, poolField);
    if (!ClassName(pool).StartsWith("Saveable")) yield break;
    foreach (var item in il2cpp.ListItems(PointerField(pool, "_entries"))) if (Is(item, modelClass)) yield return item;
  }

  // AI wallets only: the human's is rewritten by the cheat, so it can't show whether the match is alive.
  double SlotRequisition(long battleSlotResources) {
    foreach (var resource in IntKeyedEntries(PointerField(battleSlotResources, "_resources")))
      if (resource.Key == RequisitionKey && Is(resource.Value, "BattleSlotResource")) return memory.Float(resource.Value + FieldsOf(resource.Value)["Balance"].Offset);
    return 0;
  }

  HashSet<int> HumanSlots(out List<long> humanBattleSlots) {
    humanBattleSlots = new List<long>();
    var ids = new HashSet<int>();
    foreach (var slot in roots["BattleSlot"]) {
      if (!Is(slot, "BattleSlot")) continue;
      bool human = il2cpp.ListItems(PointerField(slot, "RegisteredOperators")).Any(op => ClassName(op) == "Operator");
      if (!human) continue;
      humanBattleSlots.Add(slot);
      ids.Add(memory.Int(slot + FieldsOf(slot)["Id"].Offset));
    }
    return ids;
  }

  public TickReport Tick(CheatOptions options) {
    var report = new TickReport();
    List<long> humanBattleSlots;
    var human = HumanSlots(out humanBattleSlots);
    if (human.Count == 0) return report;
    report.HumanSlot = human.Min();

    foreach (var slot in humanBattleSlots) {
      var f = FieldsOf(slot);
      if (options.NoUpkeep) memory.WriteByte(slot + f["EnableUnitUpkeep"].Offset, 0);
      if (options.NoTaxes) memory.WriteByte(slot + f["PayResourceTaxes"].Offset, 0);
      if (options.UnlockEverything) {
        foreach (var flag in new[] { "RemoveProductionRequirements", "IgnoreResearchConditionsForConstruction", "IgnoreResearchConditionsForUpgrades", "IgnoreConditionsForResearch" })
          memory.WriteByte(slot + f[flag].Offset, 1);
      }
    }

    double walletSum = 0;
    bool resetPopulation = options.ResetPopulationRequested;
    foreach (var system in roots["ResourceSystem"].Where(s => Is(s, "ResourceSystem")))
      foreach (var slotEntry in IntKeyedEntries(PointerField(system, "_resources"))) {
        if (!Is(slotEntry.Value, "BattleSlotResources")) continue;
        if (!human.Contains(slotEntry.Key)) { walletSum += SlotRequisition(slotEntry.Value); continue; }
          foreach (var resource in IntKeyedEntries(PointerField(slotEntry.Value, "_resources"))) {
            if (!Is(resource.Value, "BattleSlotResource")) continue;
            var f = FieldsOf(resource.Value);
            long balance = resource.Value + f["Balance"].Offset;
            if (options.InfiniteResources && (resource.Key == RequisitionKey || resource.Key == PowerKey)) {
              // refill below half so spending still feels normal and the HUD isn't rewritten every tick
              if (memory.Float(balance) < options.ResourceAmount / 2) memory.WriteFloat(balance, options.ResourceAmount);
            } else if (resource.Key == PopulationKey) {
              long limit = resource.Value + f["Limit"].Offset;
              if (options.RaisePopulationCap && memory.Float(limit) < options.PopulationCap) memory.WriteFloat(limit, options.PopulationCap);
              // Balance is the FREE population (the HUD shows Limit - Balance as used), so a reset frees all of it
              if (resetPopulation) memory.WriteFloat(balance, memory.Float(limit));
            } else if (resource.Key == CommandPointsKey && options.InfiniteCommandPoints) {
              if (memory.Float(balance) < CommandPointsAmount) memory.WriteFloat(balance, CommandPointsAmount);
            }
          }
      }
    if (resetPopulation) options.ResetPopulationRequested = false;
    unchangedTicks = walletSum == lastWalletSum ? unchangedTicks + 1 : 0;
    lastWalletSum = walletSum;

    if (options.InstantTrain)
      foreach (var system in roots["ProductionSystem"].Where(s => Is(s, "ProductionSystem")))
        foreach (var item in PoolEntries(system, "_productionProgress", "ProductionProgressModel")) {
          var f = FieldsOf(item);
          if (!human.Contains(memory.Int(item + f["BattleSlotId"].Offset))) continue;
          double target = memory.Float(item + f["MatureProductionTime"].Offset) * memory.Float(item + f["ProductionTimeMultiplier"].Offset);
          if (CompleteProgress(item, "ProductionProgress", target)) report.Trained++;
        }

    if (options.InstantResearch)
      foreach (var system in roots["ResearchSystem"].Where(s => Is(s, "ResearchSystem")))
        foreach (var item in PoolEntries(system, "_researchProgress", "ResearchProgressModel")) {
          var f = FieldsOf(item);
          if (human.Contains(memory.Int(item + f["BattleSlotId"].Offset)) && CompleteProgress(item, "Progress", memory.Float(item + f["ResearchTime"].Offset))) report.Researched++;
        }

    if (options.InstantUpgrades)
      foreach (var system in roots["UpgradeSystem"].Where(s => Is(s, "UpgradeSystem")))
        foreach (var item in PoolEntries(system, "_upgradeProgress", "UpgradeProgressModel")) {
          var f = FieldsOf(item);
          if (human.Contains(memory.Int(item + f["BattleSlotId"].Offset)) && CompleteProgress(item, "Progress", memory.Float(item + f["UpgradeTime"].Offset))) report.Upgraded++;
        }

    if (options.InstantBuild && sharedStateFields != null)
      foreach (var system in roots["StructureSystem"].Where(s => Is(s, "StructureSystem")))
        foreach (var structure in PoolEntries(system, "_structureStates", "StructureSimState")) {
          // SharedState is an inline struct; its field offsets include the 0x10 object header it doesn't have here.
          long shared = structure + FieldsOf(structure)["SharedState"].Offset - 0x10;
          if (!human.Contains(memory.Int(shared + sharedStateFields["BattleSlotId"].Offset))) continue;
          var remaining = sharedStateFields["RemainingPointsUntilNextPhase"];
          var toAdd = sharedStateFields["PointsToAddNextTick"];
          double left = ReadNumber(shared + remaining.Offset, remaining);
          if (left > 0 && left < 1e7 && ReadNumber(shared + toAdd.Offset, toAdd) < left && WriteNumber(shared + toAdd.Offset, toAdd, left)) report.Built++;
        }

    // stratagems keep their own timers outside the ECS cooldown rows; the game marks one ready once CurrentCooldown reaches 0
    if (options.InstantCooldowns)
      foreach (var system in roots["StratagemSystem"].Where(s => Is(s, "StratagemSystem")))
        foreach (var stratagem in PoolEntries(system, "_stratagems", "Stratagem")) {
          var f = FieldsOf(stratagem);
          long current = stratagem + f["CurrentCooldown"].Offset;
          if (human.Contains(memory.Int(stratagem + f["BattleSlotId"].Offset)) && memory.Float(current) > 0) memory.WriteFloat(current, 0);
        }

    // with everything back at 1x the pass still runs, which restores every original base value
    bool statPass = tickCount++ % StatPassEveryTicks == 0;
    if (statPass && (StatMultipliers.AnyActive(options) || statMultipliers.HasScaledAnything))
      statMultipliers.Apply(roots["Archetypes"], human, options);
    if (statPass && options.InstantVeterancy) report.Promoted = veterancyBooster.Apply(roots["VeterancySystem"], human);

    return report;
  }
}
