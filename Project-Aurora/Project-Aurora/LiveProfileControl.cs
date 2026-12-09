using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Drawing;
using System.IO;
using System.IO.Pipes;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using AuroraRgb.EffectsEngine;
using Common.Devices;
using AuroraRgb.Settings;
using AuroraRgb.Settings.Layers;
using AuroraRgb.Utils.Json;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Application = AuroraRgb.Profiles.Application;

namespace AuroraRgb;

// Separate from the legacy unauthenticated, inbound-only game/lifecycle pipe.
internal sealed class LiveProfileControl : IDisposable
{
    internal const string PipeName = "Aurora.LiveProfiles.v1";
    private const int MaximumRequestBytes = 4 * 1024 * 1024;
    private readonly CancellationTokenSource _stop = new();
    private Task? _listener;
    private readonly UTF8Encoding _utf8 = new(false, true);

    internal void Start()
    {
        if (_listener == null)
            _listener = Task.Run(() => Listen(_stop.Token));
    }

    public void Dispose() => _stop.Cancel();

    private async Task Listen(CancellationToken stop)
    {
        while (!stop.IsCancellationRequested)
        {
            try
            {
                using var pipe = new NamedPipeServerStream(PipeName, PipeDirection.InOut, 1,
                    PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
                await pipe.WaitForConnectionAsync(stop);
                using var deadline = CancellationTokenSource.CreateLinkedTokenSource(stop);
                deadline.CancelAfter(TimeSpan.FromSeconds(30));
                JObject reply;
                try
                {
                    var raw = await ReadRequest(pipe, deadline.Token);
                    var request = ParseObject(raw);
                    reply = await App.Current.Dispatcher.InvokeAsync(() => Execute(request),
                        System.Windows.Threading.DispatcherPriority.Normal, deadline.Token).Task;
                }
                catch (Exception ex) when (!stop.IsCancellationRequested)
                {
                    reply = Error(ex is JsonException or InvalidDataException or ArgumentException or InvalidOperationException
                        ? ex.Message : "Profile operation failed; consult Aurora logs.");
                    Global.logger.Warning(ex, "Live profile request failed");
                }
                var response = _utf8.GetBytes(reply.ToString(Formatting.None) + "\n");
                await pipe.WriteAsync(response, deadline.Token);
                await pipe.FlushAsync(deadline.Token);
            }
            catch (OperationCanceledException) when (stop.IsCancellationRequested) { break; }
            catch (Exception ex) when (!stop.IsCancellationRequested)
            {
                Global.logger.Warning(ex, "Live profile pipe connection ended");
                await Task.Delay(100, stop);
            }
        }
    }

    private async Task<string> ReadRequest(Stream input, CancellationToken token)
    {
        using var bytes = new MemoryStream();
        var buffer = new byte[8192];
        while (true)
        {
            var count = await input.ReadAsync(buffer, token);
            if (count == 0) throw new InvalidDataException("Incomplete request.");
            var newline = Array.IndexOf(buffer, (byte)'\n', 0, count);
            var n = newline < 0 ? count : newline;
            if (bytes.Length + n > MaximumRequestBytes) throw new InvalidDataException("Request too large.");
            bytes.Write(buffer, 0, n);
            if (newline >= 0) return _utf8.GetString(bytes.ToArray());
        }
    }

    private static JObject ParseObject(string json)
    {
        using var reader = new JsonTextReader(new StringReader(json)) { MaxDepth = 64, DateParseHandling = DateParseHandling.None };
        var result = JObject.Load(reader, new JsonLoadSettings { DuplicatePropertyNameHandling = DuplicatePropertyNameHandling.Error });
        if (reader.Read()) throw new InvalidDataException("Trailing request content.");
        return result;
    }

    private static JObject Error(string message) => new() { ["ok"] = false, ["error"] = message };

    private static JObject Execute(JObject request)
    {
        var verb = (string?)request["command"];
        if (verb == "applications")
        {
            var manager = Global.LightingStateManager?.ApplicationManager
                ?? throw new InvalidOperationException("Application manager unavailable.");
            return new JObject
            {
                ["ok"] = true,
                ["applications"] = new JArray(manager.Events.Values.OrderBy(a => a.Config.ID, StringComparer.Ordinal)
                    .Select(a => new JObject { ["id"] = a.Config.ID, ["name"] = a.Config.Name,
                        ["initialized"] = a.Initialized, ["enabled"] = a.IsEnabled,
                        ["overlayEnabled"] = a.IsOverlayEnabled }))
            };
        }
        if (verb == "settings-list" || verb == "settings-get" || verb == "settings-set")
            return BrightnessSettings(request, verb);
        if (verb == "keys-list")
            return new JObject { ["ok"] = true, ["keys"] = new JArray(Enum.GetNames<DeviceKeys>().Where(n => n != "NONE")) };
        var appId = (string?)request["application"];
        if (string.IsNullOrWhiteSpace(appId) || appId.Length > 128)
            throw new InvalidDataException("Explicit application required.");
        var app = Global.LightingStateManager?.ApplicationManager.GetProfileFromAppId(appId)
            ?? throw new InvalidOperationException("Application unavailable.");
        if (!app.Initialized || app.Disposed || app.Profile == null)
            throw new InvalidOperationException("Application not initialized.");
        if (verb == "list")
            return new JObject
            {
                ["ok"] = true, ["application"] = app.Config.ID,
                ["activeId"] = Id(app.Profile),
                ["profiles"] = new JArray(app.Profiles.Select(p => new JObject
                {
                    ["id"] = Id(p), ["name"] = p.ProfileName,
                    ["active"] = ReferenceEquals(app.Profile, p)
                }))
            };
        if (verb == "effects")
            return new JObject
            {
                ["ok"] = true, ["application"] = app.Config.ID,
                ["effects"] = new JArray(app.AllowedLayers.Select(l => l.Type)
                    .Where(t => IsBuiltInHandler(app, t))
                    .Select(t => t.FullName + ", AuroraRgb")
                    .Distinct().OrderBy(n => n, StringComparer.Ordinal))
            };
        if (verb == "profile-create")
        {
            var name = ReadName(request);
            if (name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || name.EndsWith('.') || name.EndsWith(' '))
                throw new InvalidDataException("Invalid profile filename.");
            if (app.Profiles.Any(p => string.Equals(p.ProfileName, name, StringComparison.OrdinalIgnoreCase)))
                throw new InvalidDataException("Profile name already exists.");
            var created = app.AddNewProfile(name) ?? throw new InvalidOperationException("Profile creation failed.");
            var response = Describe(app, created, false);
            response["persistence"] = "native-save-requested";
            return response;
        }
        if (verb == "application-inspect" || verb == "application-enable" || verb == "application-overlay")
        {
            var settings = app.Settings ?? throw new InvalidOperationException("Application settings unavailable.");
            if (verb != "application-inspect")
            {
                if (request["enabled"]?.Type != JTokenType.Boolean)
                    throw new InvalidDataException("Boolean enabled required.");
                if (verb == "application-enable") settings.IsEnabled = (bool)request["enabled"]!;
                else settings.IsOverlayEnabled = (bool)request["enabled"]!;
            }
            return new JObject { ["ok"] = true, ["application"] = app.Config.ID,
                ["enabled"] = settings.IsEnabled, ["overlayEnabled"] = settings.IsOverlayEnabled,
                ["hidden"] = settings.Hidden, ["persistence"] = verb == "application-inspect" ? "not-requested" : "native-change-notification" };
        }
        if (verb == "inspect" || verb == "profile-rename" || verb == "profile-export" || verb == "profile-clone" || verb == "layers" || verb == "layer-rename" ||
            verb == "layer-enable" || verb == "layer-move" || verb == "layer-add" ||
            verb == "layer-opacity" || verb == "layer-color" || verb == "layer-duplicate" || verb == "layer-remove" ||
            verb == "layer-keys" || verb == "layer-exclusions" || verb == "layer-secondary" ||
            verb == "layer-render-mode" || verb == "layer-speed")
        {
            var id = (string?)request["id"];
            var targetProfile = app.Profiles.SingleOrDefault(p => string.Equals(Id(p), id, StringComparison.OrdinalIgnoreCase))
                ?? throw new InvalidDataException("Explicit valid profile ID required.");
            if (verb == "inspect")
                return Describe(app, targetProfile, false);
            if (verb == "profile-export" || verb == "profile-clone")
            {
                var rawProfile = JsonConvert.SerializeObject(targetProfile, Formatting.None,
                    new JsonSerializerSettings { TypeNameHandling = TypeNameHandling.Auto });
                if (Encoding.UTF8.GetByteCount(rawProfile) > MaximumRequestBytes / 2)
                    throw new InvalidDataException("Profile exceeds CLI export limit (2 MiB).");
                if (verb == "profile-export")
                    return new JObject { ["ok"] = true, ["id"] = Id(targetProfile), ["profileJson"] = rawProfile,
                        ["persistence"] = "not-requested" };
                var cloneName = ReadName(request);
                if (app.Profiles.Any(p => string.Equals(p.ProfileName, cloneName, StringComparison.OrdinalIgnoreCase)))
                    throw new InvalidDataException("Profile name already exists.");
                if (request["activate"] != null && request["activate"]?.Type != JTokenType.Boolean)
                    throw new InvalidDataException("Boolean activate required.");
                var cloneDoc = ParseObject(rawProfile);
                cloneDoc["ProfileName"] = cloneName;
                return InstallDocument(app, cloneDoc, (bool?)request["activate"] ?? false, true);
            }
            if (verb == "profile-rename")
            {
                var name = ReadName(request);
                if (app.Profiles.Any(p => !ReferenceEquals(p, targetProfile) &&
                    string.Equals(p.ProfileName, name, StringComparison.OrdinalIgnoreCase)))
                    throw new InvalidDataException("Profile name already exists.");
                targetProfile.ProfileName = name;
                app.SaveProfile(targetProfile);
                var response = Describe(app, targetProfile, false);
                response["persistence"] = "native-save-requested";
                return response;
            }
            var collection = (string?)request["collection"] ?? "normal";
            var layers = collection switch { "normal" => targetProfile.Layers, "overlay" => targetProfile.OverlayLayers,
                _ => throw new InvalidDataException("Collection must be normal or overlay.") };
            if (verb == "layer-add")
            {
                if (targetProfile.Layers.Count + targetProfile.OverlayLayers.Count >= 256)
                    throw new InvalidDataException("Layer limit reached.");
                var name = ReadName(request);
                var handlerName = (string?)request["handler"];
                var handlerType = app.AllowedLayers.Select(l => l.Type).Distinct()
                    .SingleOrDefault(t => IsBuiltInHandler(app, t) &&
                        string.Equals(t.FullName + ", AuroraRgb", handlerName, StringComparison.Ordinal))
                    ?? throw new InvalidDataException("Unsupported effect handler.");
                var handler = (ILayerHandler?)Activator.CreateInstance(handlerType)
                    ?? throw new InvalidOperationException("Effect construction failed.");
                var added = new Layer(name, handler);
                try { added.SetProfile(app); }
                catch { added.Dispose(); throw; }
                layers.Add(added);
                app.SaveProfile(targetProfile);
            }
            else if (verb != "layers")
            {
                // An index is valid only with a matching snapshot name and handler.
                var index = ReadIndex(request, "index", layers.Count);
                var layer = layers[index];
                if (!string.Equals((string?)request["expectedName"], layer.Name, StringComparison.Ordinal) ||
                    !string.Equals((string?)request["expectedHandler"], layer.Handler.GetType().FullName, StringComparison.Ordinal))
                    throw new InvalidDataException("Layer changed; list again.");
                if (layers.Count(l => l.Name == layer.Name && l.Handler.GetType() == layer.Handler.GetType()) != 1)
                    throw new InvalidDataException("Layer snapshot is ambiguous; use unique layer names.");
                if (verb == "layer-remove")
                {
                    if (request["confirm"]?.Type != JTokenType.Boolean || !(bool)request["confirm"]!)
                        throw new InvalidDataException("Explicit confirmation required to remove a layer.");
                    layers.RemoveAt(index);
                    layer.Dispose();
                }
                else if (verb == "layer-duplicate")
                {
                    if (targetProfile.Layers.Count + targetProfile.OverlayLayers.Count >= 256)
                        throw new InvalidDataException("Layer limit reached.");
                    if (!IsBuiltInHandler(app, layer.Handler.GetType()))
                        throw new InvalidDataException("Unsupported effect handler.");
                    var copyName = ReadName(request);
                    if (layers.Any(l => l.Name == copyName && l.Handler.GetType() == layer.Handler.GetType()))
                        throw new InvalidDataException("Duplicate layer snapshot.");
                    var copy = (Layer)layer.Clone();
                    try { copy.Name = copyName; copy.SetProfile(app); }
                    catch { copy.Dispose(); throw; }
                    layers.Insert(index + 1, copy);
                }
                else if (verb == "layer-rename")
                {
                    var name = (string?)request["name"];
                    if (string.IsNullOrWhiteSpace(name) || name.Length > 128)
                        throw new InvalidDataException("Invalid layer name.");
                    layer.Name = name;
                }
                else if (verb == "layer-enable")
                {
                    if (request["enabled"]?.Type != JTokenType.Boolean)
                        throw new InvalidDataException("Boolean enabled required.");
                    layer.Enabled = (bool)request["enabled"]!;
                }
                else if (verb == "layer-opacity")
                {
                    var value = ReadUnit(request);
                    layer.Handler.Properties._LayerOpacity = value;
                }
                else if (verb == "layer-color")
                    layer.Handler.Properties._PrimaryColor = ReadColor(request);
                else if (verb == "layer-secondary")
                {
                    if (layer.Handler.Properties is not LayerHandlerProperties2Color two)
                        throw new InvalidDataException("This effect does not support a secondary color.");
                    two.SecondaryColor = ReadColor(request);
                    two.OnPropertiesChanged(null);
                }
                else if (verb == "layer-keys" || verb == "layer-exclusions")
                {
                    var sequence = ReadKeys(request);
                    var props = layer.Handler.Properties;
                    if (verb == "layer-keys")
                    {
                        if (props._Sequence == null)
                            throw new InvalidDataException("This effect does not expose an affected key sequence.");
                        // Keep the existing freeform object and its event subscriptions.
                        props._Sequence.Keys = sequence.Keys;
                        props._Sequence.Type = KeySequenceType.Sequence;
                    }
                    else props._Exclusion = sequence;
                    props.OnPropertiesChanged(null);
                }
                else if (verb == "layer-render-mode")
                {
                    layer.Handler.Properties.RenderMode = ReadEnum<RenderMode>(request["mode"], "render mode");
                    layer.Handler.Properties.OnPropertiesChanged(null);
                }
                else if (verb == "layer-speed")
                {
                    if (request["value"]?.Type != JTokenType.Float && request["value"]?.Type != JTokenType.Integer)
                        throw new InvalidDataException("Numeric speed required.");
                    var speed = (double)request["value"]!;
                    if (!double.IsFinite(speed) || speed < 1 || speed > 100)
                        throw new InvalidDataException("CLI speed must be between 1 and 100.");
                    var props = layer.Handler.Properties;
                    switch (props)
                    {
                        case BreathingLayerHandlerProperties breathing: breathing.EffectSpeed = speed; break;
                        case BlinkingLayerHandlerProperties blinking: blinking.EffectSpeed = (float)speed; break;
                        default: throw new InvalidDataException("Speed is not yet supported for this effect.");
                    }
                    props.OnPropertiesChanged(null);
                }
                else
                    layers.Move(index, ReadIndex(request, "destination", layers.Count));
                app.SaveProfile(targetProfile);
            }
            return new JObject
            {
                ["ok"] = true, ["id"] = Id(targetProfile), ["collection"] = collection,
                ["persistence"] = verb == "layers" ? "not-requested" : "native-save-requested",
                ["layers"] = new JArray(layers.Select((l,i) => new JObject
                {
                    ["index"] = i, ["name"] = l.Name, ["enabled"] = l.Enabled,
                    ["handler"] = l.Handler.GetType().FullName,
                    ["opacity"] = l.Handler.Properties._LayerOpacity,
                    ["primaryColor"] = l.Handler.Properties._PrimaryColor is Color c ? "#" + c.ToArgb().ToString("X8") : null,
                    ["secondaryColorEffective"] = l.Handler.Properties is LayerHandlerProperties2Color two ? "#" + two.SecondaryColor.ToArgb().ToString("X8") : null,
                    ["keys"] = DescribeKeys(l.Handler.Properties._Sequence),
                    ["exclusions"] = DescribeKeys(l.Handler.Properties._Exclusion),
                    ["renderModeEffective"] = l.Handler.Properties.RenderMode.ToString(),
                    ["speedEffective"] = l.Handler.Properties switch { BreathingLayerHandlerProperties breathing => (double?)breathing.EffectSpeed,
                        BlinkingLayerHandlerProperties blinking => (double?)blinking.EffectSpeed, _ => null },
                    ["supportedRenderModes"] = new JArray(Enum.GetNames<RenderMode>())
                }))
            };
        }
        if (verb == "status")
            return Describe(app, app.Profile, false);
        if (verb == "select")
        {
            var id = (string?)request["id"];
            var target = app.Profiles.SingleOrDefault(p => string.Equals(Id(p), id, StringComparison.OrdinalIgnoreCase))
                ?? throw new InvalidDataException("Unknown profile ID.");
            app.SwitchToProfile(target);
            return Describe(app, target, false);
        }
        if (verb != "import")
            throw new InvalidDataException("Unknown profile command.");
        var document = request["profile"] as JObject ?? throw new InvalidDataException("Profile object required.");
        var activate = (bool?)request["activate"] ?? true;
        return InstallDocument(app, document, activate, false);
    }

    private static JObject InstallDocument(Application app, JObject document, bool activate, bool unique)
    {
        var raw = document.ToString(Formatting.None);
        var idHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(raw))).ToLowerInvariant();
        var profileId = unique ? "clone-" + Guid.NewGuid().ToString("N") : "generated-" + idHash;
        var same = app.Profiles.SingleOrDefault(p => string.Equals(Id(p), profileId, StringComparison.OrdinalIgnoreCase));
        if (same != null)
        {
            if (activate) app.SwitchToProfile(same);
            return Describe(app, same, true);
        }
        ValidateDocument(app, document);
        var profile = ProfileImporter.DeserializeValidatedLiveProfile(app, raw);
        bool Match(ObservableCollection<Layer> actual, JArray expected) =>
            actual.Count == expected.Count && actual.Zip(expected).All(pair =>
                pair.First?.Handler != null && IsBuiltInHandler(app, pair.First.Handler.GetType()) &&
                pair.First.Handler.GetType().FullName + ", AuroraRgb" == (string?)pair.Second["Handler"]?["$type"]);
        if (!Match(profile.Layers, (JArray)document["Layers"]!) ||
            !Match(profile.OverlayLayers, (JArray)document["OverlayLayers"]!))
        {
            profile.Dispose();
            throw new InvalidDataException("Layer validation failed.");
        }
        app.InstallLiveProfile(profile, profileId, raw, activate);
        return Describe(app, profile, false);
    }

    private static string ReadName(JObject request)
    {
        if (request["name"]?.Type != JTokenType.String)
            throw new InvalidDataException("Name required.");
        var name = (string)request["name"]!;
        if (string.IsNullOrWhiteSpace(name) || name.Length > 128 || name.Any(char.IsControl))
            throw new InvalidDataException("Invalid name.");
        return name;
    }

    private static Color ReadColor(JObject request)
    {
        var value = (string?)request["color"];
        if (request["color"]?.Type != JTokenType.String || value == null || value.Length != 9 || value[0] != '#' ||
            !uint.TryParse(value.AsSpan(1), System.Globalization.NumberStyles.AllowHexSpecifier,
                System.Globalization.CultureInfo.InvariantCulture, out var argb))
            throw new InvalidDataException("Color must be #AARRGGBB.");
        return Color.FromArgb(unchecked((int)argb));
    }

    private static T ReadEnum<T>(JToken? token, string label) where T : struct, Enum
    {
        if (token?.Type != JTokenType.String || !Enum.GetNames<T>().Contains((string)token!, StringComparer.Ordinal))
            throw new InvalidDataException("Invalid " + label + "; use a listed symbolic name.");
        return Enum.Parse<T>((string)token!);
    }

    private static KeySequence ReadKeys(JObject request)
    {
        if (request["keys"] is not JArray keys || keys.Count > 2048)
            throw new InvalidDataException("Explicit key array (maximum 2048 entries) required.");
        var parsed = keys.Select(k => ReadEnum<DeviceKeys>(k, "device key")).ToArray();
        if (parsed.Contains(DeviceKeys.NONE) || parsed.Distinct().Count() != parsed.Length)
            throw new InvalidDataException("NONE and duplicate keys are not permitted.");
        return new KeySequence(parsed);
    }

    private static JObject? DescribeKeys(KeySequence? sequence) => sequence == null ? null :
        new JObject { ["type"] = sequence.Type.ToString(), ["keys"] = new JArray(sequence.Keys.Select(k => k.ToString())) };

    private static double ReadUnit(JObject request)
    {
        if (request["value"]?.Type != JTokenType.Float && request["value"]?.Type != JTokenType.Integer)
            throw new InvalidDataException("Numeric value required.");
        var value = (double)request["value"]!;
        if (!double.IsFinite(value) || value < 0 || value > 1)
            throw new InvalidDataException("Value must be within 0 to 1.");
        return value;
    }

    private static int ReadIndex(JObject request, string key, int count)
    {
        if (request[key]?.Type != JTokenType.Integer)
            throw new InvalidDataException("Integer " + key + " required.");
        var index = (long)request[key]!;
        if (index < 0 || index >= count)
            throw new InvalidDataException("Index out of range.");
        return (int)index;
    }

    private static JObject BrightnessSettings(JObject request, string verb)
    {
        var config = Global.Configuration ?? throw new InvalidOperationException("Configuration unavailable.");
        var names = new[] { "GlobalBrightness", "KeyboardBrightness", "PeripheralBrightness" };
        float Get(string name) => name switch
        {
            "GlobalBrightness" => config.GlobalBrightness,
            "KeyboardBrightness" => config.KeyboardBrightness,
            "PeripheralBrightness" => config.PeripheralBrightness,
            _ => throw new InvalidDataException("Unsupported setting.")
        };
        if (verb == "settings-list")
            return new JObject { ["ok"] = true, ["settings"] = new JArray(names.Select(n =>
                new JObject { ["name"] = n, ["value"] = Get(n), ["min"] = 0, ["max"] = 1 })) };
        var name = (string?)request["name"] ?? "";
        _ = Get(name);
        if (verb == "settings-set")
        {
            if (request["value"]?.Type != JTokenType.Float && request["value"]?.Type != JTokenType.Integer)
                throw new InvalidDataException("Numeric brightness required.");
            var value = (double)request["value"]!;
            if (!double.IsFinite(value) || value < 0 || value > 1)
                throw new InvalidDataException("Brightness must be within 0 to 1.");
            switch (name)
            {
                case "GlobalBrightness": config.GlobalBrightness = (float)value; break;
                case "KeyboardBrightness": config.KeyboardBrightness = (float)value; break;
                case "PeripheralBrightness": config.PeripheralBrightness = (float)value; break;
            }
            // Existing config PropertyChanged subscriptions own persistence.
        }
        return new JObject { ["ok"] = true, ["name"] = name, ["value"] = Get(name),
            ["persistence"] = verb == "settings-set" ? "native-change-notification" : "not-requested" };
    }

    private static string Id(ApplicationProfile profile) => Path.GetFileNameWithoutExtension(profile.ProfileFilepath);

    private static JObject Describe(Application app, ApplicationProfile profile, bool reused)
    {
        return new JObject
        {
            ["ok"] = true, ["id"] = Id(profile), ["name"] = profile.ProfileName,
            ["application"] = app.Config.ID, ["active"] = ReferenceEquals(app.Profile, profile),
            ["activeId"] = Id(app.Profile!), ["reused"] = reused,
            ["layers"] = new JArray(profile.Layers.Select(l => l.Handler.GetType().FullName)),
            ["overlayLayers"] = new JArray(profile.OverlayLayers.Select(l => l.Handler.GetType().FullName)),
            ["processId"] = Environment.ProcessId
        };
    }

    private static bool IsBuiltInHandler(Application app, Type type) =>
        type.Assembly == typeof(Layer).Assembly && typeof(ILayerHandler).IsAssignableFrom(type) &&
        !type.Name.Contains("Script", StringComparison.OrdinalIgnoreCase) &&
        !type.Name.Contains("Plugin", StringComparison.OrdinalIgnoreCase) &&
        app.IsAllowedLayer(type);

    // Explicitly reject arbitrary CLR type metadata before invoking any native converter.
    private static void ValidateDocument(Application app, JObject doc)
    {
        var name = (string?)doc["ProfileName"];
        if (string.IsNullOrWhiteSpace(name) || name.Length > 128) throw new InvalidDataException("Invalid profile name.");
        if (doc["ScriptSettings"] is { } scripts)
        {
            if (scripts is not JObject map || map.Properties().Any(p =>
                p.Value is not JObject setting || setting.Count != 1 ||
                setting["Enabled"]?.Type != JTokenType.Boolean || (bool)setting["Enabled"]!))
                throw new InvalidDataException("Only explicitly disabled script settings are supported by live import.");
        }
        if (doc["Layers"] is not JArray normal || doc["OverlayLayers"] is not JArray overlay ||
            normal.Count + overlay.Count is < 1 or > 256)
            throw new InvalidDataException("Between 1 and 256 layers required.");
        var allowedHandlers = app.AllowedLayers.Select(l => l.Type)
            .Where(t => IsBuiltInHandler(app, t))
            .ToDictionary(t => t.FullName + ", AuroraRgb", StringComparer.Ordinal);
        foreach (var layer in normal.Concat(overlay))
        {
            if (layer is not JObject obj || obj["Handler"] is not JObject handler ||
                handler["$type"]?.Type != JTokenType.String ||
                !allowedHandlers.ContainsKey((string)handler["$type"]!))
                throw new InvalidDataException("Unsupported or missing layer handler.");
        }

        foreach (var prop in doc.Descendants().OfType<JProperty>().Where(p => p.Name == "$type"))
        {
            var typeName = prop.Value.Type == JTokenType.String ? (string?)prop.Value : null;
            if (typeName == null) throw new InvalidDataException("Invalid type metadata.");
            if (allowedHandlers.ContainsKey(typeName)) continue;
            // Canonical gradient stops used by native Aurora exports.
            if (typeName == "System.Collections.Generic.SortedDictionary`2[[System.Double, System.Private.CoreLib],[System.Drawing.Color, System.Drawing.Primitives]], System.Collections") continue;
            if (typeName == typeof(SortedDictionary<double, Color>).FullName + ", System.Collections") continue;
            if (typeName == app.Config.ProfileType.FullName + ", AuroraRgb" && ReferenceEquals(prop.Parent, doc)) continue;
            throw new InvalidDataException("Unsupported type metadata: " + typeName);
        }
    }
}
