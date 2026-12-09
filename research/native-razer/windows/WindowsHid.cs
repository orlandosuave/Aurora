// SPDX-License-Identifier: GPL-2.0-or-later
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using Microsoft.Win32.SafeHandles;

namespace RazerHidResearch;

internal sealed record Endpoint(string Path, ushort Vid, ushort Pid, int Interface, ushort UsagePage, ushort Usage, ushort FeatureLength)
{
    internal bool Supported => Vid == 0x1532 && UsagePage == 1 && Usage == 2 && FeatureLength == 91 &&
        ((Pid == 0x0203 && Interface == 2) || (Pid == 0x0067 && Interface == 0));
}

internal static class WindowsHid
{
    private const uint Present = 2, DeviceInterface = 16, OpenExisting = 3;
    private const uint ReadWrite = 0xc0000000, ShareReadWrite = 3;
    private const int NoMoreItems = 259, InsufficientBuffer = 122;
    private const int HidSuccess = 0x00110000;
    private static readonly IntPtr Invalid = new(-1);
    [StructLayout(LayoutKind.Sequential)]
    private struct InterfaceData
    {
        internal int Size;
        internal Guid ClassGuid;
        internal int Flags;
        internal IntPtr Reserved;
    }
    [StructLayout(LayoutKind.Sequential)]
    private struct Attributes
    {
        internal int Size;
        internal ushort Vendor, Product, Version;
    }

