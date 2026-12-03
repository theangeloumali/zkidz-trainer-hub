using Hub.Core;

namespace Hub.Tests.Gladius;

/// <summary>A sparse x64 address space: unwritten bytes read as zero, every written page is "heap".</summary>
internal sealed class FakeGameMemory(long moduleBase) : IGameMemory
{
    const int PageSize = 0x1000;
    readonly Dictionary<long, byte[]> pages = [];

    public bool IsAlive { get; set; } = true;
    public bool Closed { get; private set; }
    public int ProcessId => 4242;
    public long ModuleBase => moduleBase;
    public int Writes { get; private set; }

    public byte[] Read(long address, int size)
    {
        var result = new byte[size];
        for (int index = 0; index < size; index++)
            if (pages.TryGetValue((address + index) & ~(long)(PageSize - 1), out var page))
                result[index] = page[(address + index) & (PageSize - 1)];
        return result;
    }

    public bool Write(long address, byte[] bytes)
    {
        Writes++;
        Poke(address, bytes);
        return true;
    }

    /// <summary>Test setup writes; not counted as trainer writes.</summary>
    public void Poke(long address, byte[] bytes)
    {
        for (int index = 0; index < bytes.Length; index++)
        {
            long pageStart = (address + index) & ~(long)(PageSize - 1);
            if (!pages.TryGetValue(pageStart, out var page)) pages[pageStart] = page = new byte[PageSize];
            page[(address + index) & (PageSize - 1)] = bytes[index];
        }
    }

    public void PokePointer(long address, long value) => Poke(address, BitConverter.GetBytes(value));
    public void PokeDouble(long address, double value) => Poke(address, BitConverter.GetBytes(value));

    public void ScanHeapParallel(Action<long, byte[]> visit)
    {
        foreach (var page in pages.Where(page => page.Key >= 0x10000000 && page.Key < moduleBase)) visit(page.Key, (byte[])page.Value.Clone());
    }

    public void Close() => Closed = true;
}
