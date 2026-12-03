using Hub.Core;
using Trainers.Gladius;

namespace Hub.Tests.Gladius;

/// <summary>A Gladius 1.18.3 process laid out at the offsets read from Gladius.pdb and checked live.</summary>
internal sealed class FakeGladius
{
    public const long ModuleBase = 0x140000000;
    public const uint Timestamp = 0x6a78519d, SizeOfImage = 0xcd2000;
    // DebugPanel::setVisible's call to WorldHUD::disableAchievements, and the 5-byte NOP that skips it
    public const long AchievementsCall = ModuleBase + 0xb2530;
    public static readonly byte[] AchievementsCallBytes = [0xe8, 0x8b, 0x9e, 0x03, 0x00], FiveByteNop = [0x0f, 0x1f, 0x44, 0x00, 0x00];
    public readonly FakeGameMemory Memory = new(ModuleBase);
    public long World = 0x20000000, You = 0x21000000, Ai = 0x21100000, YourResources = 0x22000000, AiResources = 0x22100000;
    public long YourFaction = 0x23000000, AiFaction = 0x23100000;
    public readonly List<long> Units = [];
    long nextUnit = 0x24000000;

    public FakeGladius(uint timestamp = Timestamp)
    {
        Memory.Poke(ModuleBase, "MZ"u8.ToArray());
        Memory.Poke(ModuleBase + 0x3c, BitConverter.GetBytes(0x100));
        Memory.Poke(ModuleBase + 0x100 + 8, BitConverter.GetBytes(timestamp));
        Memory.Poke(ModuleBase + 0x100 + 0x50, BitConverter.GetBytes(SizeOfImage));
        Memory.Poke(AchievementsCall, AchievementsCallBytes);
        BuildWorld(World);
        foreach (var (player, resources, faction) in new[] { (You, YourResources, YourFaction), (Ai, AiResources, AiFaction) })
        {
            Memory.PokePointer(player + 0x20, World);
            Memory.PokePointer(player + 0xc8, faction);
            Memory.PokePointer(player + 0x328, resources);
        }
        // Space Marines-style: requisitions, energy, influence and research; no food, ore or biomass
        foreach (int flag in new[] { 0x2c0, 0x210, 0x250, 0x2d0 }) { Memory.Poke(YourFaction + flag, [1]); Memory.Poke(AiFaction + flag, [1]); }
    }

    void BuildWorld(long world)
    {
        Memory.PokePointer(world, ModuleBase + 0x6e7bd8);
        Memory.Poke(world + 0x68, BitConverter.GetBytes(0)); // controller = players[0]
        long players = world + 0x5000, playerVector = world + 0x5100, units = world + 0x6000;
        Memory.PokePointer(world + 0x418, players);
        Memory.PokePointer(players + 8, playerVector);
        Memory.PokePointer(players + 0x10, playerVector + 16);
        Memory.PokePointer(playerVector, You);
        Memory.PokePointer(playerVector + 8, Ai);
        Memory.PokePointer(world + 0x520, units);
        WriteUnitVector();
    }

    void WriteUnitVector()
    {
        long units = World + 0x6000, vector = World + 0x6100;
        Memory.PokePointer(units + 8, vector);
        Memory.PokePointer(units + 0x10, vector + 8 * Units.Count);
        for (int index = 0; index < Units.Count; index++) Memory.PokePointer(vector + 8 * index, Units[index]);
    }

    /// <summary>A null slot, as the game's unit vector holds after a unit dies.</summary>
    public void AddEmptyUnitSlot()
    {
        Units.Add(0);
        WriteUnitVector();
    }

    public long AddUnit(long owner, double hitpoints = 16, double movement = 3, double actionPoints = 1, double morale = 10)
    {
        long unit = nextUnit;
        nextUnit += 0x1000;
        Memory.PokePointer(unit + 0xb8, owner);
        SetUnit(unit, hitpoints, movement, actionPoints, morale);
        Units.Add(unit);
        WriteUnitVector();
        return unit;
    }

    public void SetUnit(long unit, double hitpoints, double movement, double actionPoints, double morale)
    {
        Memory.PokeDouble(unit + 0x1a8, hitpoints);
        Memory.PokeDouble(unit + 0x1f0, movement);
        Memory.PokeDouble(unit + 0x100, actionPoints);
        Memory.PokeDouble(unit + 0x1e0, morale);
    }

    public bool AchievementsCallSkipped => Memory.Read(AchievementsCall, 5).SequenceEqual(FiveByteNop);
    public bool AchievementsCallIntact => Memory.Read(AchievementsCall, 5).SequenceEqual(AchievementsCallBytes);

    public double Hitpoints(long unit) => Memory.Double(unit + 0x1a8);
    public double Movement(long unit) => Memory.Double(unit + 0x1f0);
    public double ActionPoints(long unit) => Memory.Double(unit + 0x100);
    public double Morale(long unit) => Memory.Double(unit + 0x1e0);

    public static readonly Dictionary<string, int> ResourceOffsets = new()
    {
        ["biomass"] = 0x378, ["energy"] = 0x388, ["food"] = 0x398, ["influence"] = 0x3e8, ["ore"] = 0x3f8, ["requisitions"] = 0x418, ["research"] = 0x428,
    };

    public double Resource(long resources, string name) => Memory.Double(resources + ResourceOffsets[name]);
    public void SetResource(long resources, string name, double value) => Memory.PokeDouble(resources + ResourceOffsets[name], value);

    /// <summary>A new or loaded game: the old World is freed (vtable gone) and a new one built elsewhere.</summary>
    public void ReplaceWorld()
    {
        Memory.PokePointer(World, 0);
        World = 0x30000000;
        BuildWorld(World);
        foreach (long player in new[] { You, Ai }) Memory.PokePointer(player + 0x20, World);
    }
}
