using System.Globalization;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text.Json;
using ASSBodyFix;
using Kopernicus.Components;
using UnityEngine;
using UnityEngine.Rendering;

var groups = new List<string>();
int assertions = 0;
double largestCurveError = 0, largestFlareError = 0, largestAbsoluteCurveError = 0, largestAbsoluteFlareError = 0;
int maximumKeysPerCurve = 0;
void Check(bool condition, string message) { assertions++; if (!condition) throw new Exception(message); }
void Near(double actual, double expected, string label, double relative = 0.000001, double absolute = 1e-10) =>
    Check(Math.Abs(actual - expected) <= Math.Max(absolute, Math.Abs(expected) * relative), label + ": " + actual + " != " + expected);
void Group(string name, Action test) { test(); groups.Add(name); Console.WriteLine("PASS " + name); }
ConfigNode Entry(string name = "Sun", string temperature = "5640.81", string gain = "1", string exposure = "0.25")
{
    var node = new ConfigNode("STAR"); node.AddValue("name", name); node.AddValue("effectiveTemperature", temperature);
    if (gain != null) node.AddValue("autolightSunluminance", gain);
    if (exposure != null) node.AddValue("visualExposureExponent", exposure);
    return node;
}
ConfigNode[] Configuration(params ConfigNode[] entries)
{
    var root = new ConfigNode("ASS_BODYFIX_STELLAR_RADIATION"); root.AddValue("enabled", "true");
    foreach (var entry in entries) root.AddNode(entry); return new[] { root };
}
void Bad(ConfigNode[] nodes)
{
    try { StellarVisualLighting.Configure(nodes); }
    catch (FormatException) { Check(StellarVisualLighting.ConfiguredStarCount == 0, "partial config survived"); return; }
    throw new Exception("bad visual configuration accepted");
}
const double Radius = 1046402370, Au = 185501359668;
var nativeMethod = typeof(KopernicusStar).GetMethod("LateUpdate", BindingFlags.Instance | BindingFlags.NonPublic);
KopernicusStar sun = null, other = null;
void Initialize()
{
    ScaledSpace.ScaleFactor = 6000; GraphicsSettings.lightsUseLinearIntensity = false; HighLogic.LoadedScene = GameScenes.FLIGHT;
    HarmonyLib.Harmony.Patches.Clear(); UnityEngine.Debug.Messages.Clear();
    sun = new KopernicusStar { sun = new CelestialBody { bodyName = "Sun", Radius = Radius }, shifter = new LightShifter() };
    other = new KopernicusStar { sun = new CelestialBody { bodyName = "Other", Radius = Radius }, shifter = new LightShifter() };
    StellarVisualLighting.Configure(Configuration(Entry(), Entry("Other", gain: "0")));
    StellarVisualLighting.Install(new HarmonyLib.Harmony("test.visual"));
}
void Sync(KopernicusStar star) => StellarVisualLighting.BeforeLateUpdate(star, nativeMethod);

