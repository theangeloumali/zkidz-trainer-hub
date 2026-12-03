using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace Hub.Core;

/// <summary>An x64 game process as the trainers see it; tests swap in a fake.</summary>
public interface IGameMemory {
  bool IsAlive { get; }
  int ProcessId { get; }
  long ModuleBase { get; }
  byte[] Read(long address, int size);
  bool Write(long address, byte[] bytes);
  /// <summary>Visits every private read-write heap chunk, spread across cores; visit must be thread-safe.</summary>
  void ScanHeapParallel(Action<long, byte[]> visit);
  void Close();
}

public static class GameMemoryExtensions {
  public static long Pointer(this IGameMemory memory, long address) { return BitConverter.ToInt64(memory.Read(address, 8), 0); }
  public static int Int(this IGameMemory memory, long address) { return BitConverter.ToInt32(memory.Read(address, 4), 0); }
  public static float Float(this IGameMemory memory, long address) { return BitConverter.ToSingle(memory.Read(address, 4), 0); }
  public static double Double(this IGameMemory memory, long address) { return BitConverter.ToDouble(memory.Read(address, 8), 0); }
  public static byte Byte(this IGameMemory memory, long address) { return memory.Read(address, 1)[0]; }
  public static string CString(this IGameMemory memory, long address) {
    if (address < 0x10000) return "";
    var bytes = memory.Read(address, 128); int end = Array.IndexOf(bytes, (byte)0);
    return Encoding.ASCII.GetString(bytes, 0, end < 0 ? 128 : end);
  }
  public static bool WriteInt(this IGameMemory memory, long address, int value) { return memory.Write(address, BitConverter.GetBytes(value)); }
  public static bool WriteFloat(this IGameMemory memory, long address, float value) { return memory.Write(address, BitConverter.GetBytes(value)); }
  public static bool WriteDouble(this IGameMemory memory, long address, double value) { return memory.Write(address, BitConverter.GetBytes(value)); }
  public static bool WriteByte(this IGameMemory memory, long address, byte value) { return memory.Write(address, new[] { value }); }
}

/// <summary>Reads and writes an x64 game process from outside (ReadProcessMemory/WriteProcessMemory).</summary>
public sealed class GameMemory : IGameMemory {
  [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(int access, bool inherit, int pid);
  [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr handle);
  [DllImport("kernel32.dll")] static extern bool ReadProcessMemory(IntPtr h, IntPtr address, byte[] buffer, IntPtr size, out IntPtr read);
  [DllImport("kernel32.dll")] static extern bool WriteProcessMemory(IntPtr h, IntPtr address, byte[] buffer, IntPtr size, out IntPtr written);
  [DllImport("kernel32.dll")] static extern IntPtr VirtualQueryEx(IntPtr h, IntPtr address, out MemoryInfo info, IntPtr size);

  [StructLayout(LayoutKind.Sequential)]
  struct MemoryInfo { public IntPtr BaseAddress, AllocationBase; public uint AllocationProtect, Pad1; public IntPtr RegionSize; public uint State, Protect, Type, Pad2; }

  const uint MemCommit = 0x1000, MemPrivate = 0x20000, PageReadWrite = 0x04, PageGuard = 0x100;
  readonly IntPtr handle;
  public readonly Process Game;

  GameMemory(Process game) { Game = game; handle = OpenProcess(0x0438, false, game.Id); }

  public static GameMemory? TryAttach(string processName) {
    var running = Process.GetProcessesByName(processName);
    return running.Length == 0 ? null : new GameMemory(running[0]);
  }

  public bool IsAlive { get { try { return !Game.HasExited; } catch { return false; } } }
  public int ProcessId => Game.Id;
  public long ModuleBase => (long)Game.MainModule!.BaseAddress;
  public void Close() { CloseHandle(handle); }

  public byte[] Read(long address, int size) {
    var buffer = new byte[size]; IntPtr read;
    ReadProcessMemory(handle, (IntPtr)address, buffer, (IntPtr)size, out read);
    return buffer;
  }

  public bool Write(long address, byte[] bytes) { IntPtr written; return WriteProcessMemory(handle, (IntPtr)address, bytes, (IntPtr)bytes.Length, out written); }

  // Yields readable chunks; privateReadWriteOnly limits the walk to the managed heap.
  public IEnumerable<KeyValuePair<long, byte[]>> Chunks(bool privateReadWriteOnly) {
    long address = 0x10000; var buffer = new byte[1 << 22];
    while (address < 0x7FFFFFFF0000) {
      MemoryInfo region;
      if (VirtualQueryEx(handle, (IntPtr)address, out region, (IntPtr)Marshal.SizeOf(typeof(MemoryInfo))) == IntPtr.Zero) yield break;
      long start = (long)region.BaseAddress, size = (long)region.RegionSize;
      bool wanted = privateReadWriteOnly
        ? region.State == MemCommit && region.Type == MemPrivate && region.Protect == PageReadWrite
        : region.State == MemCommit && (region.Protect & PageGuard) == 0 && (region.Protect & 0x66) != 0;
      if (wanted) {
        // overlap chunks by 64 bytes so nothing straddling a boundary is missed
        for (long offset = 0; offset < size; offset += buffer.Length - 64) {
          int length = (int)Math.Min(buffer.Length, size - offset); IntPtr read;
          if (!ReadProcessMemory(handle, (IntPtr)(start + offset), buffer, (IntPtr)length, out read)) continue;
          var copy = new byte[length]; Buffer.BlockCopy(buffer, 0, copy, 0, length);
          yield return new KeyValuePair<long, byte[]>(start + offset, copy);
        }
      }
      address = start + size;
    }
  }

  public void ScanHeapParallel(Action<long, byte[]> visit) {
    var regions = new List<KeyValuePair<long, long>>();
    long address = 0x10000;
    while (address < 0x7FFFFFFF0000) {
      MemoryInfo region;
      if (VirtualQueryEx(handle, (IntPtr)address, out region, (IntPtr)Marshal.SizeOf(typeof(MemoryInfo))) == IntPtr.Zero) break;
      long start = (long)region.BaseAddress, size = (long)region.RegionSize;
      if (region.State == MemCommit && region.Type == MemPrivate && region.Protect == PageReadWrite)
        for (long offset = 0; offset < size; offset += (1 << 22) - 64) regions.Add(new KeyValuePair<long, long>(start + offset, Math.Min(1 << 22, size - offset)));
      address = start + size;
    }
    Parallel.ForEach(regions, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(2, Environment.ProcessorCount / 2) }, chunk => {
      var buffer = new byte[chunk.Value]; IntPtr read;
      if (ReadProcessMemory(handle, (IntPtr)chunk.Key, buffer, (IntPtr)buffer.Length, out read)) visit(chunk.Key, buffer);
    });
  }

  public IEnumerable<long> RegionStarts() {
    long address = 0x10000;
    while (address < 0x7FFFFFFF0000) {
      MemoryInfo region;
      if (VirtualQueryEx(handle, (IntPtr)address, out region, (IntPtr)Marshal.SizeOf(typeof(MemoryInfo))) == IntPtr.Zero) yield break;
      if (region.State == MemCommit && (region.Protect & PageGuard) == 0 && (region.Protect & 0x66) != 0) yield return (long)region.BaseAddress;
      address = (long)region.BaseAddress + (long)region.RegionSize;
    }
  }
}
