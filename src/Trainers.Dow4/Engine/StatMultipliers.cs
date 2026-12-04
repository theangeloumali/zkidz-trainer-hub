using System;
using System.Collections.Generic;
using Hub.Core;

namespace Trainers.Dow4;

// Scales BaseValue of per-unit stat components (the game recalculates Value from it every tick).
// Originals are remembered per entity, so changing or disabling a multiplier never compounds.
public sealed class StatMultipliers {
  sealed class ScaledComponent { public string ArrayClass; public Func<CheatOptions, float> Factor; }

  static readonly ScaledComponent[] Components = {
    new ScaledComponent { ArrayClass = "Damage[]", Factor = o => o.DamageMultiplier },
    // damage taken is multiplied by this, so N times the defense is 1/N
    new ScaledComponent { ArrayClass = "IncomingDamageMultiplier[]", Factor = o => o.GodMode ? 0f : 1f / o.DefenseMultiplier },
    new ScaledComponent { ArrayClass = "MaxCooldown[]", Factor = o => o.InstantCooldowns ? 0f : 1f },
    // seconds per reinforced model (9 infantry, 15 heavy); not 0, which risks a divide-by-zero in the spawn timer
    new ScaledComponent { ArrayClass = "SpawnInterval[]", Factor = o => o.InstantReinforcement ? 0.01f : 1f },
    new ScaledComponent { ArrayClass = "XpAccumulationMultiplier[]", Factor = o => o.XpMultiplier },
    new ScaledComponent { ArrayClass = "ConquerSpeed[]", Factor = o => o.CaptureSpeedMultiplier },
    new ScaledComponent { ArrayClass = "VisionRange[]", Factor = o => o.VisionMultiplier },
    // seconds before a reserve unit can deploy (up to 45)
    new ScaledComponent { ArrayClass = "ReservePreparationTime[]", Factor = o => o.InstantReserves ? 0.01f : 1f },
    new ScaledComponent { ArrayClass = "AccuracyMultiplier[]", Factor = o => o.AccuracyMultiplier },
    new ScaledComponent { ArrayClass = "Armor[]", Factor = o => o.ArmorMultiplier },
    new ScaledComponent { ArrayClass = "AttackRange[]", Factor = o => o.RangeMultiplier },
    new ScaledComponent { ArrayClass = "MaxRange[]", Factor = o => o.RangeMultiplier },
    new ScaledComponent { ArrayClass = "FiringRate[]", Factor = o => o.FireRateMultiplier },
    new ScaledComponent { ArrayClass = "HealSpeedMultiplier[]", Factor = o => o.HealingMultiplier },
    new ScaledComponent { ArrayClass = "HealAmountMultiplier[]", Factor = o => o.HealingMultiplier },
    new ScaledComponent { ArrayClass = "IncomeContributionMultiplier[]", Factor = o => o.IncomeMultiplier },
  };

  public static bool AnyActive(CheatOptions options) {
    foreach (var component in Components) if (component.Factor(options) != 1f) return true;
    return false;
  }

  readonly GameMemory memory;
  readonly Il2Cpp il2cpp;
  readonly Func<long, string> className;
  readonly Dictionary<long, int> baseOffsetByElementClass = new Dictionary<long, int>();
  // (world, component array class, entity id) -> original BaseValue, and the factor last written over it.
  // The world is part of the key: worlds left over from earlier matches reuse the same entity ids.
  readonly Dictionary<string, float> originals = new Dictionary<string, float>();
  readonly Dictionary<string, float> appliedFactors = new Dictionary<string, float>();

  public bool HasScaledAnything { get { return originals.Count > 0; } }

  public StatMultipliers(GameMemory memory, Il2Cpp il2cpp, Func<long, string> className) {
    this.memory = memory; this.il2cpp = il2cpp; this.className = className;
  }

  public void Apply(IEnumerable<long> worlds, HashSet<int> humanSlots, CheatOptions options) {
    foreach (long world in worlds) {
      if (className(world) != "Archetypes") continue;
      foreach (long table in il2cpp.ListItems(memory.Pointer(world + 0x20))) ApplyToTable(world, table, humanSlots, options);
    }
  }