    [DllImport("hid.dll")] private static extern void HidD_GetHidGuid(out Guid guid);
    [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr SetupDiGetClassDevs(ref Guid guid, IntPtr enumerator, IntPtr parent, uint flags);
    [DllImport("setupapi.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetupDiEnumDeviceInterfaces(IntPtr info, IntPtr device, ref Guid guid, uint index, ref InterfaceData data);
    [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetupDiGetDeviceInterfaceDetail(IntPtr info, ref InterfaceData data, IntPtr detail,
        int size, out int required, IntPtr device);
    [DllImport("setupapi.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetupDiDestroyDeviceInfoList(IntPtr info);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern SafeFileHandle CreateFile(string path, uint access, uint share, IntPtr security, uint disposition, uint flags, IntPtr template);
    [DllImport("hid.dll")]
    [return: MarshalAs(UnmanagedType.U1)]
    private static extern bool HidD_GetAttributes(SafeFileHandle handle, ref Attributes attributes);
    [DllImport("hid.dll")]
    [return: MarshalAs(UnmanagedType.U1)]
    private static extern bool HidD_GetPreparsedData(SafeFileHandle handle, out IntPtr data);
    [DllImport("hid.dll")]
    [return: MarshalAs(UnmanagedType.U1)]
    private static extern bool HidD_FreePreparsedData(IntPtr data);
    [DllImport("hid.dll")]
    private static extern int HidP_GetCaps(IntPtr preparsed, IntPtr caps);
    [DllImport("hid.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.U1)]
    private static extern bool HidD_SetFeature(SafeFileHandle handle, byte[] report, int length);

    internal static int InterfaceNumber(string path)
    {
        var match = Regex.Match(path, @"&mi_([0-9a-f]{2})(?=[&#])", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        return match.Success ? Convert.ToInt32(match.Groups[1].Value, 16) : -1;
    }
    private static Endpoint? Inspect(SafeFileHandle handle, string path)
    {
        var attributes = new Attributes { Size = Marshal.SizeOf<Attributes>() };
        if (handle.IsInvalid || !HidD_GetAttributes(handle, ref attributes) ||
            attributes.Vendor != 0x1532 || attributes.Product is not (0x0203 or 0x0067))
            return null;
        if (!HidD_GetPreparsedData(handle, out var preparsed)) return null;
        var caps = Marshal.AllocHGlobal(64);
        try
        {
            if (HidP_GetCaps(preparsed, caps) != HidSuccess) return null;
            return new(path, attributes.Vendor, attributes.Product, InterfaceNumber(path),
                (ushort)Marshal.ReadInt16(caps, 2), (ushort)Marshal.ReadInt16(caps, 0),
                (ushort)Marshal.ReadInt16(caps, 8));
        }
        finally { Marshal.FreeHGlobal(caps); HidD_FreePreparsedData(preparsed); }
    }

    // Zero desired access, shared handle; no feature reports or writes.
    internal static List<Endpoint> Enumerate()
    {
        HidD_GetHidGuid(out var guid);
        var set = SetupDiGetClassDevs(ref guid, IntPtr.Zero, IntPtr.Zero, Present | DeviceInterface);
        if (set == Invalid) throw new Win32Exception(Marshal.GetLastWin32Error());
        var result = new List<Endpoint>();
        try
        {
            for (uint index = 0; ; index++)
            {
                var data = new InterfaceData { Size = Marshal.SizeOf<InterfaceData>() };
                if (!SetupDiEnumDeviceInterfaces(set, IntPtr.Zero, ref guid, index, ref data))
                {
                    int error = Marshal.GetLastWin32Error();
                    if (error == NoMoreItems) break;
                    throw new Win32Exception(error);
                }
                if (SetupDiGetDeviceInterfaceDetail(set, ref data, IntPtr.Zero, 0, out int size, IntPtr.Zero) ||
                    Marshal.GetLastWin32Error() != InsufficientBuffer || size < 8 || size > 65536)
                    throw new InvalidOperationException("Invalid HID detail buffer.");
                var detail = Marshal.AllocHGlobal(size);
                try
                {
                    Marshal.WriteInt32(detail, IntPtr.Size == 8 ? 8 : 6);
                    if (!SetupDiGetDeviceInterfaceDetail(set, ref data, detail, size, out _, IntPtr.Zero))
                        throw new Win32Exception(Marshal.GetLastWin32Error());
                    var path = Marshal.PtrToStringUni(IntPtr.Add(detail, 4)) ?? "";
                    if (!path.Contains("vid_1532", StringComparison.OrdinalIgnoreCase)) continue;
                    using var handle = CreateFile(path, 0, ShareReadWrite, IntPtr.Zero, OpenExisting, 0, IntPtr.Zero);
                    if (Inspect(handle, path) is { } endpoint) result.Add(endpoint);
                }
                finally { Marshal.FreeHGlobal(detail); }
            }
        }
        finally { SetupDiDestroyDeviceInfoList(set); }
        return result;
    }
    internal static Endpoint Select(IEnumerable<Endpoint> endpoints, ushort pid, string? path = null)
    {
        var candidates = endpoints.Where(e => e.Supported && e.Pid == pid &&
            (path is null || string.Equals(path, e.Path, StringComparison.OrdinalIgnoreCase))).ToArray();
        return candidates.Length == 1 ? candidates[0] : throw new InvalidOperationException("Missing or ambiguous supported HID endpoint.");
    }

    // Deliberately unreachable from the research CLI. A future broker must
    // arbitrate ownership across providers before calling this method.
    internal static ExclusiveSession OpenExclusive(Endpoint endpoint)
    {
        if (!endpoint.Supported) throw new InvalidOperationException("Unsupported endpoint.");
        var handle = CreateFile(endpoint.Path, ReadWrite, 0, IntPtr.Zero, OpenExisting, 0, IntPtr.Zero);
        try
        {
            if (handle.IsInvalid) throw new Win32Exception(Marshal.GetLastWin32Error());
            if (Inspect(handle, endpoint.Path) != endpoint) throw new InvalidOperationException("HID identity changed.");
            return new ExclusiveSession(handle, endpoint);
        }
        catch { handle.Dispose(); throw; }
    }

    // Bind the verified handle and endpoint together. No arbitrary caller handles
    // or endpoint substitution. The executable has no route to open this session.
    internal sealed class ExclusiveSession : IDisposable
    {
        private readonly SafeFileHandle handle;
        private readonly Endpoint endpoint;
        private readonly object gate = new();
        private bool disposed;
        internal ExclusiveSession(SafeFileHandle handle, Endpoint endpoint)
        {
            if (Inspect(handle, endpoint.Path) != endpoint)
                throw new InvalidOperationException("HID handle identity not verified.");
            this.handle = handle;
            this.endpoint = endpoint;
        }
        internal void WriteFrame(IReadOnlyList<byte[]> reports)
        {
            lock (gate)
            {
                ObjectDisposedException.ThrowIf(disposed, this);
                // Copy before validation to prevent the caller mutating a report
                // while the device is being updated.
                var frame = reports.Select(p => (byte[])p.Clone()).ToArray();
                if (!FramePolicy.IsCompleteFrame(endpoint, frame))
                    throw new InvalidOperationException("Invalid or incomplete volatile RGB frame.");
                try
                {
                    foreach (var report in frame)
                    {
                        Thread.Sleep(1);
                        if (!HidD_SetFeature(handle, report, report.Length))
                            throw new Win32Exception(Marshal.GetLastWin32Error());
                    }
                }
                catch { Dispose(); throw; }
            }
        }
        public void Dispose()
        {
            lock (gate)
            {
                if (disposed) return;
                disposed = true;
                handle.Dispose();
            }
        }
    }
}
