// SPDX-License-Identifier: GPL-2.0-or-later
using RazerHidResearch;
using System.Text.Json;

if (args.Length == 1 && args[0] == "inventory")
{
    // Paths identify particular peripherals. Omit from default diagnostic output.
    var devices = WindowsHid.Enumerate().Select(e => new { e.Vid, e.Pid, e.Interface, e.UsagePage, e.Usage, e.FeatureLength, e.Supported });
    Console.WriteLine(JsonSerializer.Serialize(devices));
    return 0;
}
if (args.Length != 2 || args[0] != "self-test")
{
    Console.Error.WriteLine("Usage: inventory | self-test <C++ fixture path>");
    return 2;
}
int count = 0;
void Check(bool value, string message)
{
    if (!value) throw new Exception("FAIL: " + message);
    count++;
}
void FixCrc(byte[] p) { p[89] = 0; for (int i = 3; i < 89; i++) p[89] ^= p[i]; }
var keyboard = new Endpoint("keyboard", 0x1532, 0x0203, 2, 1, 2, 91);
var mouse = new Endpoint("mouse", 0x1532, 0x0067, 0, 1, 2, 91);
Check(keyboard.Supported && mouse.Supported, "supported");
Check(!(keyboard with { Interface = 0 }).Supported, "wrong interface");
Check(!(mouse with { Usage = 6 }).Supported, "wrong usage");
Check(!(mouse with { FeatureLength = 90 }).Supported, "short feature report");
Check(WindowsHid.InterfaceNumber("hid#vid_1532&pid_0203&mi_02&col01#") == 2, "interface extraction");
Check(WindowsHid.InterfaceNumber("hid#vid_1532&pid_0203#") == -1, "no inferred interface");
Check(WindowsHid.Select([keyboard, mouse], keyboard.Pid) == keyboard, "selection");
try { WindowsHid.Select([keyboard, keyboard with { Path = "second" }], keyboard.Pid); throw new Exception("ambiguous accepted"); }
catch (InvalidOperationException) { count++; }
Check(WindowsHid.Select([keyboard, keyboard with { Path = "second" }], keyboard.Pid, "second").Path == "second", "explicit selection");
int fixtures = 0;
var frames = new Dictionary<ushort, List<byte[]>> { [keyboard.Pid] = [], [mouse.Pid] = [] };
foreach (string line in File.ReadLines(args[1]))
{
    string[] parts = line.Split(' ');
    var endpoint = parts[0] == "0203" ? keyboard : parts[0] == "0067" ? mouse : throw new Exception("Unknown fixture");
    byte[] report = Convert.FromHexString(parts[1]);
    Check(FramePolicy.IsVolatileFrame(endpoint, report), "C++ fixture");
    var wrong = (byte[])report.Clone(); wrong[89] ^= 1;
    Check(!FramePolicy.IsVolatileFrame(endpoint, wrong), "bad CRC");
    wrong = (byte[])report.Clone(); wrong[8] = 0xff; FixCrc(wrong);
    Check(!FramePolicy.IsVolatileFrame(endpoint, wrong), "unknown command");
    wrong = (byte[])report.Clone(); wrong[88] = 1; FixCrc(wrong);
    Check(!FramePolicy.IsVolatileFrame(endpoint, wrong), "unexpected trailing bytes");
    wrong = (byte[])report.Clone(); wrong[9] = 1; FixCrc(wrong);
    Check(!FramePolicy.IsVolatileFrame(endpoint, wrong), "persistent or invalid mode");
    frames[endpoint.Pid].Add(report);
    fixtures++;
}
Check(fixtures == 9, "fixture count");
foreach (var endpoint in new[] { keyboard, mouse })
{
    var reports = frames[endpoint.Pid].ToArray();
    Check(FramePolicy.IsCompleteFrame(endpoint, reports), "complete frame");
    Check(!FramePolicy.IsCompleteFrame(endpoint, reports[..^1]), "missing apply");
    Check(!FramePolicy.IsCompleteFrame(endpoint, reports.Reverse().ToArray()), "out of order");
    Check(!FramePolicy.IsCompleteFrame(endpoint, [.. reports, reports[0]]), "extra report");
}
Check(!(mouse with { FeatureLength = 92 }).Supported, "unknown report length");
Console.WriteLine($"PASS: {count} Windows HID policy assertions, {fixtures} C++ fixture reports. No HID writes.");
return 0;
