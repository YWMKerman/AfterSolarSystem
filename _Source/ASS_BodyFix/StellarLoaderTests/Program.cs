using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text.Json;
using ASSBodyFix;

public static class Program
{
    private const string Id = "AfterSolarSystem.ASS_BodyFix.StellarRadiation";
    private static readonly List<string> Passed = new List<string>();
    private static void Reset()
    {
        typeof(StellarRadiationLoader).GetField("installed", BindingFlags.Static | BindingFlags.NonPublic).SetValue(null, false);
        HarmonyLib.Harmony.Hooks.Clear();
        HarmonyLib.Harmony.Hooks["unrelated-feature"] = new List<string> { "keep" };
        HarmonyLib.Harmony.Removals = 0;
        StellarLuminosityModel.Enabled = true; StellarLuminosityModel.ConfigThrows = false;
        StellarLuminosityModel.InstallThrows = false; StellarLuminosityModel.ConfigureCount = 0;
        StellarFluxDistancePatch.Throws = false;
        UnityEngine.Debug.Errors.Clear();
    }
    private static void Check(bool condition, string name)
    {
        if (!condition) throw new Exception(name);
        Passed.Add(name);
    }
    private static bool Has(string hook) { return HarmonyLib.Harmony.Hooks.ContainsKey(Id) && HarmonyLib.Harmony.Hooks[Id].Contains(hook); }
    public static void Main()
    {
        Reset(); StellarLuminosityModel.Enabled = false;
        new StellarRadiationLoader().Awake();
        Check(!HarmonyLib.Harmony.Hooks.ContainsKey(Id), "disabled installs neither component");

        Reset(); StellarLuminosityModel.ConfigThrows = true;
        new StellarRadiationLoader().Awake();
        Check(!HarmonyLib.Harmony.Hooks.ContainsKey(Id) && UnityEngine.Debug.Errors.Count == 1, "invalid config leaves all hooks absent and reports error");

        Reset(); StellarFluxDistancePatch.Throws = true;
        new StellarRadiationLoader().Awake();
        Check(!HarmonyLib.Harmony.Hooks.ContainsKey(Id) && HarmonyLib.Harmony.Removals == 1, "partial distance installation rolls back");
        Check(HarmonyLib.Harmony.Hooks["unrelated-feature"].Count == 1, "rollback retains unrelated feature hooks");

        Reset(); StellarLuminosityModel.InstallThrows = true;
        new StellarRadiationLoader().Awake();
        Check(!HarmonyLib.Harmony.Hooks.ContainsKey(Id) && HarmonyLib.Harmony.Removals == 1, "luminosity failure rolls back both distance and luminosity");
        Check(UnityEngine.Debug.Errors.Count == 1, "failed transaction emits an error");
        StellarLuminosityModel.InstallThrows = false;
        new StellarRadiationLoader().Awake();
        Check(Has("distance") && Has("luminosity"), "a failed attempt does not set installed latch");
        int configCalls = StellarLuminosityModel.ConfigureCount;
        new StellarRadiationLoader().Awake();
        Check(StellarLuminosityModel.ConfigureCount == configCalls && HarmonyLib.Harmony.Hooks[Id].Count == 2, "successful installation is idempotent");

        Reset(); new StellarRadiationLoader().Awake();
        Check(Has("distance") && Has("luminosity") && HarmonyLib.Harmony.Removals == 0, "successful transaction retains both hooks");
        Console.WriteLine(JsonSerializer.Serialize(new { passed = Passed.Count, checks = Passed, scope = "Production loader compiled with host stand-ins; no game runtime or actual Harmony detour execution." }, new JsonSerializerOptions { WriteIndented = true }));
    }
}

public class ConfigNode { }
public sealed class GameDatabase
{
    public static GameDatabase Instance = new GameDatabase();
    public ConfigNode[] GetConfigNodes(string name) { return new ConfigNode[0]; }
}
public sealed class KSPAddon : Attribute
{
    public enum Startup { MainMenu = 2 }
    public KSPAddon(Startup startup, bool once) { }
}
namespace UnityEngine
{
    public class MonoBehaviour { }
    public static class Debug
    {
        public static readonly List<string> Errors = new List<string>();
        public static void Log(object message) { }
        public static void LogError(object message) { Errors.Add(message.ToString()); }
    }
}
namespace HarmonyLib
{
    public sealed class Harmony
    {
        public static readonly Dictionary<string, List<string>> Hooks = new Dictionary<string, List<string>>();
        public static int Removals;
        private readonly string id;
        public Harmony(string value) { id = value; }
        public void Add(string hook)
        {
            if (!Hooks.ContainsKey(id)) Hooks[id] = new List<string>();
            Hooks[id].Add(hook);
        }
        public void UnpatchAll(string owner) { Hooks.Remove(owner); Removals++; }
    }
}
namespace ASSBodyFix
{
    internal static class StellarLuminosityModel
    {
        internal static bool Enabled, ConfigThrows, InstallThrows;
        internal static int ConfigureCount;
        internal static bool Configure(ConfigNode[] nodes)
        {
            ConfigureCount++;
            if (ConfigThrows) throw new FormatException("fixture invalid configuration");
            return Enabled;
        }
        internal static void Install(HarmonyLib.Harmony harmony)
        {
            harmony.Add("luminosity");
            if (InstallThrows) throw new InvalidOperationException("fixture failed after partial install");
        }
    }
    internal static class StellarFluxDistancePatch
    {
        internal static bool Throws;
        internal static void Install(HarmonyLib.Harmony harmony)
        {
            harmony.Add("distance");
            if (Throws) throw new InvalidOperationException("fixture unsupported method");
        }
    }
}
