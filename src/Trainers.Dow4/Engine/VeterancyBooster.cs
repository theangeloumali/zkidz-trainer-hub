using System;
using System.Collections.Generic;
using Hub.Core;

namespace Trainers.Dow4;

// Instant veterancy: tops up each of your units' XP to its next-level threshold, so the game levels it up
// (and applies the veterancy buffs) itself, one rank per tick until it is maxed.
public sealed class VeterancyBooster {
  readonly GameMemory memory;
  readonly Il2Cpp il2cpp;
  readonly Func<long, string> className;
  readonly Func<long, Dictionary<string, FieldInfo>> fieldsOf;

  public VeterancyBooster(GameMemory memory, Il2Cpp il2cpp, Func<long, string> className, Func<long, Dictionary<string, FieldInfo>> fieldsOf) {
    this.memory = memory; this.il2cpp = il2cpp; this.className = className; this.fieldsOf = fieldsOf;
  }

  public int Apply(IEnumerable<long> veterancySystems, HashSet<int> humanSlots) {
    int boosted = 0;
    foreach (long system in veterancySystems) {
      if (className(system) != "VeterancySystem") continue;
      var f = fieldsOf(system);
      // the system's own ECS world tells which slot each unit belongs to
      var slotByEntity = SlotsByEntity(memory.Pointer(system + f["_xpAccumulationQuery"].Offset));
      long pool = memory.Pointer(system + f["_models"].Offset);
      if (!className(pool).StartsWith("Saveable")) continue;
      foreach (long model in il2cpp.ListItems(memory.Pointer(pool + fieldsOf(pool)["_entries"].Offset))) {
        if (className(model) != "VeterancyModel") continue;
        var mf = fieldsOf(model);
        int slot;
        if (!slotByEntity.TryGetValue(memory.Int(model + mf["UnitHandle"].Offset), out slot) || !humanSlots.Contains(slot)) continue;
        if (Boost(model, mf)) boosted++;
      }
    }
    return boosted;
  }

  bool Boost(long model, Dictionary<string, FieldInfo> mf) {
    long config = memory.Pointer(model + mf["Config"].Offset);
    if (className(config) != "VeterancySimulationData") return false;
    long thresholds = memory.Pointer(config + fieldsOf(config)["RequiredExperiencePerLevel"].Offset);
    int level = memory.Int(model + mf["CurrentLevel"].Offset);
    long levels = memory.Pointer(thresholds + 0x18);
    if (level < 0 || level >= levels || levels > 64) return false;
    // thresholds are per level: XP resets after each rank
    float needed = memory.Int(thresholds + 0x20 + 4L * level);
    long experience = model + mf["AccumulatedExperience"].Offset;
    return memory.Float(experience) < needed && memory.WriteFloat(experience, needed);
  }

  // HypEcs: every table holding BattleSlotComponent maps its identities (Identity[] @0x30) to owner slots.
  Dictionary<int, int> SlotsByEntity(long world) {
    var map = new Dictionary<int, int>();
    if (className(world) != "Archetypes") return map;
    foreach (long table in il2cpp.ListItems(memory.Pointer(world + 0x20))) {
      if (className(table) != "Table") continue;
      int rows = memory.Int(table + 0x20);
      long storages = memory.Pointer(table + 0x38), storageCount = memory.Pointer(storages + 0x18);
      if (rows <= 0 || rows > 100000 || storageCount <= 0 || storageCount > 512) continue;
      long slotArray = 0;
      var raw = memory.Read(storages + 0x20, (int)storageCount * 8);
      for (int i = 0; i < storageCount && slotArray == 0; i++) {
        long array = BitConverter.ToInt64(raw, i * 8);
        if (array != 0 && className(array) == "BattleSlotComponent[]") slotArray = array;
      }
      if (slotArray == 0) continue;
      long identities = memory.Pointer(table + 0x30);
      int slotStride = il2cpp.ElementSize(slotArray), idStride = il2cpp.ElementSize(identities);
      var slots = memory.Read(slotArray + 0x20, rows * slotStride);
      var ids = memory.Read(identities + 0x20, rows * idStride);
      for (int row = 0; row < rows; row++) map[BitConverter.ToInt32(ids, row * idStride)] = BitConverter.ToInt32(slots, row * slotStride);
    }
    return map;
  }
}
