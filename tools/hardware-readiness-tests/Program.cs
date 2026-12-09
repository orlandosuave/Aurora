using System.Net;
using System.Net.Sockets;
using System.Buffers.Binary;
using AuroraDeviceManager.Devices.RGBNet.Implementations;

if (args.Length == 1 && args[0] == "--job-child")
{
    await Task.Delay(TimeSpan.FromMinutes(1));
    return;
}
int passed = 0;
void Check(bool value, string name) {
    if (!value) throw new Exception("FAIL: " + name);
    Console.WriteLine("PASS: " + name); passed++;
}
async Task Probe(string name, Action<byte[]> mutate, bool valid) {
    var listener = new TcpListener(IPAddress.Loopback, 0);
    listener.Start();
    try {
        int port = ((IPEndPoint)listener.LocalEndpoint).Port;
        Check(OpenRgbSdkReadiness.OwnsListener(port, Environment.ProcessId), name + " owned listener");
        Check(!OpenRgbSdkReadiness.OwnsListener(port, int.MaxValue), name + " rejects wrong owner");
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        var server = Task.Run(async () => {
            using var peer = await listener.AcceptTcpClientAsync(deadline.Token);
            var stream = peer.GetStream();
            byte[] request = new byte[20];
            await stream.ReadExactlyAsync(request, deadline.Token);
            if (!request.AsSpan(0,4).SequenceEqual("ORGB"u8) ||
                BinaryPrimitives.ReadUInt32LittleEndian(request.AsSpan(8)) != 40 ||
                BinaryPrimitives.ReadUInt32LittleEndian(request.AsSpan(12)) != 4 ||
                BinaryPrimitives.ReadUInt32LittleEndian(request.AsSpan(16)) != 6)
                throw new Exception("Invalid request");
            mutate(request);
            await stream.WriteAsync(request.AsMemory(0, 7), deadline.Token);
            await stream.WriteAsync(request.AsMemory(7), deadline.Token);
        });
        bool ok = true;
        try { await OpenRgbSdkReadiness.VerifyProtocolAsync(port, deadline.Token); }
        catch (InvalidDataException) { ok = false; }
        await server;
        Check(ok == valid, name + " protocol validation");
    } finally { listener.Stop(); }
}
await Probe("valid v6", _ => {}, true);
await Probe("invalid magic", p => p[0] = 0, false);
await Probe("invalid packet", p => p[8] = 1, false);
await Probe("oversized reply", p => p[12] = 255, false);
await Probe("invalid device", p => p[4] = 1, false);
await Probe("zero version", p => p[16] = 0, false);
var silent = new TcpListener(IPAddress.Loopback, 0);
silent.Start();
try {
    using var deadline = new CancellationTokenSource(TimeSpan.FromMilliseconds(300));
    try {
        await OpenRgbSdkReadiness.VerifyProtocolAsync(((IPEndPoint)silent.LocalEndpoint).Port, deadline.Token);
        throw new Exception("Silent server accepted");
    } catch (OperationCanceledException) { Check(true, "silent server cancels"); }
} finally { silent.Stop(); }
var engine = new ManagedOpenRgbEngine();
try {
    await engine.EnsureStartedAsync("missing-test.exe", Path.GetTempPath(), 0, CancellationToken.None);
    throw new Exception("Invalid port accepted");
} catch (ArgumentOutOfRangeException) { Check(true, "invalid port rejected"); }
engine.Stop();
var self = Environment.ProcessPath ?? throw new Exception("No executable path");
var childStart = new System.Diagnostics.ProcessStartInfo(self) { UseShellExecute = false, CreateNoWindow = true };
if (Path.GetFileNameWithoutExtension(self).Equals("dotnet", StringComparison.OrdinalIgnoreCase))
    childStart.ArgumentList.Add(typeof(ManagedEngineJob).Assembly.Location);
childStart.ArgumentList.Add("--job-child");
using (var child = System.Diagnostics.Process.Start(childStart) ?? throw new Exception("Cannot start mock child"))
{
    try
    {
        using (var job = new ManagedEngineJob())
        {
            job.Assign(child);
            Check(!child.HasExited, "mock child assigned");
        }
        Check(child.WaitForExit(5000), "job close terminates only assigned mock child");
    }
    finally { if (!child.HasExited) child.Kill(); }
}
Console.WriteLine($"PASS: {passed} assertions; no RGB hardware accessed");