Group("missing and legacy configuration remain opt out", () =>
{
    Check(StellarVisualLighting.Configure(null), "absent config"); Check(StellarVisualLighting.ConfiguredStarCount == 0, "absent opt in");
    Check(StellarVisualLighting.Configure(Array.Empty<ConfigNode>()), "empty config");
    StellarVisualLighting.Configure(Configuration(Entry(gain: null, exposure: null)));
    Check(StellarVisualLighting.ConfiguredStarCount == 0, "legacy STAR opted in");
    var c = Configuration(Entry()); c[0].SetValue("enabled", "false");
    Check(!StellarVisualLighting.Configure(c) && StellarVisualLighting.ConfiguredStarCount == 0, "disabled root");
});
Group("strict transactional parsing of duplicate and invalid configuration", () =>
{
    Bad(new[] { new ConfigNode(), new ConfigNode() }); Bad(new ConfigNode[] { null }); Bad(Configuration(Entry(), Entry()));
    foreach (var key in new[] { "enabled" }) { var c = Configuration(Entry()); c[0].AddValue(key, "true"); Bad(c); }
    foreach (var key in new[] { "name", "effectiveTemperature", "autolightSunluminance", "visualExposureExponent" })
    { var e = Entry(); e.AddValue(key, "1"); Bad(Configuration(e)); }
    foreach (var bad in new[] { "NaN", "Infinity", "-Infinity", "bad", "-1" }) Bad(Configuration(Entry(gain: bad)));
    foreach (var bad in new[] { "NaN", "Infinity", "0", "-0.5", "1.001" }) Bad(Configuration(Entry(exposure: bad)));
    foreach (var bad in new[] { "NaN", "Infinity", "0", "999", "40001" }) Bad(Configuration(Entry(temperature: bad)));
    Bad(Configuration(Entry(" "))); var missing = Entry(); missing.RemoveValue("name"); Bad(Configuration(missing));
    missing = Entry(); missing.RemoveValue("effectiveTemperature"); Bad(Configuration(missing));
    var invalidRoot = Configuration(Entry()); invalidRoot[0].SetValue("enabled", "yes"); Bad(invalidRoot);
    Bad(Configuration(Entry(), Entry("Other", gain: "NaN")));
    StellarVisualLighting.Configure(Configuration(Entry("Other", "500", "0")));
    Check(StellarVisualLighting.ConfiguredStarCount == 0, "non-opted cool star unnecessarily restricted");
});
Group("invariant culture and default exposure", () =>
{
    var old = CultureInfo.CurrentCulture;
    try
    {
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("fr-FR");
        Check(StellarVisualLighting.Configure(Configuration(Entry(exposure: null))), "decimal dot");
        Check(StellarVisualLighting.ConfiguredStarCount == 1, "configured count"); Bad(Configuration(Entry(temperature: "5640,81")));
    }
    finally { CultureInfo.CurrentCulture = old; }
});
Group("reflection binds only the native LateUpdate prefix", () =>
{
    Initialize(); Check(HarmonyLib.Harmony.Patches.Count == 1, "wrong hook count");
    var patch = HarmonyLib.Harmony.Patches.Single(); Check(patch.target == nativeMethod, "wrong native method");
    Check(patch.prefix.method.Name == "BeforeLateUpdate", "not a prefix");
});
Group("opt out and unknown stars retain their visual fields", () =>
{
    Initialize(); var old = other.shifter.intensityCurve; Sync(other); Check(ReferenceEquals(old, other.shifter.intensityCurve), "optout changed");
    other.sun.bodyName = "Unconfigured"; Sync(other); Check(ReferenceEquals(old, other.shifter.intensityCurve), "unknown changed");
    Sync(sun); Check(sun.shifter.intensityCurve.Curve.Keys.Length > 100, "optin did not generate curves");
});
Group("all physical and non-owned fields are preserved", () =>
{
    Initialize(); var s = sun.shifter; var asset = s.sunFlare; var ambient = s.ambientLightColor; Sync(sun);
    Near(s.au, Au, "original flare reference AU"); Near(s.solarLuminosity, 1205.714321948928, "physical luminosity");
    Near(s.solarInsolation, .17, "insolation"); Near(s.radiationFactor, 1.2, "radiation factor");
    Check(s.ambientLightColor.Equals(ambient), "ambient changed"); Check(ReferenceEquals(s.sunFlare, asset), "flare asset changed");
    Near(s.fadeStart, .2, "horizon fadeStart"); Near(s.fadeEnd, .8, "horizon fadeEnd"); Near(s.sunlightShadowStrength, .9, "shadow strength");
});
Group("stable frames allocate no replacement curves or repeated logs", () =>
{
    Initialize(); Sync(sun); var old = sun.shifter.intensityCurve; int created = AnimationCurve.Created, logs = Debug.Messages.Count;
    for (int i = 0; i < 1000; ++i) Sync(sun);
    Check(AnimationCurve.Created == created, "per-frame curves allocated"); Check(Debug.Messages.Count == logs, "per-frame logs");
    Check(ReferenceEquals(old, sun.shifter.intensityCurve), "same state replaced curve");
    sun.shifter.intensityCurve = new FloatCurve(); created = AnimationCurve.Created; Sync(sun);
    Check(ReferenceEquals(old, sun.shifter.intensityCurve) && AnimationCurve.Created == created, "native reload did not reuse cached curve");
});
Group("color-only native edits reapply cached colors without curve allocation", () =>
{
    Initialize(); Sync(sun); var color = sun.shifter.sunlightColor;
    int created = AnimationCurve.Created;
    sun.shifter.sunlightColor = new Color(0, 0, 0, 0); Sync(sun);
    Check(sun.shifter.sunlightColor.Equals(color), "local color edit retained");
    sun.shifter.scaledSunlightColor = new Color(0, 0, 0, 0); Sync(sun);
    Check(sun.shifter.scaledSunlightColor.Equals(color), "scaled color edit retained");
    sun.shifter.ivaSunColor = new Color(0, 0, 0, 0); Sync(sun);
    Check(sun.shifter.ivaSunColor.Equals(color), "IVA color edit retained");
    sun.shifter.sunLensFlareColor = new Color(0, 0, 0, 0); Sync(sun);
    Check(sun.shifter.sunLensFlareColor.Equals(color), "flare color edit retained");
    Check(AnimationCurve.Created == created, "color repair unnecessarily rebuilt curves");
});
[MethodImpl(MethodImplOptions.NoInlining)]
static WeakReference[] TemporaryStar(MethodInfo original)
{
    var temporary = new KopernicusStar { sun = new CelestialBody { bodyName = "Sun", Radius = 1046402370 }, shifter = new LightShifter() };
    StellarVisualLighting.BeforeLateUpdate(temporary, original);
    return new[] { new WeakReference(temporary), new WeakReference(temporary.shifter), new WeakReference(temporary.shifter.intensityCurve) };
}
Group("discarded stars and their shifters and curves are collectible", () =>
{
    Initialize(); Sync(sun); var previous = TemporaryStar(nativeMethod);
    GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect();
    Check(previous.All(w => !w.IsAlive), "visual cache retained a discarded scene star or its resources");
    var active = sun.shifter.intensityCurve; Sync(sun);
    Check(ReferenceEquals(active, sun.shifter.intensityCurve), "live star lost its cache");
});
Group("R, Teff, shifter, body and scene changes rebuild cached curves", () =>
{
    Initialize(); Sync(sun); var old = sun.shifter.intensityCurve;
    sun.sun.Radius *= 2; Sync(sun); Check(!ReferenceEquals(old, sun.shifter.intensityCurve), "R change ignored");
    var doubled = sun.shifter.intensityCurve.Evaluate((float)StellarVisualMath.AstronomicalUnit);
    old = sun.shifter.intensityCurve; StellarVisualLighting.Configure(Configuration(Entry(temperature: "5000"))); Sync(sun);
    Check(!ReferenceEquals(old, sun.shifter.intensityCurve), "T change ignored"); Check(sun.shifter.intensityCurve.Evaluate((float)StellarVisualMath.AstronomicalUnit) < doubled, "cooler did not dim");
    sun.shifter = new LightShifter(); Sync(sun); Check(sun.shifter.intensityCurve.Curve.Keys.Length > 100, "new shifter");
    old = sun.shifter.intensityCurve; sun.sun = new CelestialBody { bodyName = "Sun", Radius = Radius }; Sync(sun);
    Check(!ReferenceEquals(old, sun.shifter.intensityCurve), "new body ignored");
    old = sun.shifter.intensityCurve; HighLogic.LoadedScene = GameScenes.TRACKSTATION; Sync(sun);
    Check(!ReferenceEquals(old, sun.shifter.intensityCurve), "scene cache ignored");
});
Group("late ScaledSpace initialization changes units from 1 to 6000", () =>
{
    Initialize(); ScaledSpace.ScaleFactor = 1; Sync(sun); var old = sun.shifter.scaledIntensityCurve;
    double d = 3.5e11; Near(old.Evaluate((float)d), sun.shifter.intensityCurve.Evaluate((float)d), "scale1");
    ScaledSpace.ScaleFactor = 6000; Sync(sun); Check(!ReferenceEquals(old, sun.shifter.scaledIntensityCurve), "scale change ignored");
    Near(sun.shifter.scaledIntensityCurve.Evaluate((float)(d / 6000)), sun.shifter.intensityCurve.Evaluate((float)d), "scale6000", .000002);
});
Group("flare uses unchanged AU over distance and rebuilds for AU edits", () =>
{
    Initialize(); Sync(sun);
    foreach (double d in new[] { Radius, 3e9, 4e10, 1.5e11, 4e12, 8e14 })
        Near(sun.shifter.brightnessCurve.Evaluate((float)(Au / d)), sun.shifter.intensityCurve.Evaluate((float)d), "flare axis", .004);
    Near(sun.shifter.brightnessCurve.Evaluate(0), 0, "flare at infinity");
    var local = sun.shifter.intensityCurve; var flare = sun.shifter.brightnessCurve;
    sun.shifter.au *= 1.5; Sync(sun); Check(!ReferenceEquals(flare, sun.shifter.brightnessCurve), "AU edit ignored");
    Near(sun.shifter.brightnessCurve.Evaluate((float)(sun.shifter.au / 5e11)), local.Evaluate(5e11f), "AU normalization preserved", .004);
});
Group("linear and legacy gamma compensation preserve weighted exposure", () =>
{
    foreach (bool linear in new[] { false, true })
    foreach (double t in new[] { 1000d, 3000d, 5640.81, 10000d, 40000d })
    {
        var c = StellarVisualLighting.CreateCurves(Radius, t, .1, .25, 6000, Au, linear);
        double luminance = linear ? c.Calibration.LinearLuminance : c.Calibration.SrgbLuminance;
        double target = c.Calibration.DisplayIntensity(1e13, .1, 8);
        Near(c.Local.Evaluate(1e13f) * luminance, target, "color compensation", .0002);
        Near(c.Color.r, c.Calibration.SrgbRed, "stored sRGB red"); Near(c.Color.g, c.Calibration.SrgbGreen, "stored sRGB green");
    }
    Initialize(); Sync(sun); var before = sun.shifter.intensityCurve;
    GraphicsSettings.lightsUseLinearIntensity = true; Sync(sun);
    Check(!ReferenceEquals(before, sun.shifter.intensityCurve), "pipeline intensity domain ignored");
    Check(GraphicsSettings.lightsUseLinearIntensity, "global pipeline flag altered");
});
Group("monotone finite nonnegative curves and analytic error across stellar regimes", () =>
{
    foreach (double t in new[] { 1000d, 5640.81, 40000d })
    foreach (double exponent in new[] { .1, .25, 1.0 })
    foreach (double gain in new[] { .01, 1.0, 10.0 })
    {
        var c = StellarVisualLighting.CreateCurves(Radius, t, gain, exponent, 6000, Au, false);
        maximumKeysPerCurve = Math.Max(maximumKeysPerCurve, c.Local.Curve.Keys.Length);
        double previous = double.PositiveInfinity;
        for (int i = 0; i <= 2500; ++i)
        {
            double d = Radius * Math.Pow(1e17 / Radius, i / 2500.0);
            double actual = c.Local.Evaluate((float)d), expected = c.Calibration.DisplayIntensity(d, c.CompensatedGain, 8);
            Check(double.IsFinite(actual) && actual >= 0 && actual <= 8, "nonfinite, negative or over-cap intensity");
            Check(actual <= previous + 1e-6, "illumination not monotone"); previous = actual;
            Near(c.Iva.Evaluate((float)d), actual, "IVA differs", 1e-7);
            Near(c.Scaled.Evaluate((float)(d / 6000)), actual, "scaled differs", .000003);
            double error = Math.Abs(actual - expected) / Math.Max(expected, 1e-30);
            largestCurveError = Math.Max(largestCurveError, error); largestAbsoluteCurveError = Math.Max(largestAbsoluteCurveError, Math.Abs(actual - expected)); Check(error < .015, "curve approximation exceeds 1.5%: " + error);
            double flare = c.Flare.Evaluate((float)(Au / d)); Check(double.IsFinite(flare) && flare >= 0 && flare <= 8, "bad flare value");
            largestFlareError = Math.Max(largestFlareError, Math.Abs(flare - expected) / Math.Max(expected, 1e-30));
            largestAbsoluteFlareError = Math.Max(largestAbsoluteFlareError, Math.Abs(flare - expected));
            Near(flare, expected, "flare analytic", .015, 1e-12);
        }
        foreach (var curve in new[] { c.Local, c.Scaled, c.Iva, c.Flare })
        {
            Check(curve.Curve.preWrapMode == WrapMode.ClampForever && curve.Curve.postWrapMode == WrapMode.ClampForever, "bad wrap");
            foreach (var k in curve.Curve.Keys)
                Check(float.IsFinite(k.time) && float.IsFinite(k.value) && float.IsFinite(k.inTangent) && float.IsFinite(k.outTangent), "invalid key");
            var keys = curve.Curve.Keys; bool increasing = ReferenceEquals(curve, c.Flare);
            for (int j = 0; j < keys.Length - 1; ++j)
            for (int n = 1; n < 5; ++n)
            {
                float x = (float)(keys[j].time + ((double)keys[j + 1].time - keys[j].time) * n / 5);
                double y = curve.Evaluate(x), low = Math.Min(keys[j].value, keys[j + 1].value), high = Math.Max(keys[j].value, keys[j + 1].value);
                Check(y >= low - 1e-6 && y <= high + 1e-6, "segment overshoot");
                Check(increasing ? keys[j + 1].value >= keys[j].value : keys[j + 1].value <= keys[j].value, "key ordering");
            }
        }
        Near(c.Local.Evaluate(0), c.Local.Evaluate((float)(Radius * .5)), "interior finite plateau");
        Near(c.Local.Evaluate(float.PositiveInfinity), 0, "far illumination boundary");
        Near(c.Flare.Evaluate(float.PositiveInfinity), c.Local.Evaluate(0), "near flare boundary");
    }
});
Group("invalid runtime axes retain last usable curves and log once", () =>
{
    Initialize(); Sync(sun); var old = sun.shifter.intensityCurve; sun.sun.Radius = double.NaN;
    Sync(sun); int logs = Debug.Messages.Count; Sync(sun); Check(Debug.Messages.Count == logs, "repeated warning");
    Check(ReferenceEquals(old, sun.shifter.intensityCurve), "bad radius discarded good curves");
    sun.sun.Radius = Radius; sun.shifter.au = 0; Sync(sun); Check(ReferenceEquals(old, sun.shifter.intensityCurve), "zero AU changed curves");
    sun.shifter.au = Au; ScaledSpace.ScaleFactor = 0; Sync(sun); Check(ReferenceEquals(old, sun.shifter.intensityCurve), "zero scale changed curves");
    ScaledSpace.ScaleFactor = 6000; sun.sun.Radius = Radius * 1.1; Sync(sun); Check(!ReferenceEquals(old, sun.shifter.intensityCurve), "valid state did not recover");
});
Group("loader rejects invalid visual config without unpatching thermal owner", () =>
{
    HarmonyLib.Harmony.Patches.Clear(); HarmonyLib.Harmony.Removed.Clear();
    var thermal = new HarmonyLib.Harmony("AfterSolarSystem.ASS_BodyFix.StellarRadiation"); thermal.Patch(nativeMethod);
    GameDatabase.Instance = new GameDatabase { Nodes = Configuration(Entry(gain: "NaN")) };
    new StellarVisualLightingLoader().Awake();
    Check(HarmonyLib.Harmony.Patches.Count == 1 && HarmonyLib.Harmony.Patches[0].id.EndsWith("StellarRadiation"), "thermal owner affected");
    GameDatabase.Instance.Nodes = Configuration(Entry()); HarmonyLib.Harmony.FailPatch = true;
    new StellarVisualLightingLoader().Awake(); HarmonyLib.Harmony.FailPatch = false;
    Check(HarmonyLib.Harmony.Removed.SequenceEqual(new[] { "AfterSolarSystem.ASS_BodyFix.StellarVisualLighting" }), "wrong owner rollback");
    Check(HarmonyLib.Harmony.Patches.Count == 1, "thermal hook removed after visual patch failure");
    new StellarVisualLightingLoader().Awake(); Check(HarmonyLib.Harmony.Patches.Count == 2, "valid loader retry failed");
    new StellarVisualLightingLoader().Awake(); Check(HarmonyLib.Harmony.Patches.Count == 2, "loader duplicated hooks");
});

var sources = new[] { "../Source/StellarVisualLighting.cs", "../Source/StellarVisualMath.cs" }
    .Select(s => Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../..", s)))
    .ToDictionary(Path.GetFileName, p => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(p))).ToLowerInvariant());
string output = args.Length == 0 ? Path.Combine(AppContext.BaseDirectory, "../../../results.json") : args[0];
File.WriteAllText(output, JsonSerializer.Serialize(new { status = "passed", groups = groups.Count, assertions,
    maximumRelativeCurveError = largestCurveError, maximumRelativeFlareError = largestFlareError, maximumAbsoluteCurveError = largestAbsoluteCurveError, maximumAbsoluteFlareError = largestAbsoluteFlareError, maximumKeysPerCurve, names = groups, source_sha256 = sources,
    limitation = "Production parser/model/binding/cache/curve code runs against host doubles. Independent Hermite evaluator verifies curve mathematics. Real DLL API binding is checked separately; no Unity native rendering or Harmony detour is exercised here." }, new JsonSerializerOptions { WriteIndented = true }) + "\n");
Console.WriteLine($"PASS {groups.Count} groups / {assertions} assertions / maximum relative error illumination {largestCurveError:G9}, flare {largestFlareError:G9}");
