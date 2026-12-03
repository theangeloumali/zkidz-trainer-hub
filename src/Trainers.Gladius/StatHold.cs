using Hub.Core;

namespace Trainers.Gladius;

/// <summary>Keeps one unit stat at the highest value seen, so damage or spent points come straight back.</summary>
internal sealed class StatHold(int offset)
{
    readonly Dictionary<long, double> highest = [];

    public void Apply(IGameMemory memory, HashSet<long> units)
    {
        foreach (long unit in units)
        {
            double current = memory.Double(unit + offset);
            if (highest.TryGetValue(unit, out double best) && current < best) memory.WriteDouble(unit + offset, best);
            else highest[unit] = current;
        }
        // a freed unit's address can be reused by a new unit, which must not inherit the old value;
        // every current unit is a key by now, so extra keys exist only when the counts differ
        if (highest.Count > units.Count)
            foreach (long gone in highest.Keys.Where(unit => !units.Contains(unit)).ToList()) highest.Remove(gone);
    }

    public void Clear() => highest.Clear();
}
