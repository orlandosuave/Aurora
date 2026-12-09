using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;

namespace AuroraDeviceManager.Devices.RGBNet.Implementations;

// OpenRGB SDK v6: ORGB, device ID, packet ID 40, size, protocol version.
// No discovery or controller writes are issued by this probe.
internal static class OpenRgbSdkReadiness
{
    private const int HeaderSize = 16;
    private const uint VersionPacket = 40;
    private const uint ProtocolVersion = 6;

    [DllImport("iphlpapi.dll")]
    private static extern uint GetExtendedTcpTable(IntPtr table, ref int size,
        [MarshalAs(UnmanagedType.Bool)] bool order, int family, int tableClass, uint reserved);

    internal static bool OwnsListener(int port, int pid)
    {
        if (!OperatingSystem.IsWindows())
            throw new PlatformNotSupportedException("Managed SDK ownership requires Windows.");
        int size = 0;
        const uint InsufficientBuffer = 122;
        const int AfInet = 2, OwnerPidListener = 3, RowSize = 24;
        if (GetExtendedTcpTable(IntPtr.Zero, ref size, false, AfInet, OwnerPidListener, 0) != InsufficientBuffer)
            throw new InvalidOperationException("Cannot size Windows TCP owner table.");
        for (int attempt = 0; attempt < 4; attempt++)
        {
            if (size < 4 || size > 64 * 1024 * 1024)
                throw new InvalidOperationException("Invalid TCP owner table size.");
            int capacity = size;
            var table = Marshal.AllocHGlobal(capacity);
            try
            {
                uint result = GetExtendedTcpTable(table, ref size, false, AfInet, OwnerPidListener, 0);
                if (result == InsufficientBuffer)
                    continue;
                if (result != 0)
                    throw new InvalidOperationException($"Cannot read Windows TCP owner table: {result}.");
                int count = Marshal.ReadInt32(table);
                if (count < 0 || count > (capacity - 4) / RowSize)
                    throw new InvalidOperationException("Invalid TCP owner table rows.");
                for (int i = 0; i < count; i++)
                {
                    int row = 4 + i * RowSize;
                    // MIB_TCPROW_OWNER_PID: state, local address/port, remote address/port, PID.
                    int address = Marshal.ReadInt32(table, row + 4);
                    int localPort = (ushort)IPAddress.NetworkToHostOrder((short)Marshal.ReadInt32(table, row + 8));
                    if (address == 0x0100007f && localPort == port &&
                        Marshal.ReadInt32(table, row + 20) == pid)
                        return true;
                }
                return false;
            }
            finally { Marshal.FreeHGlobal(table); }
        }
        throw new InvalidOperationException("Windows TCP owner table changed repeatedly.");
    }

    internal static async Task VerifyProtocolAsync(int port, CancellationToken token)
    {
        using var client = new TcpClient(AddressFamily.InterNetwork);
        await client.ConnectAsync(IPAddress.Loopback, port, token);
        using var stream = client.GetStream();
        byte[] request = new byte[HeaderSize + 4];
        "ORGB"u8.CopyTo(request);
        BinaryPrimitives.WriteUInt32LittleEndian(request.AsSpan(8), VersionPacket);
        BinaryPrimitives.WriteUInt32LittleEndian(request.AsSpan(12), 4);
        BinaryPrimitives.WriteUInt32LittleEndian(request.AsSpan(16), ProtocolVersion);
        await stream.WriteAsync(request, token);
        byte[] header = new byte[HeaderSize];
        await stream.ReadExactlyAsync(header, token);
        if (!header.AsSpan(0, 4).SequenceEqual("ORGB"u8) ||
            BinaryPrimitives.ReadUInt32LittleEndian(header.AsSpan(4)) != 0 ||
            BinaryPrimitives.ReadUInt32LittleEndian(header.AsSpan(8)) != VersionPacket ||
            BinaryPrimitives.ReadUInt32LittleEndian(header.AsSpan(12)) != 4)
            throw new InvalidDataException("Unexpected OpenRGB SDK version reply.");
        byte[] payload = new byte[4];
        await stream.ReadExactlyAsync(payload, token);
        uint version = BinaryPrimitives.ReadUInt32LittleEndian(payload);
        if (version == 0)
            throw new InvalidDataException("Invalid OpenRGB SDK version.");
    }
}
