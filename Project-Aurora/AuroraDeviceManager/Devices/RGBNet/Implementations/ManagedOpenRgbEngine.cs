using System.Diagnostics;
using System.Net;
using System.Net.Sockets;

namespace AuroraDeviceManager.Devices.RGBNet.Implementations;

// Own only the child we start. External OpenRGB mode remains available separately.
internal sealed class ManagedOpenRgbEngine
{
    private readonly object _gate = new();
    private Process? _child;
    private ManagedEngineJob? _job;
    private int _port;
    private bool _ready;

    internal async Task EnsureStartedAsync(string executable, string configDirectory, int port,
        CancellationToken cancellationToken)
    {
        if (port is < 1024 or > 65535)
            throw new ArgumentOutOfRangeException(nameof(port));

        Process child;
        lock (_gate)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (_child is { HasExited: false } && _port == port)
            {
                if (!_ready)
                    throw new InvalidOperationException("Bundled OpenRGB startup is already in progress.");
                if (!OpenRgbSdkReadiness.OwnsListener(port, _child.Id))
                    throw new InvalidOperationException("Bundled OpenRGB no longer owns its SDK listener.");
                return;
            }
            Stop();
            if (!File.Exists(executable))
                throw new FileNotFoundException("Bundled OpenRGB engine is missing.", executable);

            // A different port is not sufficient to avoid duplicate hardware access.
            var external = Process.GetProcessesByName("OpenRGB");
            try
            {
                if (external.Length != 0)
                    throw new InvalidOperationException("Close external OpenRGB before using the bundled engine.");
            }
            finally
            {
                foreach (var process in external)
                    process.Dispose();
            }

            // Fail rather than attaching to a service on an occupied SDK endpoint.
            using (var probe = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp))
            {
                probe.ExclusiveAddressUse = true;
                probe.Bind(new IPEndPoint(IPAddress.Loopback, port));
            }

            Directory.CreateDirectory(configDirectory);
            var start = new ProcessStartInfo(executable)
            {
                WorkingDirectory = Path.GetDirectoryName(executable)!,
                UseShellExecute = false,
                CreateNoWindow = true
            };
            foreach (var argument in new[] { "--server", "--server-host", "127.0.0.1",
                         "--server-port", port.ToString(System.Globalization.CultureInfo.InvariantCulture),
                         "--nodetect", "--noautoconnect", "--config", configDirectory })
                start.ArgumentList.Add(argument);
            _job = new ManagedEngineJob();
            try
            {
                child = Process.Start(start) ?? throw new InvalidOperationException("Could not start OpenRGB engine.");
                _child = child;
                _job.Assign(child);
                _port = port;
                _ready = false;
            }
            catch
            {
                Stop();
                throw;
            }
        }

        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(TimeSpan.FromSeconds(30));
            while (true)
            {
                timeout.Token.ThrowIfCancellationRequested();
                lock (_gate)
                {
                    if (_child != child || child.HasExited)
                        throw new InvalidOperationException("Bundled OpenRGB engine exited before SDK readiness.");
                }

                try
                {
                    if (!OpenRgbSdkReadiness.OwnsListener(port, child.Id))
                    {
                        await Task.Delay(250, timeout.Token);
                        continue;
                    }
                    await OpenRgbSdkReadiness.VerifyProtocolAsync(port, timeout.Token);
                    lock (_gate)
                    {
                        if (_child != child || child.HasExited ||
                            !OpenRgbSdkReadiness.OwnsListener(port, child.Id))
                            throw new InvalidOperationException("Bundled OpenRGB lost SDK ownership during startup.");
                        _ready = true;
                    }
                    return;
                }
                catch (SocketException)
                {
                    await Task.Delay(250, timeout.Token);
                }
            }
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            lock (_gate)
            {
                if (_child == child)
                    Stop();
            }
            throw new TimeoutException("Bundled OpenRGB SDK did not become ready within 30 seconds.");
        }
        catch
        {
            lock (_gate)
            {
                if (_child == child)
                    Stop();
            }
            throw;
        }
    }

    internal void Stop()
    {
        lock (_gate)
        {
            var child = _child;
            _ready = false;
            if (child == null)
            {
                _job?.Dispose();
                _job = null;
                return;
            }
            try
            {
                if (!child.HasExited)
                {
                    child.Kill(entireProcessTree: true);
                    if (!child.WaitForExit(5000))
                        throw new TimeoutException("Bundled OpenRGB engine did not exit.");
                }
            }
            catch (InvalidOperationException) when (child.HasExited)
            {
                // Exited between the state check and the kill.
            }
            finally
            {
                // Retain ownership if termination failed; never start a second writer.
                if (child.HasExited)
                {
                    _child = null;
                    child.Dispose();
                    _job?.Dispose();
                    _job = null;
                }
            }
        }
    }
}
