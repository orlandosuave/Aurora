using System;
using System.IO;
using System.IO.Pipes;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using AuroraRgb;
using AuroraRgb.EffectsEngine;
using AuroraRgb.Profiles.Desktop;
using AuroraRgb.Settings;
using AuroraRgb.Settings.Layers;
using Newtonsoft.Json.Linq;
using Newtonsoft.Json;

class FixtureDesktop : Desktop
{
    public static string Root = null!;
    public override string GetProfileFolderPath() => Root;
}
class Program
{
    static int failures, passes;
    static void Assert(bool condition, string name)
    {
        Console.WriteLine((condition ? "PASS " : "FAIL ") + name);
        if (condition) passes++; else failures++;
    }
    static JObject Profile(string name, string type = "SolidColorLayerHandler")
    {
        JObject layer = new()
        {
            ["Name"] = "test layer", ["Enabled"] = true,
            ["Handler"] = new JObject {
                ["$type"] = "AuroraRgb.Settings.Layers." + type + ", AuroraRgb",
                ["Properties"] = new JObject {["_PrimaryColor"] = "255, 20, 40", ["_LayerOpacity"] = 0.42 }
            }, ["OverrideLogic"] = new JObject()
        };
        return new JObject {
            ["ProfileName"] = name, ["ScriptSettings"] = new JObject(),
            ["Layers"] = new JArray(layer), ["OverlayLayers"] = new JArray()
        };
    }
    // Direct invocation on the fixture dispatcher: no production pipe collision.
    static Task<JObject> Request(JObject request)
    {
        var type = typeof(AuroraRgb.App).Assembly.GetType("AuroraRgb.LiveProfileControl", true)!;
        try { return Task.FromResult((JObject)type.GetMethod("Execute", BindingFlags.Static | BindingFlags.NonPublic)!.Invoke(null, new object[] { request })!); }
        catch (TargetInvocationException e) { return Task.FromResult(new JObject { ["ok"] = false, ["error"] = e.InnerException?.Message }); }
    }
    static JObject Q(string command, JObject? data = null, string? id = null, bool activate = true)
    {
        JObject q = new() {["command"] = command, ["application"] = "desktop", ["activate"] = activate};
        if (data != null) q["profile"] = data;
        if (id != null) q["id"] = id;
        return q;
    }
    static bool Ok(JObject r) => (bool?)r["ok"] == true;
    [STAThread]
    static int Main(string[] args)
    {
        var gui = new System.Windows.Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        gui.Dispatcher.BeginInvoke(new Action(async () =>
        {
            IDisposable? service = null;
            try
            {
                FixtureDesktop.Root = Path.Combine(Path.GetTempPath(), "AuroraLiveControlFixture-" + Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(FixtureDesktop.Root);
                Global.logger = new Serilog.LoggerConfiguration().CreateLogger();
                Global.Configuration = new Configuration();
                var manager = new LightingStateManager(null!, null!, null!, null!);
                Global.LightingStateManager = manager;
                manager.RegisterLayer<SolidColorLayerHandler>();
                manager.RegisterLayer<BreathingLayerHandler>();
                manager.RegisterLayer<BlinkingLayerHandler>();
                manager.RegisterLayer<GradientFillLayerHandler>();
                manager.RegisterLayer<GradientLayerHandler>();
                manager.RegisterLayer<InteractiveLayerHandler>();
                manager.RegisterLayer<RadialLayerHandler>();
                manager.RegisterLayer<SimpleParticleLayerHandler>();
                manager.RegisterLayer<ScriptLayerHandler>();
                File.WriteAllText(Path.Combine(FixtureDesktop.Root, "default.json"), Profile("baseline").ToString());
                var app = new FixtureDesktop();
                manager.ApplicationManager.Events["desktop"] = app;
                await app.Initialize(CancellationToken.None);
                await Task.Delay(250);
                var control = typeof(AuroraRgb.App).Assembly.GetType("AuroraRgb.LiveProfileControl", true)!;

                var baseline = await Request(Q("status"));
                Assert(Ok(baseline) && (string?)baseline["id"] == "default", "baseline active");
                var list = await Request(Q("list"));
                Assert(Ok(list) && list["profiles"]!.Count() == 1 && (string?)list["activeId"] == "default", "profile discovery");
                var effects = await Request(Q("effects"));
                Assert(Ok(effects) && effects["effects"]!.Values<string>().Any(v => v!.Contains("SolidColorLayerHandler")) &&
                    !effects["effects"]!.Values<string>().Any(v => v!.Contains("ScriptLayerHandler")), "allowed effects discovery");
                var apps = await Request(Q("applications"));
                Assert(Ok(apps) && apps["applications"]!.Any(a => (string?)a["id"] == "desktop"), "application discovery");
                Assert(Ok(await Request(Q("inspect", id:"default"))), "inspect profile");
                Assert(!Ok(await Request(Q("inspect", id:"missing"))), "inspect rejects unknown id");
                var layers = await Request(Q("layers", id:"default"));
                Assert(Ok(layers) && layers["layers"]!.Count() == 1, "layer list");
                JObject Edit(string cmd, string expected = "test layer") {
                    var q = Q(cmd,id:"default"); q["index"] = 0; q["expectedName"] = expected;
                    q["expectedHandler"] = (string?)layers["layers"]![0]!["handler"]; return q;
                }
                var rename = Edit("layer-rename"); rename["name"] = "renamed";
                Assert(Ok(await Request(rename)) && app.Profile!.Layers[0].Name == "renamed", "rename layer");
                Assert(!Ok(await Request(rename)), "stale layer snapshot rejected");
                var enable = Edit("layer-enable","renamed"); enable["enabled"] = false;
                Assert(Ok(await Request(enable)) && !app.Profile!.Layers[0].Enabled, "disable layer");
                var move = Edit("layer-move","renamed"); move["destination"] = 9;
                Assert(!Ok(await Request(move)), "invalid move rejected");
                var settings = await Request(Q("settings-list"));
                Assert(Ok(settings) && settings["settings"]!.Count() == 3, "brightness setting list");
                var set = Q("settings-set"); set["name"] = "GlobalBrightness"; set["value"] = 0.4;
                Assert(Ok(await Request(set)) && Math.Abs(Global.Configuration.GlobalBrightness - 0.4) < 0.001, "brightness set");
                var get = Q("settings-get"); get["name"] = "GlobalBrightness";
                Assert(Math.Abs((double)(await Request(get))["value"]! - 0.4) < 0.001, "brightness readback");
                set["value"] = 2;
                Assert(!Ok(await Request(set)) && Math.Abs(Global.Configuration.GlobalBrightness - 0.4) < 0.001, "invalid brightness rejected");
                set["name"] = "LogLevel";
                Assert(!Ok(await Request(set)), "unlisted setting rejected");
                var a = Profile("Test A");
                var aRes = await Request(Q("import", a));
                Console.WriteLine("A: " + aRes.ToString(Formatting.None));
                Assert(Ok(aRes) && (bool?)aRes["active"] == true, "import activates A");
                string aId = (string?)aRes["id"] ?? "";
                Assert(File.Exists(Path.Combine(FixtureDesktop.Root, aId + ".json")), "profile file durably created");
                Assert(app.Profile?.Layers.Count == 1 && Math.Abs(app.Profile.Layers[0].Handler.Properties.LayerOpacity - .42) < .0001, "opacity preserved");
                var count = app.Profiles.Count;
                var retry = await Request(Q("import", a));
                Assert(Ok(retry) && (bool?)retry["reused"] == true && app.Profiles.Count == count, "retry no duplicate");
                var bDoc = Profile("Test B");
                bDoc["OverlayLayers"] = new JArray(bDoc["Layers"]![0]!.DeepClone());
                var b = await Request(Q("import", bDoc, activate:false));
                Assert(Ok(b) && (bool?)b["active"] == false && (string?)b["activeId"] == aId, "import without activation");
                Assert(Ok(b) && ((JArray)b["overlayLayers"]!).Count == 1, "overlay preserved");
                var bId = (string?)b["id"] ?? "";
                var select = await Request(Q("select", id:bId));
                Assert(Ok(select) && (bool?)select["active"] == true, "switch B");
                var rollback = await Request(Q("select", id:aId));
                Assert(Ok(rollback) && (string?)rollback["activeId"] == aId, "rollback A");
                var multi = Profile("Multi layer");
                var second = multi["Layers"]![0]!.DeepClone();
                second["Name"] = "second layer";
                ((JArray)multi["Layers"]!).Add(second);
                var multiResult = await Request(Q("import", multi, activate:false));
                var multiId = (string?)multiResult["id"];
                var moveList = await Request(Q("layers", id:multiId));
                var validMove = Q("layer-move",id:multiId);
                validMove["index"] = 0; validMove["destination"] = 1;
                validMove["expectedName"] = "test layer";
                validMove["expectedHandler"] = moveList["layers"]![0]!["handler"]!.DeepClone();
                var moved = await Request(validMove);
                Assert(Ok(moved) && (string?)moved["layers"]![0]!["name"] == "second layer" &&
                    (string?)moved["layers"]![1]!["name"] == "test layer", "valid move changes ordering");
                var overlay = Q("layers",id:bId); overlay["collection"] = "overlay";
                Assert(Ok(await Request(overlay)) && (await Request(overlay))["layers"]!.Count() == 1, "overlay list");
                var wrong = await Request(Q("import", Profile("unsupported", "UnknownLayerHandler")));
                Assert(!Ok(wrong) && app.Profile?.ProfileName == "Test A", "reject missing handler, preserve selection");
                var scriptsOff = Profile("disabled script metadata");
                scriptsOff["ScriptSettings"]!["existing-test-script"] = new JObject {["Enabled"] = false};
                Assert(Ok(await Request(Q("import", scriptsOff, activate:false))), "disabled script metadata accepted");
                scriptsOff["ScriptSettings"]!["existing-test-script"]!["Enabled"] = true;
                Assert(!Ok(await Request(Q("import", scriptsOff))), "enabled script metadata rejected");
                var script = await Request(Q("import", Profile("script", "ScriptLayerHandler")));
                Assert(!Ok(script) && app.Profile?.ProfileName == "Test A", "reject script handler");
                var bad = Profile("bad metadata");
                bad["Layers"]![0]!["Handler"]!["Properties"]!["$type"] = "System.IO.FileInfo, System.IO.FileSystem";
                Assert(!Ok(await Request(Q("import", bad))), "reject arbitrary CLR type");
                Assert(!Ok(await Request(Q("select", id:"does-not-exist"))), "reject unknown selection");
                var real = args.Length > 0 ? JObject.Parse(File.ReadAllText(args[0])) : null;
                if (real != null)
                {
                    var reply = await Request(Q("import", real));
                    Console.WriteLine("31-layer result: " + reply.ToString(Formatting.None));
                    Assert(Ok(reply) && ((JArray)reply["layers"]!).Count == ((JArray)real["Layers"]!).Count, "full generated profile native import");
                    if (Ok(reply))
                    {
                        var pairs = app.Profile!.Layers.Zip((JArray)real["Layers"]!).ToArray();
                        Assert(pairs.All(pair => {
                            var expected = pair.Second["Handler"]!["Properties"]!["_LayerOpacity"];
                            return expected?.Type != JTokenType.Float && expected?.Type != JTokenType.Integer ||
                                Math.Abs(pair.First.Handler.Properties.LayerOpacity - (double)expected) < .00001;
                        }), "all supplied opacity values preserved");
                        Assert(pairs.All(pair => {
                            var expected = pair.Second["Handler"]!["Properties"]!["_Sequence"]?["keys"] as JArray;
                            return expected == null || pair.First.Handler.Properties.Sequence.Keys.Select(k => (int)k)
                                .SequenceEqual(expected.Values<int>());
                        }), "all supplied key sequences preserved");
                        Assert(pairs.All(pair => {
                            var value = (string?)pair.Second["Handler"]!["Properties"]!["_PrimaryColor"];
                            if (value == null) return true;
                            var parsed = (System.Drawing.Color)new System.Drawing.ColorConverter().ConvertFromInvariantString(value)!;
                            return pair.First.Handler.Properties.PrimaryColor.ToArgb() == parsed.ToArgb();
                        }), "all supplied primary colors and alpha preserved");
                    }
                }
                var newProfile = Q("profile-create"); newProfile["name"] = "CLI phase 3";
                var created = await Request(newProfile);
                Assert(Ok(created) && (bool?)created["active"] == true, "create native profile");
                Assert(!Ok(await Request(newProfile)), "duplicate profile name rejected");
                var createdId = (string?)created["id"];
                var renameProfile = Q("profile-rename", id:createdId); renameProfile["name"] = "CLI renamed";
                Assert(Ok(await Request(renameProfile)) && app.Profile!.ProfileName == "CLI renamed", "rename profile");
                var add = Q("layer-add", id:createdId); add["name"] = "CLI added";
                add["handler"] = "AuroraRgb.Settings.Layers.ScriptLayerHandler, AuroraRgb";
                Assert(!Ok(await Request(add)), "reject script layer creation");
                add["handler"] = "AuroraRgb.Settings.Layers.SolidColorLayerHandler, AuroraRgb";
                var added = await Request(add);
                Assert(Ok(added) && app.Profile!.Layers.Any(l => l.Name == "CLI added"), "add built-in layer");
                var i = app.Profile!.Layers.ToList().FindIndex(l => l.Name == "CLI added");
                var opacity = Q("layer-opacity", id:createdId); opacity["index"] = i;
                opacity["expectedName"] = "CLI added"; opacity["expectedHandler"] = "AuroraRgb.Settings.Layers.SolidColorLayerHandler";
                opacity["value"] = 0.25;
                Assert(Ok(await Request(opacity)) && app.Profile.Layers[i].Handler.Properties._LayerOpacity == 0.25, "set layer opacity");
                opacity["value"] = -1;
                Assert(!Ok(await Request(opacity)) && app.Profile.Layers[i].Handler.Properties._LayerOpacity == 0.25, "reject invalid opacity");
                var color = (JObject)opacity.DeepClone(); color["command"] = "layer-color"; color["color"] = "#FF112233";
                Assert(Ok(await Request(color)) && app.Profile.Layers[i].Handler.Properties._PrimaryColor?.ToArgb() == unchecked((int)0xFF112233), "set primary color");
                color["color"] = "invalid";
                Assert(!Ok(await Request(color)), "reject invalid primary color");
                Assert(Ok(await Request(Q("application-inspect"))), "inspect application");
                var appEnable = Q("application-enable"); appEnable["enabled"] = false;
                Assert(Ok(await Request(appEnable)) && !app.Settings!.IsEnabled, "disable application");
                appEnable["enabled"] = true;
                Assert(Ok(await Request(appEnable)) && app.Settings!.IsEnabled, "enable application");
                var overlayEnable = Q("application-overlay"); overlayEnable["enabled"] = false;
                Assert(Ok(await Request(overlayEnable)) && !app.Settings!.IsOverlayEnabled, "disable application overlay");
                overlayEnable["enabled"] = true;
                Assert(Ok(await Request(overlayEnable)) && app.Settings!.IsOverlayEnabled, "enable application overlay");
                var export = await Request(Q("profile-export", id:aId));
                var exported = JObject.Parse((string)export["profileJson"]!);
                Assert(Ok(export) && (string?)exported["ProfileName"] == "Test A", "export in-memory profile");
                Assert(!Ok(await Request(Q("profile-export", id:"missing"))), "reject missing export ID");
                var clone = Q("profile-clone", id:aId, activate:false); clone["name"] = "CLI clone";
                var cloned = await Request(clone);
                Console.WriteLine("clone: " + cloned.ToString(Formatting.None));
                Assert(Ok(cloned) && (bool?)cloned["active"] == false && (string?)cloned["id"] != aId, "clone independent profile without activation");
                Assert(!Ok(await Request(clone)), "reject duplicate clone name");
                if (Ok(cloned))
                {
                    var clonedId = (string?)cloned["id"];
                    var cloneExport = await Request(Q("profile-export", id:clonedId));
                    var clonedDoc = JObject.Parse((string)cloneExport["profileJson"]!);
                    exported["ProfileName"] = "CLI clone";
                    Assert(JToken.DeepEquals(exported, clonedDoc), "clone preserves full serialized profile");
                    Assert(File.Exists(Path.Combine(FixtureDesktop.Root, clonedId + ".json")), "clone file created");
                }
                var duplicate = (JObject)opacity.DeepClone();
                duplicate["command"] = "layer-duplicate"; duplicate["name"] = "CLI copy";
                var dup = await Request(duplicate);
                Assert(Ok(dup) && app.Profile!.Layers[i+1].Name == "CLI copy", "duplicate layer at adjacent index");
                if (Ok(dup))
                {
                    var original = app.Profile!.Layers[i];
                    var copied = app.Profile.Layers[i+1];
                    Assert(!ReferenceEquals(original, copied) && !ReferenceEquals(original.Handler, copied.Handler) &&
                        original.Handler.Properties._LayerOpacity == copied.Handler.Properties._LayerOpacity &&
                        original.Handler.Properties._PrimaryColor == copied.Handler.Properties._PrimaryColor, "copy retains independent handler and properties");
                    Assert(!Ok(await Request(duplicate)), "duplicate snapshot name rejected");
                    var remove = (JObject)duplicate.DeepClone(); remove["command"] = "layer-remove";
                    remove["index"] = i+1; remove["expectedName"] = "CLI copy";
                    Assert(!Ok(await Request(remove)), "remove requires explicit confirmation");
                    remove["confirm"] = true;
                    Assert(Ok(await Request(remove)) && !app.Profile.Layers.Contains(copied) && app.Profile.Layers.Contains(original), "remove only selected layer");
                    Assert(!Ok(await Request(remove)), "stale removal rejected");
                }
                var catalog = await Request(Q("keys-list"));
                Assert(Ok(catalog) && catalog["keys"]!.Values<string>().Contains("ESC") &&
                    !catalog["keys"]!.Values<string>().Contains("NONE"), "logical key catalog");
                var keys = (JObject)opacity.DeepClone(); keys["command"] = "layer-keys";
                keys["keys"] = new JArray("ESC", "F1", "F2");
                var keyResult = await Request(keys);
                Assert(Ok(keyResult) && app.Profile!.Layers[i].Handler.Properties._Sequence.Keys.Select(k => k.ToString())
                    .SequenceEqual(new[] {"ESC", "F1", "F2"}), "set ordered affected keys");
                keys["keys"] = new JArray("ESC", "NOT_A_KEY");
                Assert(!Ok(await Request(keys)) && app.Profile!.Layers[i].Handler.Properties._Sequence.Keys.Count == 3, "invalid key leaves previous sequence intact");
                keys["keys"] = new JArray("ESC", "ESC");
                Assert(!Ok(await Request(keys)), "duplicate key rejected");
                keys["keys"] = new JArray("1");
                Assert(!Ok(await Request(keys)), "numeric enum text rejected");
                keys["keys"] = new JArray("NONE");
                Assert(!Ok(await Request(keys)), "NONE rejected");
                keys["keys"] = new JArray();
                Assert(Ok(await Request(keys)) && app.Profile!.Layers[i].Handler.Properties._Sequence.Keys.Count == 0, "empty affected key sequence");
                keys["command"] = "layer-exclusions"; keys["keys"] = new JArray("F3");
                Assert(Ok(await Request(keys)) && app.Profile!.Layers[i].Handler.Properties._Exclusion.Keys.Single().ToString() == "F3", "set excluded keys");
                var mode = (JObject)opacity.DeepClone(); mode["command"] = "layer-render-mode"; mode["mode"] = "Multiply";
                Assert(Ok(await Request(mode)) && app.Profile!.Layers[i].Handler.Properties.RenderMode.ToString() == "Multiply", "set render mode");
                mode["mode"] = "999";
                Assert(!Ok(await Request(mode)), "invalid render mode rejected");
                var secondColor = (JObject)opacity.DeepClone(); secondColor["command"] = "layer-secondary"; secondColor["color"] = "#FF445566";
                Assert(!Ok(await Request(secondColor)), "solid layer rejects secondary color");
                var speed = (JObject)opacity.DeepClone(); speed["command"] = "layer-speed"; speed["value"] = 2.5;
                Assert(!Ok(await Request(speed)), "solid layer rejects unsupported speed");
                var breath = Q("layer-add", id:createdId); breath["name"] = "CLI breathe";
                breath["handler"] = "AuroraRgb.Settings.Layers.BreathingLayerHandler, AuroraRgb";
                var breathAdded = await Request(breath);
                Assert(Ok(breathAdded), "add breathing layer");
                var bi = app.Profile!.Layers.ToList().FindIndex(l => l.Name == "CLI breathe");
                if (bi >= 0)
                {
                    secondColor["index"] = bi; secondColor["expectedName"] = "CLI breathe";
                    secondColor["expectedHandler"] = "AuroraRgb.Settings.Layers.BreathingLayerHandler";
                    var two = (LayerHandlerProperties2Color)app.Profile.Layers[bi].Handler.Properties;
                    Assert(Ok(await Request(secondColor)) && two.SecondaryColor.ToArgb() == unchecked((int)0xFF445566), "set secondary color");
                    secondColor["color"] = "#BAD";
                    Assert(!Ok(await Request(secondColor)), "reject invalid secondary color");
                    speed["index"] = bi; speed["expectedName"] = "CLI breathe";
                    speed["expectedHandler"] = secondColor["expectedHandler"]!.DeepClone();
                    var bp = (BreathingLayerHandlerProperties)two;
                    Assert(Ok(await Request(speed)) && bp.EffectSpeed == 2.5, "set breathing speed");
                    speed["value"] = 101;
                    Assert(!Ok(await Request(speed)) && bp.EffectSpeed == 2.5, "speed bound preserves prior value");
                }
                var blink = Q("layer-add", id:createdId); blink["name"] = "CLI blink";
                blink["handler"] = "AuroraRgb.Settings.Layers.BlinkingLayerHandler, AuroraRgb";
                Assert(Ok(await Request(blink)), "add blinking layer");
                var bli = app.Profile!.Layers.ToList().FindIndex(l => l.Name == "CLI blink");
                if (bli >= 0)
                {
                    speed["index"] = bli; speed["expectedName"] = "CLI blink";
                    speed["expectedHandler"] = "AuroraRgb.Settings.Layers.BlinkingLayerHandler";
                    speed["value"] = 3.5;
                    var blinkProps = (BlinkingLayerHandlerProperties)app.Profile.Layers[bli].Handler.Properties;
                    Assert(Ok(await Request(speed)) && blinkProps.EffectSpeed == 3.5f, "set blinking speed");
                    speed["value"] = 0;
                    Assert(!Ok(await Request(speed)) && blinkProps.EffectSpeed == 3.5f, "reject blinking speed below minimum");
                }
                Assert((int?)baseline["processId"] == Environment.ProcessId && (int?)rollback["processId"] == Environment.ProcessId, "same process throughout");
            }
            catch (Exception ex) { Console.WriteLine(ex); failures++; }
            finally
            {
                service?.Dispose();
                Console.WriteLine($"RESULT {passes} passed, {failures} failed");
                gui.Shutdown(failures == 0 ? 0 : 1);
            }
        }));
        return gui.Run();
    }
}
