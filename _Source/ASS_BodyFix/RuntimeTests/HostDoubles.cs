using System.Reflection;

// Only the host boundary is simulated. Tests compile the actual production
// parser, reflection binding, caching, curve construction and blackbody model.
public sealed class KSPAddon : Attribute
{
    public enum Startup { MainMenu }
    public KSPAddon(Startup startup, bool once) { }
}
public class ConfigNode
{
    public readonly string name;
    private readonly List<(string key, string value)> values = new();
    private readonly List<ConfigNode> nodes = new();
    public ConfigNode(string name = "") { this.name = name; }
    public void AddValue(string key, string value) => values.Add((key, value));
    public void SetValue(string key, string value) { values.RemoveAll(p => p.key == key); AddValue(key, value); }
    public void RemoveValue(string key) => values.RemoveAll(p => p.key == key);
    public string[] GetValues(string key) => values.Where(p => p.key == key).Select(p => p.value).ToArray();
    public ConfigNode[] GetNodes(string name) => nodes.Where(n => n.name == name).ToArray();
    public void AddNode(ConfigNode node) => nodes.Add(node);
}
public class GameDatabase
{
    public static GameDatabase Instance;
    public ConfigNode[] Nodes;
    public ConfigNode[] GetConfigNodes(string name) => Nodes;
}
public enum GameScenes { MAINMENU, FLIGHT, SPACECENTER, TRACKSTATION }
public static class HighLogic { public static GameScenes LoadedScene; }
public class CelestialBody { public string bodyName; public double Radius; }
public class Sun { public CelestialBody sun; }
public static class ScaledSpace { public static float ScaleFactor { get; set; } = 6000; }
public class FloatCurve
{
    public UnityEngine.AnimationCurve Curve { get; set; } = new();
    public FloatCurve() { Curve.preWrapMode = Curve.postWrapMode = UnityEngine.WrapMode.ClampForever; }
    public void Add(float x, float y, float inTangent, float outTangent) =>
        Curve.AddKey(new UnityEngine.Keyframe(x, y, inTangent, outTangent));
    public float Evaluate(float x) => Curve.Evaluate(x);
}
namespace UnityEngine
{
    public class MonoBehaviour { }
    public struct Color
    {
        public float r, g, b, a;
        public Color(float red, float green, float blue, float alpha = 1) { r = red; g = green; b = blue; a = alpha; }
    }
    public enum WrapMode { ClampForever = 8 }
    public struct Keyframe
    {
        public float time, value, inTangent, outTangent;
        public Keyframe(float x, float y, float incoming, float outgoing) { time = x; value = y; inTangent = incoming; outTangent = outgoing; }
    }
    public class AnimationCurve
    {
        public static int Created;
        public WrapMode preWrapMode, postWrapMode;
        private readonly List<Keyframe> keys = new();
        public AnimationCurve() { Created++; }
        public Keyframe[] Keys => keys.ToArray();
        public void AddKey(Keyframe key) => keys.Add(key);
        // Independent cubic Hermite evaluator, matching unweighted Unity
        // key/tangent semantics; Unity native interpolation is not executed.
        public float Evaluate(float x)
        {
            if (keys.Count == 0) return 0;
            if (x <= keys[0].time) return keys[0].value;
            if (x >= keys[^1].time) return keys[^1].value;
            int lo = 0, hi = keys.Count - 1;
            while (hi - lo > 1) { int mid = (lo + hi) / 2; if (keys[mid].time <= x) lo = mid; else hi = mid; }
            Keyframe a = keys[lo], b = keys[hi];
            double dx = (double)b.time - a.time;
            double t = ((double)x - a.time) / dx, t2 = t * t, t3 = t2 * t;
            return (float)((2 * t3 - 3 * t2 + 1) * a.value +
                (t3 - 2 * t2 + t) * dx * a.outTangent +
                (-2 * t3 + 3 * t2) * b.value + (t3 - t2) * dx * b.inTangent);
        }
    }
    public static class Debug
    {
        public static readonly List<string> Messages = new();
        public static void Log(object value) => Messages.Add(value.ToString());
        public static void LogWarning(object value) => Messages.Add(value.ToString());
        public static void LogError(object value) => Messages.Add(value.ToString());
    }
}
namespace UnityEngine.Rendering { public static class GraphicsSettings { public static bool lightsUseLinearIntensity; } }
namespace HarmonyLib
{
    public sealed class HarmonyMethod
    {
        public readonly MethodInfo method;
        public HarmonyMethod(Type type, string name) { method = type.GetMethod(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static); }
    }
    public sealed class Harmony
    {
        public static readonly List<(string id, MethodInfo target, HarmonyMethod prefix)> Patches = new();
        public static readonly List<string> Removed = new();
        public static bool FailPatch;
        private readonly string id;
        public Harmony(string id) { this.id = id; }
        public void Patch(MethodInfo target, HarmonyMethod prefix = null, HarmonyMethod postfix = null)
        {
            Patches.Add((id, target, prefix));
            if (FailPatch) throw new InvalidOperationException("simulated Harmony install failure");
        }
        public void UnpatchAll(string owner) { Patches.RemoveAll(p => p.id == owner); Removed.Add(owner); }
    }
}
namespace Kopernicus.Components
{
    public class KopernicusStar : Sun
    {
        public LightShifter shifter;
        private void LateUpdate() { }
    }
    public class LightShifter
    {
        public FloatCurve intensityCurve = new(), scaledIntensityCurve = new(), ivaIntensityCurve = new(), brightnessCurve = new();
        public UnityEngine.Color sunlightColor, scaledSunlightColor, ivaSunColor, sunLensFlareColor;
        public double au = 185501359668;
        // Sentinels: the feature must never modify these non-owned fields.
        public double solarLuminosity = 1205.714321948928, solarInsolation = 0.17, radiationFactor = 1.2;
        public UnityEngine.Color ambientLightColor = new(.1f, .2f, .3f, .4f);
        public object sunFlare = new();
        public float fadeStart = .2f, fadeEnd = .8f, sunlightShadowStrength = .9f;
    }
}
