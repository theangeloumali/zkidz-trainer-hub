using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using Hub.Core;

namespace Trainers.Gladius;

/// <summary>The running game's World, your player, your stockpiles and your units (offsets from Gladius.pdb).</summary>
internal sealed class GladiusGame(IGameMemory memory, GladiusBuild build)
{
    const int WorldControllerIndex = 0x68, WorldPlayers = 0x418, WorldUnits = 0x520, VectorBegin = 8, VectorEnd = 0x10;
    const int PlayerWorld = 0x20, PlayerFaction = 0xc8, PlayerResources = 0x328, UnitOwner = 0xb8;
    const int MaxPlayers = 16, MaxUnits = 100_000;
    public const int UnitActionPoints = 0x100, UnitHitpoints = 0x1a8, UnitMorale = 0x1e0, UnitMovement = 0x1f0;

    // Each stockpile (a double in PlayerResources) and the Faction byte its setter checks before writing it.
    static readonly (int Value, int FactionUses)[] Stockpiles =
        [(0x378, 0x1d9), (0x388, 0x210), (0x398, 0x220), (0x3e8, 0x250), (0x3f8, 0x290), (0x418, 0x2c0), (0x428, 0x2d0)];

    static readonly byte[] FiveByteNop = [0x0f, 0x1f, 0x44, 0x00, 0x00];
    readonly long worldVtable = memory.ModuleBase + build.WorldVtableRva, achievementsCall = memory.ModuleBase + build.AchievementsCallRva;
    long world;

    // a World being torn down keeps its vtable a moment after its players are gone
    public bool HasWorld => world != 0 && memory.Pointer(world) == worldVtable && Controller(world) != 0;

    /// <summary>One heap scan for the World vtable; a candidate counts only if its controller points back at it.</summary>
    public bool FindWorld()
    {
        var candidates = new ConcurrentBag<long>();
        memory.ScanHeapParallel((start, bytes) =>
        {
            var words = MemoryMarshal.Cast<byte, long>(bytes);
            for (int index = 0; index < words.Length; index++)
                if (words[index] == worldVtable) candidates.Add(start + 8L * index);
        });
        world = candidates.FirstOrDefault(candidate => Controller(candidate) != 0);
        return world != 0;
    }

    /// <summary>Skips the call that turns achievements off when the Debug Panel opens; bytes other than the known call are left alone.</summary>
    public void KeepAchievementsOn()
    {
        if (memory.Read(achievementsCall, 5).AsSpan().SequenceEqual(build.AchievementsCall)) memory.Write(achievementsCall, FiveByteNop);
    }

    public void RestoreAchievementsCheck()
    {
        if (memory.Read(achievementsCall, 5).AsSpan().SequenceEqual(FiveByteNop)) memory.Write(achievementsCall, build.AchievementsCall);
    }

    public void TopUpResources(double amount)
    {
        foreach (long stockpile in UsedStockpiles())
            if (memory.Double(stockpile) < amount / 2) memory.WriteDouble(stockpile, amount);
    }

    public void AddResources(double amount)
    {
        foreach (long stockpile in UsedStockpiles()) memory.WriteDouble(stockpile, memory.Double(stockpile) + amount);
    }

    public HashSet<long> YourUnits()
    {
        long player = Controller(world), units = player == 0 ? 0 : memory.Pointer(world + WorldUnits);
        var yours = new HashSet<long>();
        if (units == 0) return yours;
        foreach (long unit in Pointers(units, MaxUnits))
            if (unit != 0 && memory.Pointer(unit + UnitOwner) == player) yours.Add(unit);
        return yours;
    }

    IEnumerable<long> UsedStockpiles()
    {
        long player = Controller(world);
        long resources = player == 0 ? 0 : memory.Pointer(player + PlayerResources), faction = player == 0 ? 0 : memory.Pointer(player + PlayerFaction);
        if (resources == 0 || faction == 0) yield break;
        foreach (var stockpile in Stockpiles)
            if (memory.Byte(faction + stockpile.FactionUses) != 0) yield return resources + stockpile.Value;
    }

    // World::getController: players[controllerIndex], checked to point back at this World.
    long Controller(long candidate)
    {
        long players = candidate == 0 ? 0 : memory.Pointer(candidate + WorldPlayers);
        if (players == 0) return 0;
        var slots = Pointers(players, MaxPlayers);
        int index = memory.Int(candidate + WorldControllerIndex);
        if (index < 0 || index >= slots.Length) return 0;
        long player = slots[index];
        return player != 0 && memory.Pointer(player + PlayerWorld) == candidate ? player : 0;
    }

    // A std::vector of pointers (begin at +8, end at +0x10); empty when its size is implausible.
    ReadOnlySpan<long> Pointers(long vector, int max)
    {
        long begin = memory.Pointer(vector + VectorBegin), count = (memory.Pointer(vector + VectorEnd) - begin) / 8;
        if (count <= 0 || count > max) return ReadOnlySpan<long>.Empty;
        return MemoryMarshal.Cast<byte, long>(memory.Read(begin, (int)count * 8));
    }
}
