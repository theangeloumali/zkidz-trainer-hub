using System.Buffers.Binary;
using System.Runtime.InteropServices;

namespace Hub.Core;

/// <summary>One socket a process owns; State is the MIB_TCP_STATE (0 for UDP), RemotePort 0 when unconnected.</summary>
public sealed record NetworkEndpoint(bool IsTcp, int State, int RemotePort)
{
    public const int TcpListen = 2;
    public const int TcpEstablished = 5;
}

/// <summary>Local, read-only check of the OS socket tables for endpoints owned by a pid.</summary>
public static class NetworkEndpoints
{
    private delegate int TableQuery(byte[]? table, ref int size, bool order, int addressFamily, int tableClass, int reserved);

    private const int ErrorInsufficientBuffer = 122;
    private const int AfInet = 2, AfInet6 = 23, TcpTableOwnerPidAll = 5, UdpTableOwnerPid = 1;

    // Row layouts of MIB_TCPROW_OWNER_PID, MIB_TCP6ROW_OWNER_PID, MIB_UDPROW_OWNER_PID, MIB_UDP6ROW_OWNER_PID (-1 = no such field).
    private static readonly (TableQuery Query, int Family, int TableClass, int RowSize, int PidOffset, int StateOffset, int RemotePortOffset)[] Tables =
    [
        (GetExtendedTcpTable, AfInet, TcpTableOwnerPidAll, 24, 20, 0, 16),
        (GetExtendedTcpTable, AfInet6, TcpTableOwnerPidAll, 56, 52, 48, 44),
        (GetExtendedUdpTable, AfInet, UdpTableOwnerPid, 12, 8, -1, -1),
        (GetExtendedUdpTable, AfInet6, UdpTableOwnerPid, 28, 24, -1, -1),
    ];

    /// <summary>True when the pid owns any TCP or UDP endpoint; null when a table query failed.</summary>
    public static bool? OwnsAny(int processId) => List(processId) is { } endpoints ? endpoints.Count > 0 : null;

    /// <summary>Every endpoint the pid owns; null when a table query failed.</summary>
    public static IReadOnlyList<NetworkEndpoint>? List(int processId)
    {
        var endpoints = new List<NetworkEndpoint>();
        foreach (var table in Tables)
        {
            byte[]? rows = ReadTable(table.Query, table.Family, table.TableClass);
            if (rows is null)
                return null;
            AddOwned(rows, table.RowSize, table.PidOffset, table.StateOffset, table.RemotePortOffset, processId, endpoints);
        }
        return endpoints;
    }

    private static byte[]? ReadTable(TableQuery query, int family, int tableClass)
    {
        int size = 0;
        if (query(null, ref size, false, family, tableClass, 0) != ErrorInsufficientBuffer)
            return null;
        // The table can grow between the size probe and the read, so retry a few times.
        for (int attempt = 0; attempt < 4; attempt++)
        {
            var buffer = new byte[size];
            int result = query(buffer, ref size, false, family, tableClass, 0);
            if (result == 0)
                return buffer;
            if (result != ErrorInsufficientBuffer)
                return null;
        }
        return null;
    }

    private static void AddOwned(ReadOnlySpan<byte> table, int rowSize, int pidOffset, int stateOffset, int remotePortOffset, int processId, List<NetworkEndpoint> endpoints)
    {
        if (table.Length < 4)
            return;
        long rows = Math.Min(BinaryPrimitives.ReadUInt32LittleEndian(table), (table.Length - 4) / rowSize);
        for (int row = 0; row < rows; row++)
        {
            var record = table.Slice(4 + row * rowSize, rowSize);
            if (BinaryPrimitives.ReadInt32LittleEndian(record[pidOffset..]) != processId)
                continue;
            bool isTcp = stateOffset >= 0;
            // Ports sit in network byte order in the low two bytes of their DWORD.
            endpoints.Add(new NetworkEndpoint(
                isTcp,
                isTcp ? BinaryPrimitives.ReadInt32LittleEndian(record[stateOffset..]) : 0,
                isTcp ? BinaryPrimitives.ReadUInt16BigEndian(record[remotePortOffset..]) : 0));
        }
    }

    [DllImport("iphlpapi.dll"), DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern int GetExtendedTcpTable(byte[]? table, ref int size, bool order, int addressFamily, int tableClass, int reserved);

    [DllImport("iphlpapi.dll"), DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern int GetExtendedUdpTable(byte[]? table, ref int size, bool order, int addressFamily, int tableClass, int reserved);
}