  // HypEcs Table: Count @0x20, _identities @0x30 (Identity[]), _storages @0x38 (Array[] of component arrays, one per type).
  void ApplyToTable(long world, long table, HashSet<int> humanSlots, CheatOptions options) {
    if (className(table) != "Table") return;
    int rows = memory.Int(table + 0x20);
    long storages = memory.Pointer(table + 0x38);
    long storageCount = memory.Pointer(storages + 0x18);
    if (rows <= 0 || rows > 100000 || storageCount <= 0 || storageCount > 512) return;

    long slotArray = 0, healthArray = 0; var targets = new List<KeyValuePair<ScaledComponent, long>>();
    var raw = memory.Read(storages + 0x20, (int)storageCount * 8);
    for (int i = 0; i < storageCount; i++) {
      long array = BitConverter.ToInt64(raw, i * 8);
      if (array == 0) continue;
      string name = className(array);
      if (name == "BattleSlotComponent[]") slotArray = array;
      if (name == "Health[]") healthArray = array;
      foreach (var component in Components) if (component.ArrayClass == name) targets.Add(new KeyValuePair<ScaledComponent, long>(component, array));
    }
    bool refillHealth = options.GodMode && healthArray != 0;
    if (slotArray == 0 || (targets.Count == 0 && !refillHealth)) return;

    int slotStride = ElementSize(slotArray);
    var slots = memory.Read(slotArray + 0x20, rows * slotStride);
    long identities = memory.Pointer(table + 0x30);
    int identityStride = ElementSize(identities);
    var ids = memory.Read(identities + 0x20, rows * identityStride);

    if (refillHealth) RefillHealth(healthArray, rows, slots, slotStride, humanSlots);

    foreach (var target in targets) {
      float factor = target.Key.Factor(options);
      int stride = ElementSize(target.Value), baseOffset = BaseOffset(target.Value);
      if (stride <= 0 || baseOffset < 0) continue;
      for (int row = 0; row < rows; row++) {
        if (!humanSlots.Contains(BitConverter.ToInt32(slots, row * slotStride))) continue;
        string key = world.ToString("X") + ":" + target.Key.ArrayClass + ":" + BitConverter.ToInt32(ids, row * identityStride);
        long baseAddress = target.Value + 0x20 + (long)row * stride + baseOffset;
        float current = memory.Float(baseAddress), original;
        if (!originals.TryGetValue(key, out original)) { original = current; originals[key] = original; }
        float wanted = original * factor;
        // the game changed the base itself (upgrade, veterancy): adopt it as the new original
        if (Math.Abs(current - original) > 1e-4f && Math.Abs(current - original * AppliedFactor(key)) > 1e-3f) { original = current; originals[key] = original; wanted = original * factor; }
        if (Math.Abs(current - wanted) > 1e-4f) memory.WriteFloat(baseAddress, wanted);
        appliedFactors[key] = factor;
      }
    }
  }

  // God mode backup: damage taken is already 0, this tops up anything that still got through.
  void RefillHealth(long array, int rows, byte[] slots, int slotStride, HashSet<int> humanSlots) {
    long elementClass = memory.Pointer(memory.Pointer(array) + 0x40);
    var fields = il2cpp.Fields(elementClass);
    FieldInfo current, max;
    if (!fields.TryGetValue("Current", out current) || !fields.TryGetValue("_modifiedMax", out max)) return;
    int stride = ElementSize(array);
    for (int row = 0; row < rows; row++) {
      if (!humanSlots.Contains(BitConverter.ToInt32(slots, row * slotStride))) continue;
      long element = array + 0x20 + (long)row * stride - 0x10;
      float full = memory.Float(element + max.Offset);
      float now = memory.Float(element + current.Offset);
      // 0 is a dead model: refilling it could leave a corpse standing
      if (full > 0 && now > 0 && now < full) memory.WriteFloat(element + current.Offset, full);
    }
  }

  float AppliedFactor(string key) { float factor; return appliedFactors.TryGetValue(key, out factor) ? factor : 1f; }

  int ElementSize(long array) { return il2cpp.ElementSize(array); }

  int BaseOffset(long array) {
    long elementClass = memory.Pointer(memory.Pointer(array) + 0x40);
    int offset;
    if (!baseOffsetByElementClass.TryGetValue(elementClass, out offset)) {
      FieldInfo field;
      // value-type field offsets include the 0x10 object header that array elements don't have
      offset = il2cpp.Fields(elementClass).TryGetValue("BaseValue", out field) ? field.Offset - 0x10 : -1;
      baseOffsetByElementClass[elementClass] = offset;
    }
    return offset;
  }
}
