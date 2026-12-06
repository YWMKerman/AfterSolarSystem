// Host-side tests use the production source and real Harmony CodeInstruction.
// Small KSP/Unity stand-ins avoid starting or executing the game outside Unity.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using KSP.UI;
using KSP.UI.Screens;
using ASSBodyFix;

public sealed class KSPAssembly : Attribute { public KSPAssembly(string n, int a, int b) {} }
public sealed class KSPAddon : Attribute
{
    public enum Startup { MainMenu }
    public KSPAddon(Startup s, bool once) {}
}
public sealed class CelestialBody
{
    public string name;
    public double Radius;
    public double GeeASL;
    public double atmosphereTemperatureSeaLevel;
    public bool atmosphere;
    public double atmospherePressureSeaLevel;
    public UnityEngine.GameObject scaledBody;
}
public enum GameScenes { MAINMENU, TRACKSTATION, FLIGHT, SPACECENTER }
public static class HighLogic
{
    public static GameScenes LoadedScene;
    public static bool LoadedSceneIsFlight { get { return LoadedScene == GameScenes.FLIGHT; } }
}
public static class MapView { public static bool MapIsEnabled; }
public sealed class MapObject { public CelestialBody celestialBody; }
public sealed class PlanetariumCamera
{
    public static PlanetariumCamera fetch;
    public static UnityEngine.Camera Camera;
    public MapObject target;
}
public static class PhysicsGlobals { public static double GravitationalAcceleration = 9.80665; }
public static class FlightGlobals { public static List<CelestialBody> Bodies = new List<CelestialBody>(); }
public sealed class ScaledCamera { public static ScaledCamera Instance; public UnityEngine.Camera cam; public bool isActiveAndEnabled = true; }
public static class ScaledSpace { public static double InverseScaleFactor = 1.0 / 6000.0; }
public sealed class TestGameEvent<T>
{
    private event Action<T> Callback;
    public void Add(Action<T> callback) { Callback += callback; }
    public void Remove(Action<T> callback) { Callback -= callback; }
    public void Fire(T value) { Callback?.Invoke(value); }
    public int SubscriberCount { get { return Callback == null ? 0 : Callback.GetInvocationList().Length; } }
}
public static class GameEvents
{
    public static readonly TestGameEvent<GameScenes> onGameSceneLoadRequested = new TestGameEvent<GameScenes>();
    public static readonly TestGameEvent<GameScenes> onLevelWasLoaded = new TestGameEvent<GameScenes>();
}
public static class KSPUtil
{
    public static CultureInfo Culture = CultureInfo.InvariantCulture;
    public static string LocalizeNumber(double number, string format) { return number.ToString(format, Culture); }
}
namespace UnityEngine
{
    // These stand-ins provide explicit events/state only. They do not reproduce
    // Unity's native camera rendering, frame scheduling, or destroyed-object nulls.
    public class Object
    {
        public static void Destroy(Object value) {}
        public static void DontDestroyOnLoad(Object value) {}
    }
    public struct Vector3 { public float x, y, z; }
    public sealed class Transform { public Vector3 position; }
    public sealed class GameObject : Object
    {
        public Transform transform = new Transform();
        public bool activeInHierarchy = true;
        public int layer = 9;
        public Renderer renderer;
        public GameObject() { renderer = new Renderer {gameObject=this}; }
        public T GetComponent<T>() where T: class { return renderer as T; }
    }
    public sealed class Renderer : Object { public bool enabled = true; public GameObject gameObject; }
    public class MonoBehaviour : Object
    {
        public bool enabled = true;
        public GameObject gameObject = new GameObject();
    }
    public sealed class Camera : Object
    {
        public static event Action<Camera> onPreCull;
        public static int SubscriberCount { get { return onPreCull == null ? 0 : onPreCull.GetInvocationList().Length; } }
        public static void FirePreCull(Camera camera) { onPreCull?.Invoke(camera); }
        public string name = "Test scaled camera";
        public int cullingMask = -1;
        public float nearClipPlane = 0.2f;
        public float farClipPlane = 1000000000f;
        public bool isActiveAndEnabled = true;
        public Transform transform = new Transform();
    }
    public static class Debug
    {
        public static void Log(object message) {}
        public static void LogWarning(object message) {}
        public static void LogError(object message) { throw new Exception(message.ToString()); }
    }
}
namespace KSP.Localization
{
    public static class Localizer
    {
        public static string Language = "en-us";
        public static string Format(string key)
        {
            if (key == "#autoLOC_7001411") return Language == "zh-cn" ? "米" : "m";
            if (key == "#autoLOC_7001405") return Language == "zh-cn" ? "千米" : "km";
            if (key == "#autoLOC_7001406") return Language == "zh-cn" ? "开尔文" : "K";
            if (key == "#autoLOC_462459") return Language == "zh-cn" ? "海平面温度" : "Sea level temperature";
            if (key == "#autoLOC_7001058") return Language == "zh-cn" ? "温度" : "Temperature";
            if (key == "#autoLOC_7001419") return "atm";
            if (key == "#autoLOC_462456") return Language == "zh-cn" ? "大气压" : "Atmospheric pressure";
            if (key == "#autoLOC_462429") return Language == "zh-cn" ? "海平面重力加速度" : "Sea level gravity";
            if (key == "#ASS_BodyFix_SeaLevelGravity") return Language == "zh-cn" ? "海平面重力" : "Sea-level gravity";
            if (key == "#autoLOC_7001413") return "g";
            return key;
        }
    }
}
namespace KSP.UI
{
    public class GenericCascadingList
    {
        public readonly List<string> Values = new List<string>();
        public readonly List<string> Labels = new List<string>();
        public string CreateBody(string label, string value) { Labels.Add(label); Values.Add(value); return value; }
        public void Clear() { Labels.Clear(); Values.Clear(); }
    }
}
namespace KSP.UI.Screens
{
    public class KbApp_PlanetParameters
    {
        public CelestialBody currentBody;
        public GenericCascadingList cascadingList = new GenericCascadingList();
        public void CreatePhysicalCharacteristics() {}
        public void CreateAtmosphericCharacteristics() {}
    }
}
internal static class Program
{
    private sealed class KopRuntimeFixture
    {
        private void CreateAtmosphericCharacteristics(CelestialBody body, GenericCascadingList list) {}
        private void CreateAtmosphericCharacteristics(CelestialBody body) {}
        private void CreateAtmosphericCharacteristics(GenericCascadingList list, CelestialBody body) {}
    }
    private sealed class WrongKopOverload
    {
        private void CreateAtmosphericCharacteristics(object body, GenericCascadingList list) {}
    }
    private sealed class StaticKopOverload
    {
        private static void CreateAtmosphericCharacteristics(CelestialBody body, GenericCascadingList list) {}
    }
    private static int checks;
    private static void Check(bool condition, string message)
    {
        checks++;
        if (!condition) throw new Exception(message);
    }
    private static MethodInfo Method(Type type, string name) { return type.GetMethod(name); }
    private static FieldInfo Field(Type type, string name) { return type.GetField(name); }
    private static List<CodeInstruction> Fixture(Label incoming)
    {
        var concat = typeof(string).GetMethod("Concat", new[] { typeof(string), typeof(string) });
        return new List<CodeInstruction>
        {
            new CodeInstruction(OpCodes.Ldarg_0),
            new CodeInstruction(OpCodes.Ldfld, Field(typeof(KbApp_PlanetParameters), "cascadingList")),
            new CodeInstruction(OpCodes.Ldstr, "#autoLOC_462417"),
            new CodeInstruction(OpCodes.Call, Method(typeof(KSP.Localization.Localizer), "Format")),
            new CodeInstruction(OpCodes.Ldarg_0),
            new CodeInstruction(OpCodes.Ldfld, Field(typeof(KbApp_PlanetParameters), "currentBody")),
            new CodeInstruction(OpCodes.Ldfld, Field(typeof(CelestialBody), "Radius")),
            new CodeInstruction(OpCodes.Ldc_R8, 1000.0),
            new CodeInstruction(OpCodes.Div),
            new CodeInstruction(OpCodes.Ldstr, "N0"),
            new CodeInstruction(OpCodes.Call, Method(typeof(KSPUtil), "LocalizeNumber")),
            new CodeInstruction(OpCodes.Ldstr, " "),
            new CodeInstruction(OpCodes.Call, concat),
            new CodeInstruction(OpCodes.Ldstr, "#autoLOC_7001405"),
            new CodeInstruction(OpCodes.Call, Method(typeof(KSP.Localization.Localizer), "Format")),
            new CodeInstruction(OpCodes.Call, concat),
            new CodeInstruction(OpCodes.Br, incoming),
            new CodeInstruction(OpCodes.Callvirt, Method(typeof(GenericCascadingList), "CreateBody")) { labels = new List<Label> { incoming } },
            new CodeInstruction(OpCodes.Pop),
            new CodeInstruction(OpCodes.Ldarg_0),
            new CodeInstruction(OpCodes.Ldfld, Field(typeof(KbApp_PlanetParameters), "cascadingList")),
            new CodeInstruction(OpCodes.Ldstr, "Surface area"),
            new CodeInstruction(OpCodes.Ldstr, "9.762E+5 m²"),
            new CodeInstruction(OpCodes.Callvirt, Method(typeof(GenericCascadingList), "CreateBody")),
            new CodeInstruction(OpCodes.Pop),
            new CodeInstruction(OpCodes.Ret)
        };
    }
    private static void Emit(ILGenerator il, CodeInstruction c)
    {
        foreach (Label label in c.labels) il.MarkLabel(label);
        if (c.operand == null) il.Emit(c.opcode);
        else if (c.operand is MethodInfo) il.Emit(c.opcode, (MethodInfo)c.operand);
        else if (c.operand is FieldInfo) il.Emit(c.opcode, (FieldInfo)c.operand);
        else if (c.operand is Label) il.Emit(c.opcode, (Label)c.operand);
        else if (c.operand is string) il.Emit(c.opcode, (string)c.operand);
        else if (c.operand is double) il.Emit(c.opcode, (double)c.operand);
        else throw new Exception("Unsupported fixture operand");
    }
    private static List<CodeInstruction> TemperatureFixture(Label incoming)
    {
        // The label/field/unit/CreateBody order mirrors the inspected KSP 1.12
        // method, with a deliberate incoming branch to exercise label relocation.
        var codes = Fixture(incoming);
        codes[2].operand = "#autoLOC_462459";
        codes[6].operand = Field(typeof(CelestialBody), "atmosphereTemperatureSeaLevel");
        codes[7] = new CodeInstruction(OpCodes.Nop);
        codes[8] = new CodeInstruction(OpCodes.Nop);
        codes[9].operand = "0.##";
        codes[13].operand = "#autoLOC_7001406";
        codes[21].operand = "Atmospheric pressure";
        codes[22].operand = "1.46521 atm";
        return codes;
    }
    private static void TestTemperature()
    {
        var expected = new Dictionary<double, string>
        {
            {304.44, "31.29 °C"}, {273.15, "0 °C"}, {0, "-273.15 °C"},
            {134, "-139.15 °C"}, {897.64, "624.49 °C"}
        };
        foreach (var pair in expected)
        {
            var body = new CelestialBody {Radius=278.719, atmosphereTemperatureSeaLevel=pair.Key};
            Check(TemperaturePatch.FormatTemperature("STOCK", body) == "<color=#b8f4d1>" + pair.Value + "</color>", "Celsius conversion: " + pair.Key);
            Check(body.atmosphereTemperatureSeaLevel == pair.Key && body.Radius == 278.719, "Formatting must not mutate physics");
        }
        foreach (double kelvin in new[] {-1.0, double.NaN, double.PositiveInfinity, double.NegativeInfinity})
            Check(TemperaturePatch.FormatTemperature("exact original temperature", new CelestialBody {atmosphereTemperatureSeaLevel=kelvin}) == "exact original temperature", "Invalid Kelvin fallback: " + kelvin);
        Check(TemperaturePatch.FormatTemperature("NULL", null) == "NULL", "Null temperature body");
        KSPUtil.Culture = CultureInfo.GetCultureInfo("de-DE");
        Check(TemperaturePatch.FormatTemperature("STOCK", new CelestialBody {atmosphereTemperatureSeaLevel=304.44}).Contains("31,29 °C"), "Localized Celsius number");
        KSPUtil.Culture = CultureInfo.InvariantCulture;

        var dm = new DynamicMethod("PatchedTemperatureFixture", typeof(void), new[] {typeof(KbApp_PlanetParameters)}, typeof(Program).Module, true);
        ILGenerator il = dm.GetILGenerator();
        Label incoming = il.DefineLabel();
        var original = TemperatureFixture(incoming);
        var patched = TemperaturePatch.Transpiler(original).ToList();
        Check(patched.Count == original.Count + 3, "Temperature injects exactly three instructions");
        int helperIndex = patched.FindIndex(c => c.operand is MethodInfo && ((MethodInfo)c.operand).Name == "FormatTemperature");
        Check(helperIndex > 1 && patched[helperIndex-2].labels.Contains(incoming), "Temperature branch executes helper");
        Check(patched[2].opcode == OpCodes.Ldstr && Equals(patched[2].operand, "#autoLOC_7001058"), "Temperature row uses generic stock localization label");
        foreach (CodeInstruction c in patched) Emit(il, c);
        var execute = (Action<KbApp_PlanetParameters>)dm.CreateDelegate(typeof(Action<KbApp_PlanetParameters>));
        foreach (string language in new[] {"en-us", "zh-cn"})
        {
            KSP.Localization.Localizer.Language = language;
            foreach (var pair in expected)
            {
                var panel = new KbApp_PlanetParameters {currentBody = new CelestialBody {atmosphereTemperatureSeaLevel=pair.Key}};
                execute(panel);
                Check(panel.cascadingList.Values[0] == "<color=#b8f4d1>" + pair.Value + "</color>", "Emitted Celsius row: " + pair.Key + "/" + language);
                Check(panel.cascadingList.Labels[0] == (language == "zh-cn" ? "温度" : "Temperature"), "Localized temperature label");
                Check(panel.cascadingList.Values[1] == "1.46521 atm" && panel.cascadingList.Labels[1] == "Atmospheric pressure", "Other atmospheric rows untouched");
            }
        }
        KSP.Localization.Localizer.Language = "en-us";
        var missing = TemperatureFixture(incoming);
        missing[13].operand = "unknown unit";
        Check(TemperaturePatch.Transpiler(missing).Count() == missing.Count, "Unrecognized temperature row preserved");
        Check(Equals(missing[2].operand, "#autoLOC_462459"), "Label remains sea-level when value matching fails");
        var duplicate = TemperatureFixture(incoming);
        duplicate.Add(new CodeInstruction(OpCodes.Ldstr, "#autoLOC_462459"));
        Check(TemperaturePatch.Transpiler(duplicate).Count() == duplicate.Count, "Ambiguous temperature labels preserved");
        Check(Equals(duplicate[2].operand, "#autoLOC_462459"), "Ambiguous label unchanged");
        var protectedCall = TemperatureFixture(incoming);
        protectedCall[17].blocks.Add(new ExceptionBlock(ExceptionBlockType.BeginExceptionBlock));
        Check(TemperaturePatch.Transpiler(protectedCall).Count() == protectedCall.Count, "Temperature exception boundary preserved");
        Check(Equals(protectedCall[2].operand, "#autoLOC_462459"), "Protected temperature label unchanged");
    }
    private static void CheckNear(UnityEngine.Camera camera, float expected, string message)
    {
        Check(Math.Abs(camera.nearClipPlane - expected) <= 0.0000001f, message);
    }
    private static List<CodeInstruction> KopernicusFixture(Label incoming, Label done)
    {
        // Relevant row-building subset of the inspected Kopernicus method:
        // instance arg0, body arg1, list arg2; rows require atmosphere && pressure > 0.
        var concat = typeof(string).GetMethod("Concat", new[] {typeof(string), typeof(string)});
        return new List<CodeInstruction>
        {
            new CodeInstruction(OpCodes.Ldarg_1),
            new CodeInstruction(OpCodes.Ldfld, Field(typeof(CelestialBody), "atmosphere")),
            new CodeInstruction(OpCodes.Brfalse, done),
            new CodeInstruction(OpCodes.Ldarg_1),
            new CodeInstruction(OpCodes.Ldfld, Field(typeof(CelestialBody), "atmospherePressureSeaLevel")),
            new CodeInstruction(OpCodes.Ldc_R8, 0.0),
            new CodeInstruction(OpCodes.Cgt),
            new CodeInstruction(OpCodes.Brfalse, done),
            new CodeInstruction(OpCodes.Ldarg_2),
            new CodeInstruction(OpCodes.Ldstr, "Atmospheric pressure"),
            new CodeInstruction(OpCodes.Ldarg_1),
            new CodeInstruction(OpCodes.Ldfld, Field(typeof(CelestialBody), "atmospherePressureSeaLevel")),
            new CodeInstruction(OpCodes.Ldc_R8, 101.324996948242),
            new CodeInstruction(OpCodes.Div),
            new CodeInstruction(OpCodes.Ldstr, "0.#####"),
            new CodeInstruction(OpCodes.Call, Method(typeof(KSPUtil), "LocalizeNumber")),
            new CodeInstruction(OpCodes.Ldstr, " "),
            new CodeInstruction(OpCodes.Call, concat),
            new CodeInstruction(OpCodes.Ldstr, "#autoLOC_7001419"),
            new CodeInstruction(OpCodes.Call, Method(typeof(KSP.Localization.Localizer), "Format")),
            new CodeInstruction(OpCodes.Call, concat),
            new CodeInstruction(OpCodes.Callvirt, Method(typeof(GenericCascadingList), "CreateBody")),
            new CodeInstruction(OpCodes.Pop),
            new CodeInstruction(OpCodes.Ldarg_2),
            new CodeInstruction(OpCodes.Ldstr, "#autoLOC_462459"),
            new CodeInstruction(OpCodes.Call, Method(typeof(KSP.Localization.Localizer), "Format")),
            new CodeInstruction(OpCodes.Ldarg_1),
            new CodeInstruction(OpCodes.Ldfld, Field(typeof(CelestialBody), "atmosphereTemperatureSeaLevel")),
            new CodeInstruction(OpCodes.Ldstr, "0.##"),
            new CodeInstruction(OpCodes.Call, Method(typeof(KSPUtil), "LocalizeNumber")),
            new CodeInstruction(OpCodes.Ldstr, " "),
            new CodeInstruction(OpCodes.Call, concat),
            new CodeInstruction(OpCodes.Ldstr, "#autoLOC_7001406"),
            new CodeInstruction(OpCodes.Call, Method(typeof(KSP.Localization.Localizer), "Format")),
            new CodeInstruction(OpCodes.Call, concat),
            new CodeInstruction(OpCodes.Br, incoming),
            new CodeInstruction(OpCodes.Callvirt, Method(typeof(GenericCascadingList), "CreateBody")) {labels=new List<Label>{incoming}},
            new CodeInstruction(OpCodes.Pop),
            new CodeInstruction(OpCodes.Ret) {labels=new List<Label>{done}}
        };
    }
    private static Action<KopRuntimeFixture,CelestialBody,GenericCascadingList> CompileKopFixture(bool applyPatch)
    {
        var dm = new DynamicMethod("KopPanel_" + applyPatch, typeof(void),
            new[] {typeof(KopRuntimeFixture),typeof(CelestialBody),typeof(GenericCascadingList)}, typeof(Program).Module,true);
        var il = dm.GetILGenerator();
        var codes = KopernicusFixture(il.DefineLabel(),il.DefineLabel());
        if (applyPatch) codes = KopernicusTemperaturePatch.Transpiler(codes).ToList();
        foreach (var code in codes) Emit(il,code);
        return (Action<KopRuntimeFixture,CelestialBody,GenericCascadingList>)dm.CreateDelegate(typeof(Action<KopRuntimeFixture,CelestialBody,GenericCascadingList>));
    }
    private static void TestKopernicusTemperature()
    {
        var target = KopernicusTemperaturePatch.FindTarget(typeof(KopRuntimeFixture));
        Check(target != null && target.IsPrivate && !target.IsStatic, "Resolve private Kopernicus instance method");
        Check(target.GetParameters().Select(p=>p.ParameterType).SequenceEqual(new[] {typeof(CelestialBody),typeof(GenericCascadingList)}), "Resolve exact overload with body then list");
        Check(KopernicusTemperaturePatch.FindTarget(typeof(WrongKopOverload)) == null, "Wrong Kopernicus parameter types rejected");
        Check(KopernicusTemperaturePatch.FindTarget(typeof(StaticKopOverload)) == null, "Static Kopernicus method rejected");
        Check(KopernicusTemperaturePatch.FindTarget(null) == null, "Missing Kopernicus type is optional");

        var dm = new DynamicMethod("KopProbe",typeof(void),Type.EmptyTypes);
        var il = dm.GetILGenerator();
        var incoming = il.DefineLabel();
        var done = il.DefineLabel();
        var original = KopernicusFixture(incoming,done);
        var patched = KopernicusTemperaturePatch.Transpiler(original).ToList();
        Check(patched.Count == original.Count+2, "Kopernicus injects body argument plus formatter only");
        int helperIndex = patched.FindIndex(c=>c.operand is MethodInfo && ((MethodInfo)c.operand).Name=="FormatTemperature");
        Check(helperIndex>0 && patched[helperIndex-1].opcode==OpCodes.Ldarg_1 && patched[helperIndex-1].labels.Contains(incoming), "Kopernicus incoming branch targets arg1 helper path");
        Check(patched[24].opcode==OpCodes.Ldstr && Equals(patched[24].operand,"#autoLOC_7001058"), "Kopernicus changes only matched temperature label");

        var stockDm = new DynamicMethod("StockBeforeKopRebuild",typeof(void),new[]{typeof(KbApp_PlanetParameters)},typeof(Program).Module,true);
        var stockIl=stockDm.GetILGenerator();
        foreach(var code in TemperaturePatch.Transpiler(TemperatureFixture(stockIl.DefineLabel()))) Emit(stockIl,code);
        var stock=(Action<KbApp_PlanetParameters>)stockDm.CreateDelegate(typeof(Action<KbApp_PlanetParameters>));
        var unpatchedKop=CompileKopFixture(false);
        var fixedKop=CompileKopFixture(true);
        var runtime=new KopRuntimeFixture();
        foreach (string language in new[]{"en-us","zh-cn"})
        {
            KSP.Localization.Localizer.Language=language;
            foreach(var pair in new Dictionary<double,string>{{173.81,"-99.34 °C"},{304.44,"31.29 °C"}})
            {
                var body=new CelestialBody {atmosphere=true,atmospherePressureSeaLevel=101.324996948242,atmosphereTemperatureSeaLevel=pair.Key};
                var panel=new KbApp_PlanetParameters {currentBody=body};
                stock(panel);
                Check(panel.cascadingList.Values[0]=="<color=#b8f4d1>"+pair.Value+"</color>","Stock first displays Celsius before rebuild");
                // Reproduce CallbackAfterActivate: erase stock rows, then call
                // the separately implemented Kopernicus method on the same list.
                panel.cascadingList.Clear();
                unpatchedKop(runtime,body,panel.cascadingList);
                Check(panel.cascadingList.Values[1]==KSPUtil.LocalizeNumber(pair.Key,"0.##")+" "+KSP.Localization.Localizer.Format("#autoLOC_7001406"),"Regression reproduced: unpatched Kop rebuild restores Kelvin");
                Check(panel.cascadingList.Labels[1]==KSP.Localization.Localizer.Format("#autoLOC_462459"),"Regression reproduced: original sea-level label returns");
                panel.cascadingList.Clear();
                fixedKop(runtime,body,panel.cascadingList);
                Check(panel.cascadingList.Values[1]=="<color=#b8f4d1>"+pair.Value+"</color>","Patched rebuild keeps final visible Celsius: "+pair.Key);
                Check(panel.cascadingList.Labels[1]==KSP.Localization.Localizer.Format("#autoLOC_7001058"),"Patched rebuild keeps localized generic temperature label");
                Check(panel.cascadingList.Values[0]=="1 atm" && panel.cascadingList.Labels[0]=="Atmospheric pressure","Kopernicus pressure row unchanged");
                Check(body.atmosphere && body.atmospherePressureSeaLevel==101.324996948242 && body.atmosphereTemperatureSeaLevel==pair.Key,"Kopernicus formatting leaves atmosphere data untouched");
            }
        }
        KSP.Localization.Localizer.Language="en-us";
        foreach(var body in new[]{
            new CelestialBody {atmosphere=false,atmospherePressureSeaLevel=101.325,atmosphereTemperatureSeaLevel=304.44},
            new CelestialBody {atmosphere=true,atmospherePressureSeaLevel=0,atmosphereTemperatureSeaLevel=304.44},
            new CelestialBody {atmosphere=true,atmospherePressureSeaLevel=-1,atmosphereTemperatureSeaLevel=304.44}})
        {
            var before=new GenericCascadingList(); var after=new GenericCascadingList();
            unpatchedKop(runtime,body,before); fixedKop(runtime,body,after);
            Check(before.Values.Count==0 && after.Values.Count==0,"Kopernicus airless/zero-pressure visibility rule preserved");
        }
        foreach(string defect in new[]{"label","unit","argument","field","duplicate","exception"})
        {
            var codes=KopernicusFixture(incoming,done);
            if(defect=="label") codes[24].operand="unrecognized label";
            if(defect=="unit") codes[32].operand="unrecognized unit";
            if(defect=="argument") codes[26].opcode=OpCodes.Ldarg_0;
            if(defect=="field") codes[27].operand=Field(typeof(CelestialBody),"Radius");
            if(defect=="duplicate") codes.Add(new CodeInstruction(OpCodes.Ldstr,"#autoLOC_462459"));
            if(defect=="exception") codes[36].blocks.Add(new ExceptionBlock(ExceptionBlockType.BeginExceptionBlock));
            string originalLabel=(string)codes[24].operand;
            var result=KopernicusTemperaturePatch.Transpiler(codes).ToList();
            Check(result.Count==codes.Count,"Kopernicus unsupported pattern skipped: "+defect);
            Check(Equals(result[24].operand,originalLabel),"Kopernicus skipped pattern preserves label: "+defect);
            Check(result[36].labels.Contains(incoming),"Kopernicus skipped pattern preserves branch target: "+defect);
        }
    }
    private static void TestCamera()
    {
        double near;
        Check(SmallBodyCameraPolicy.TryGetNearPlane(56.126, 0.15, 1.0/6000.0, 0.2, out near)
            && Math.Abs(near * 6000.0 - 5.6126) < 1e-9, "Dimorphos near plane is about 5.61 m");
        Check(SmallBodyCameraPolicy.TryGetNearPlane(278.719, 0.4, 1.0/6000.0, 0.2, out near)
            && Math.Abs(near * 6000.0 - 27.8719) < 1e-9, "Didymos near plane is about 27.87 m");
        Check(!SmallBodyCameraPolicy.TryGetNearPlane(56.126, 1.0, 1.0/6000.0, 0.2, out near), "Zoomed-out view does not reduce precision");
        Check(!SmallBodyCameraPolicy.TryGetNearPlane(1500.0, 0.1, 1.0/6000.0, 0.2, out near), "1500 m boundary is excluded");
        Check(!SmallBodyCameraPolicy.TryGetNearPlane(56.126, 0.01, 1.0/6000.0, 0.00001, out near), "Never increase existing smaller near plane");
        foreach (double bad in new[] {0.0, -1.0, double.NaN, double.PositiveInfinity})
        {
            Check(!SmallBodyCameraPolicy.TryGetNearPlane(bad, 0.15, 1.0/6000.0, 0.2, out near), "Reject invalid radius: " + bad);
            Check(!SmallBodyCameraPolicy.TryGetNearPlane(56.126, bad, 1.0/6000.0, 0.2, out near), "Reject invalid distance: " + bad);
            Check(!SmallBodyCameraPolicy.TryGetNearPlane(56.126, 0.15, bad, 0.2, out near), "Reject invalid scale: " + bad);
            Check(!SmallBodyCameraPolicy.TryGetNearPlane(56.126, 0.15, 1.0/6000.0, bad, out near), "Reject invalid original plane: " + bad);
        }
        Check(SmallBodyCameraPolicy.TryGetNearPlane(0.00001, 0.1, 1.0/6000.0, 0.2, out near)
            && near == SmallBodyCameraPolicy.MinimumNearPlane, "Positive lower bound for extremely tiny objects");

        var camera = new UnityEngine.Camera();
        camera.transform.position = new UnityEngine.Vector3 {x=0.15f};
        var otherCamera = new UnityEngine.Camera();
        var body = new CelestialBody {name="_Dimorphos", Radius=56.126, scaledBody=new UnityEngine.GameObject()};
        FlightGlobals.Bodies = new List<CelestialBody> {body};
        PlanetariumCamera.Camera = camera;
        PlanetariumCamera.fetch = new PlanetariumCamera {target=new MapObject {celestialBody=body}};
        HighLogic.LoadedScene = GameScenes.TRACKSTATION;
        MapView.MapIsEnabled = false;
        var addon = new MapCameraFix();
        addon.Awake();
        addon.OnEnable();
        try
        {
            Check(UnityEngine.Camera.SubscriberCount == 1 && GameEvents.onGameSceneLoadRequested.SubscriberCount == 1
                && GameEvents.onLevelWasLoaded.SubscriberCount == 1, "Addon subscribes once");
            addon.OnEnable();
            Check(UnityEngine.Camera.SubscriberCount == 1, "Repeated enable does not duplicate callback");
            UnityEngine.Camera.FirePreCull(otherCamera);
            CheckNear(camera, 0.2f, "Unrelated camera callback cannot apply patch");
            UnityEngine.Camera.FirePreCull(camera);
            float reduced = camera.nearClipPlane;
            CheckNear(camera, (float)(56.126/6000.0*0.1), "Tracking station camera receives body-relative near plane");
            CheckNear(otherCamera, 0.2f, "Other rendering cameras unchanged");
            Check(camera.farClipPlane == 1000000000f && body.Radius == 56.126, "No far plane or body radius change");
            UnityEngine.Camera.FirePreCull(camera);
            CheckNear(camera, reduced, "Repeated rendering does not progressively shrink near plane");

            camera.transform.position = new UnityEngine.Vector3 {x=2.0f};
            addon.Update();
            UnityEngine.Camera.FirePreCull(camera);
            CheckNear(camera, 0.2f, "Zooming out restores saved value");
            camera.transform.position = new UnityEngine.Vector3 {x=0.15f};
            UnityEngine.Camera.FirePreCull(camera);
            PlanetariumCamera.fetch.target.celestialBody = new CelestialBody {name="Mars", Radius=3389500, scaledBody=new UnityEngine.GameObject()};
            addon.Update();
            CheckNear(camera, reduced, "Changing focus keeps nearby small body protected");
            PlanetariumCamera.fetch.target.celestialBody = body;
            UnityEngine.Camera.FirePreCull(camera);
            var replacement = new UnityEngine.Camera();
            replacement.nearClipPlane = 0.3f;
            replacement.transform.position = camera.transform.position;
            PlanetariumCamera.Camera = replacement;
            UnityEngine.Camera.FirePreCull(replacement);
            CheckNear(camera, 0.2f, "Changing camera restores previous camera");
            CheckNear(replacement, reduced, "Replacement camera independently receives patch");
            HighLogic.LoadedScene = GameScenes.SPACECENTER;
            addon.Update();
            CheckNear(replacement, 0.3f, "Replacement restores its own baseline");

            PlanetariumCamera.Camera = camera;
            HighLogic.LoadedScene = GameScenes.FLIGHT;
            MapView.MapIsEnabled = false;
            UnityEngine.Camera.FirePreCull(camera);
            CheckNear(camera, 0.2f, "Normal flight remains unaffected");
            MapView.MapIsEnabled = true;
            UnityEngine.Camera.FirePreCull(camera);
            CheckNear(camera, reduced, "Flight map enables fix");
            MapView.MapIsEnabled = false;
            UnityEngine.Camera.FirePreCull(otherCamera);
            CheckNear(camera, 0.2f, "Map exit restores even before next map-camera render");

            HighLogic.LoadedScene = GameScenes.TRACKSTATION;
            UnityEngine.Camera.FirePreCull(camera);
            GameEvents.onGameSceneLoadRequested.Fire(GameScenes.FLIGHT);
            CheckNear(camera, 0.2f, "Scene-load request immediately restores camera");
            UnityEngine.Camera.FirePreCull(camera);
            CheckNear(camera, 0.2f, "Transition prevents repatching stale scene");
            GameEvents.onLevelWasLoaded.Fire(GameScenes.TRACKSTATION);
            UnityEngine.Camera.FirePreCull(camera);
            CheckNear(camera, reduced, "New scene can reapply adjustment");

            camera.nearClipPlane = 0.4f;
            UnityEngine.Camera.FirePreCull(camera);
            CheckNear(camera, reduced, "External larger value is used as new baseline");
            camera.transform.position = new UnityEngine.Vector3 {x=2.0f};
            addon.Update();
            UnityEngine.Camera.FirePreCull(camera);
            CheckNear(camera, 0.4f, "Restoration preserves updated external baseline");
            camera.nearClipPlane = 0.2f;
            camera.transform.position = new UnityEngine.Vector3 {x=0.15f};
            UnityEngine.Camera.FirePreCull(camera);
            camera.nearClipPlane = 0.00001f;
            UnityEngine.Camera.FirePreCull(camera);
            CheckNear(camera, 0.00001f, "Smaller external override stays untouched");
            camera.nearClipPlane = 0.2f;
            UnityEngine.Camera.FirePreCull(camera);
            camera.nearClipPlane = 0.015f;
            addon.OnDisable();
            CheckNear(camera, 0.015f, "Disable does not overwrite a newer external write");
            Check(UnityEngine.Camera.SubscriberCount == 0 && GameEvents.onGameSceneLoadRequested.SubscriberCount == 0
                && GameEvents.onLevelWasLoaded.SubscriberCount == 0, "Disable unsubscribes all callbacks");
            addon.OnEnable();
            camera.nearClipPlane = 0.2f;
            UnityEngine.Camera.FirePreCull(camera);
            addon.OnDisable();
            CheckNear(camera, 0.2f, "Disable normally restores original value");
            UnityEngine.Camera.FirePreCull(camera);
            CheckNear(camera, 0.2f, "Disabled addon no longer touches camera");
            addon.OnEnable();
            UnityEngine.Camera.FirePreCull(camera);
            addon.OnDestroy();
            CheckNear(camera, 0.2f, "Destroy restores original value");
            Check(UnityEngine.Camera.SubscriberCount == 0, "Destroy removes callback");
        }
        finally
        {
            addon.OnDestroy();
            PlanetariumCamera.fetch = null;
            PlanetariumCamera.Camera = null;
            FlightGlobals.Bodies.Clear();
            ScaledCamera.Instance = null;
            HighLogic.LoadedScene = GameScenes.MAINMENU;
            MapView.MapIsEnabled = false;
        }
    }
    public static void Main()
    {
        var expected = new Dictionary<double, string>
        {
            {0, "0 m"}, {0.0001, "0.0001 m"}, {0.1, "0.1 m"},
            {278.719, "278.719 m"}, {400, "400 m"}, {1499.5, "1499.5 m"}
        };
        foreach (var pair in expected)
        {
            var b = new CelestialBody { Radius = pair.Key };
            Check(RadiusPatch.FormatRadius("STOCK", b) == " <color=#b8f4d1>" + pair.Value + "</color>", "Small radius " + pair.Key);
            Check(b.Radius == pair.Key, "Radius must not be mutated");
        }
        foreach (double r in new[] {1500.0, 1500.001, 600000.0, -1.0, double.NaN, double.PositiveInfinity, double.NegativeInfinity})
            Check(RadiusPatch.FormatRadius("exact stock text", new CelestialBody { Radius = r }) == "exact stock text", "Preserve stock: " + r);
        Check(RadiusPatch.FormatRadius("NULL", null) == "NULL", "Null body");
        KSP.Localization.Localizer.Language = "zh-cn";
        Check(RadiusPatch.FormatRadius("STOCK", new CelestialBody {Radius=278.719}).Contains("278.719 米"), "Chinese unit");
        KSPUtil.Culture = CultureInfo.GetCultureInfo("de-DE");
        Check(RadiusPatch.FormatRadius("STOCK", new CelestialBody {Radius=278.719}).Contains("278,719 米"), "Localized number formatting");
        KSPUtil.Culture = CultureInfo.InvariantCulture;
        KSP.Localization.Localizer.Language = "en-us";

        var dm = new DynamicMethod("PatchedPanelFixture", typeof(void), new[] {typeof(KbApp_PlanetParameters)}, typeof(Program).Module, true);
        ILGenerator il = dm.GetILGenerator();
        Label incoming = il.DefineLabel();
        List<CodeInstruction> original = Fixture(incoming);
        var patched = RadiusPatch.Transpiler(original).ToList();
        Check(patched.Count == original.Count + 3, "Exactly three injected instructions");
        int helperIndex = patched.FindIndex(c => c.operand is MethodInfo && ((MethodInfo)c.operand).Name == "FormatRadius");
        Check(helperIndex > 1 && patched[helperIndex-2].labels.Contains(incoming), "Incoming branch redirected before helper");
        foreach (CodeInstruction c in patched) Emit(il, c);
        var execute = (Action<KbApp_PlanetParameters>)dm.CreateDelegate(typeof(Action<KbApp_PlanetParameters>));
        foreach (double r in new[] {278.719, 400.0, 1499.5, 1500.0, 6371000.0})
        {
            var panel = new KbApp_PlanetParameters {currentBody = new CelestialBody {Radius=r}};
            execute(panel);
            string stock = KSPUtil.LocalizeNumber(r/1000, "N0") + " km";
            Check(panel.cascadingList.Values[0] == RadiusPatch.FormatRadius(stock, panel.currentBody), "Emitted patch runs: " + r);
            Check(panel.cascadingList.Values[1] == "9.762E+5 m²", "Other rows untouched");
        }
        var missing = Fixture(incoming);
        missing[2].operand = "unknown label";
        Check(RadiusPatch.Transpiler(missing).Count() == missing.Count, "Unknown UI preserved");
        var duplicate = Fixture(incoming);
        duplicate.Add(new CodeInstruction(OpCodes.Ldstr, "#autoLOC_462417"));
        Check(RadiusPatch.Transpiler(duplicate).Count() == duplicate.Count, "Ambiguous labels preserved");
        var protectedCall = Fixture(incoming);
        protectedCall[17].blocks.Add(new ExceptionBlock(ExceptionBlockType.BeginExceptionBlock));
        Check(RadiusPatch.Transpiler(protectedCall).Count() == protectedCall.Count, "Exception boundary preserved");
        TestTemperature();
        TestCamera();
        TestKopernicusTemperature();
        checks += UnitRegression.Run();
        checks += CameraRegression.Run();
        Console.WriteLine("PASS: " + checks + " checks, including executed patched radius/temperature IL with incoming branches.");
        Console.WriteLine("Host stand-ins do not constitute an in-game Unity/Harmony runtime test.");
        Console.WriteLine("Camera tests explicitly invoke lifecycle/cull events; they do not simulate native rendering or verify screenshots.");
    }
}
