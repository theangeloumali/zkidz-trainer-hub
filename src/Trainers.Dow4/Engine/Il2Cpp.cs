using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Hub.Core;

namespace Trainers.Dow4;

public sealed class FieldInfo { public string Name; public int Offset; public int TypeCode; }

// IL2CPP runtime structures (Unity 6, metadata v39): Il2CppClass.name @0x10, namespace @0x18, parent @0x58, fields @0x80;
// FieldInfo is 0x20 bytes {name*, type*, parent*, offset}; objects start with {klass*, monitor}.
public sealed class Il2Cpp {
  readonly GameMemory memory;
  readonly byte[] metadataFile;
  long metadataBase;

  public Il2Cpp(GameMemory memory) {
    this.memory = memory;
    string exeDirectory = Path.GetDirectoryName(memory.Game.MainModule.FileName);
    metadataFile = File.ReadAllBytes(Path.Combine(exeDirectory, @"DawnOfWar4_Data\il2cpp_data\Metadata\global-metadata.dat"));
  }

  // The metadata file is mapped whole at a region start, so a name's address = base + its file offset.
  public bool LocateMetadata() {
    foreach (long start in memory.RegionStarts()) {
      var head = memory.Read(start, 16); bool same = true;
      for (int i = 0; i < 16 && same; i++) same = head[i] == metadataFile[i];
      if (same) { metadataBase = start; return true; }
    }
    return false;
  }

  long NameAddress(string name) {
    var needle = Encoding.ASCII.GetBytes("\0" + name + "\0");
    for (int i = 0; i + needle.Length <= metadataFile.Length; i++) {
      int k = 0; while (k < needle.Length && metadataFile[i + k] == needle[k]) k++;
      if (k == needle.Length) return metadataBase + i + 1;
    }
    return 0;
  }

  // Il2CppClass.element_size (Unity 6000.3): byte stride of an array's elements
  public int ElementSize(long array) { return memory.Int(memory.Pointer(array) + 0x104); }

  public string ClassNameOf(long klass) { return memory.CString(memory.Pointer(klass + 0x10)); }

  public Dictionary<string, FieldInfo> Fields(long klass) {
    var fields = new Dictionary<string, FieldInfo>();
    for (long current = klass; current != 0; current = memory.Pointer(current + 0x58)) {
      if (ClassNameOf(current) == "Object") break;
      long table = memory.Pointer(current + 0x80);
      for (int i = 0; i < 256 && table != 0; i++) {
        long entry = table + i * 0x20;
        if (memory.Pointer(entry + 0x10) != current) break;
        long type = memory.Pointer(entry + 0x8);
        uint typeWord = type == 0 ? 0 : BitConverter.ToUInt32(memory.Read(type + 8, 4), 0);
        if ((typeWord & 0x10) != 0) continue; // static
        string name = memory.CString(memory.Pointer(entry)).Replace("k__BackingField", "").Trim('<', '>');
        if (!fields.ContainsKey(name)) fields[name] = new FieldInfo { Name = name, Offset = memory.Int(entry + 0x18), TypeCode = (int)((typeWord >> 16) & 0xFF) };
      }
    }
    return fields;
  }

  // One heap pass: every Il2CppClass whose name is one of the given names (several per name is normal).
  public Dictionary<string, List<long>> FindClasses(IDictionary<string, string> nameToRequiredField) {
    var byAddress = new Dictionary<long, string>();
    foreach (var name in nameToRequiredField.Keys) { long address = NameAddress(name); if (address != 0) byAddress[address] = name; }
    var found = new Dictionary<string, List<long>>();
    foreach (var name in byAddress.Values) found[name] = new List<long>();
    // Classes are allocated early, at low addresses, so an ascending walk can stop once all are seen.
    foreach (var chunk in memory.Chunks(true)) {
      var data = chunk.Value;
      for (int i = 0x10; i + 8 <= data.Length; i += 8) {
        string name;
        if (byAddress.TryGetValue(BitConverter.ToInt64(data, i), out name)) {
          long klass = chunk.Key + i - 0x10;
          if (!found[name].Contains(klass) && IsIdentifier(memory.CString(memory.Pointer(klass + 0x18))) && Fields(klass).ContainsKey(nameToRequiredField[name])) found[name].Add(klass);
        }
      }
      bool all = true; foreach (var list in found.Values) all &= list.Count > 0;
      if (all) break;
    }
    return found;
  }

  static bool IsIdentifier(string text) {
    if (text.Length == 0) return false;
    foreach (char c in text) if (!(char.IsLetterOrDigit(c) || c == '.' || c == '_')) return false;
    return true;
  }

  // One parallel heap pass: live objects (monitor word 0) of the given classes.
  public Dictionary<long, List<long>> FindObjects(ICollection<long> klasses, int maxPerClass) {
    var wanted = new HashSet<long>(klasses);
    var found = new Dictionary<long, List<long>>();
    foreach (var klass in wanted) found[klass] = new List<long>();
    memory.ScanHeapParallel((start, data) => {
      for (int i = 0; i + 16 <= data.Length; i += 8) {
        long value = BitConverter.ToInt64(data, i);
        if (!wanted.Contains(value) || BitConverter.ToInt64(data, i + 8) != 0) continue;
        long obj = start + i;
        if (obj >= value && obj <= value + 0x400) continue;
        lock (found) { if (found[value].Count < maxPerClass && !found[value].Contains(obj)) found[value].Add(obj); }
      }
    });
    return found;
  }

  // System.Collections.Generic.List<T> of references: _items @0x10, _size @0x18; array data starts at +0x20.
  public List<long> ListItems(long list) {
    var items = new List<long>();
    if (list == 0) return items;
    long array = memory.Pointer(list + 0x10); int size = memory.Int(list + 0x18);
    if (array == 0 || size < 0 || size > 100000) return items;
    var raw = memory.Read(array + 0x20, size * 8);
    for (int i = 0; i < size; i++) { long item = BitConverter.ToInt64(raw, i * 8); if (item != 0) items.Add(item); }
    return items;
  }
}
