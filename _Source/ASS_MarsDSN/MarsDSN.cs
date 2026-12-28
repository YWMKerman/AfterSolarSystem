using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using CommNet;
using HarmonyLib;
using KSP.Localization;
using UnityEngine;
using Upgradeables;

[assembly: AssemblyTitle("ASS_MarsDSN")]
[assembly: AssemblyVersion("1.1.0.0")]
[assembly: KSPAssembly("ASS_MarsDSN", 1, 1)]

namespace AfterSolarSystem.MarsDSN
{
    internal sealed class Site
    {
        internal readonly string id, label;
        internal readonly double lat, lon, height;

        internal Site(ConfigNode node)
        {
            id = node.GetValue("name");
            label = node.GetValue("displayName");
            lat = Number(node.GetValue("Latitude"), -90, 90);
            lon = Number(node.GetValue("Longitude"), -180, 180);
            height = Number(node.GetValue("Height"), 0, 50000);
            if (String.IsNullOrEmpty(id) || !id.StartsWith("ASS_Mars_DSN_", StringComparison.Ordinal) ||
                String.IsNullOrEmpty(label)) throw new FormatException("Missing DSN station ID or label");
        }

        internal static double Number(string value, double min, double max)
        {
            double d;
            if (!Double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out d) ||
                !(d >= min && d <= max)) throw new FormatException("Invalid DSN value " + value);
            return d;
        }
    }

    internal sealed class Network
    {
        internal readonly Dictionary<string, Site> sites = new Dictionary<string, Site>(StringComparer.Ordinal);
        internal readonly double[] tiers = new double[3];
        internal readonly bool stock;
        internal static bool IsMars(ConfigNode n, string body, bool home)
        {
            return n != null && home && body == "Mars" && n.GetValue("selection") == "Mars" &&
                n.GetValue("kopHome") == "Mars" && On(n, "marsHome") && On(n, "active");
        }

        internal static bool IsTitanOnly(ConfigNode n, string body, bool home)
        {
            return n != null && home && body == "Titan" && n.GetValue("selection") == "Titan" &&
                n.GetValue("kopHome") == "Titan" && On(n, "titanOnly") && !On(n, "active");
        }

        private static bool On(ConfigNode node, string key)
        {
            return String.Equals(node.GetValue(key), "True", StringComparison.OrdinalIgnoreCase);
        }

        internal Network(ConfigNode config)
        {
            stock = On(config, "useStockPower");
            string[] parts = (config.GetValue("DSNRange") ?? "").Split(',');
            if (parts.Length != 3) throw new FormatException("Expected three DSN tiers");
            for (int i = 0; i < tiers.Length; i++)
                tiers[i] = Site.Number(parts[i], i == 0 ? 1 : tiers[i-1], 1e25);
            foreach (ConfigNode record in config.GetNodes("Site"))
            {
                Site site = new Site(record);
                sites.Add(site.id, site);
            }
            if (sites.Count == 0) throw new FormatException("No Mars DSN sites");
        }

        // KSP 1.12 uses normalized facility levels. Leave other range providers alone.
        internal double Power(float level, double value, float modifier)
        {
            int i = level > 0.500000001d ? 2 : level > 1e-9d ? 1 : 0;
            double nominal = (i == 2 ? 250e9 : i == 1 ? 50e9 : 2e9) * modifier;
            return stock && value == nominal ? tiers[i] * modifier : value;
        }
    }

    [KSPAddon(KSPAddon.Startup.MainMenu, true)]
    public sealed class Loader : MonoBehaviour
    {
        private static Network network;
        private static CelestialBody mars;
        private static readonly HashSet<string> reported = new HashSet<string>();
        private bool listening;
        private const string PatchID = "AfterSolarSystem.ASS_MarsDSN";

        private void Start()
        {
            if (network != null) return;
            var entries = GameDatabase.Instance.GetConfigNodes("ASS_MARS_DSN");
            if (entries.Length != 1) return;
            var home = FlightGlobals.GetHomeBody();
            if (home == null) return;
            if (Network.IsTitanOnly(entries[0], home.name, home.isHomeWorld))
            {
                TitanKsc.Install(home);
                return;
            }
            if (!Network.IsMars(entries[0], home.name, home.isHomeWorld)) return;
            var harmony = new Harmony(PatchID);
            try
            {
                network = new Network(entries[0]);
                mars = home;
                harmony.Patch(AccessTools.Method(typeof(CommNetHome), "CreateNode", Type.EmptyTypes),
                    prefix: new HarmonyMethod(typeof(Loader), nameof(NameStation)),
                    postfix: new HarmonyMethod(typeof(Loader), nameof(LocateStation)));
                if (network.stock)
                {
                    harmony.Patch(AccessTools.Method(typeof(GameVariables), "GetDSNRange", new[] { typeof(float) }),
                        postfix: new HarmonyMethod(typeof(Loader), nameof(ApplyPower)));
                    DontDestroyOnLoad(gameObject);
                    GameEvents.OnKSCFacilityUpgraded.Add(Upgraded);
                    listening = true;
                }
                Debug.Log("[ASS_MarsDSN] Mars home world. Sites: " + network.sites.Count +
                    ". Stock power hook: " + network.stock);
            }
            catch (Exception e)
            {
                network = null;
                mars = null;
                Debug.LogError("[ASS_MarsDSN] Cannot initialize: " + e);
                harmony.UnpatchAll(PatchID);
            }
        }

        // Only touch our own PQSCity hosts. KSC and functional launch sites keep their stock role.
        private static void NameStation(CommNetHome __instance, out Site __state)
        {
            __state = null;
            if (network == null || mars == null || !mars.isHomeWorld || __instance.isKSC ||
                __instance.isPermanent || __instance.GetComponentInParent<CelestialBody>() != mars) return;
            Site site;
            if (!network.sites.TryGetValue(__instance.gameObject.name, out site)) return;
            __instance.nodeName = site.id;
            __instance.displaynodeName = site.label.StartsWith("#", StringComparison.Ordinal)
                ? Localizer.Format(site.label) : site.label;
            __state = site;
            if (reported.Add(site.id)) Debug.Log("[ASS_MarsDSN] " + site.id + " " + __instance.displaynodeName);
        }

        // CommNetHome.OnNetworkPreUpdate reads these three fields for its double precision
        // position. Do not use an LOD child, which can be inactive or far from the origin.
        private static void LocateStation(Site __state, ref double ___lat, ref double ___lon, ref double ___alt)
        {
            if (__state == null) return;
            ___lat = __state.lat;
            ___lon = __state.lon;
            ___alt = __state.height;
        }

        private static void ApplyPower(float __0, ref double __result)
        {
            if (network == null || mars == null || !mars.isHomeWorld) return;
            Game game = HighLogic.CurrentGame;
            float modifier = game == null ? 1f : game.Parameters.CustomParams<CommNetParams>().DSNModifier;
            __result = network.Power(__0, __result, modifier);
        }

        private void Upgraded(UpgradeableFacility facility, int level)
        {
            if (facility != null && !String.IsNullOrEmpty(facility.id) &&
                ScenarioUpgradeableFacilities.SlashSanitize(facility.id) == "SpaceCenter/TrackingStation")
                StartCoroutine(Refresh());
        }

        private IEnumerator Refresh()
        {
            yield return null;
            if (mars != null && mars.isHomeWorld && CommNetNetwork.Initialized) CommNetNetwork.Reset();
        }

        private void OnDestroy()
        {
            if (listening) GameEvents.OnKSCFacilityUpgraded.Remove(Upgraded);
        }
    }

    // Separate policy for Titan. Never construct a Mars Network or patch its power here.
    internal static class TitanKsc
    {
        private const string Id = "AfterSolarSystem.TitanKscOnly";
        private const string KscGuid = "5105f5a9-d628-41c6-ad4b-21154e8fc488";
        private static CelestialBody titan;
        private static FieldInfo rtStations;
        private static MethodInfo refresh;
        private static ConfigNode ksc;

        internal static void Install(CelestialBody home)
        {
            titan = home;
            try
            {
                new Harmony(Id).Patch(AccessTools.Method(typeof(CommNetHome), "CreateNode", Type.EmptyTypes),
                    prefix: new HarmonyMethod(typeof(TitanKsc), nameof(AllowHome)));
                Debug.Log("[ASS_MarsDSN] Titan: CommNet ground control limited to KSC.");
            }
            catch (Exception e) { Debug.LogError("[ASS_MarsDSN] Titan CommNet: " + e); }

            // RemoteTech is optional. No reference to the RT assembly at compile time.
            foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                if (assembly.GetName().Name != "RemoteTech") continue;
                try { InstallRemoteTech(assembly); }
                catch (Exception e) { Debug.LogError("[ASS_MarsDSN] Titan RemoteTech: " + e); }
                break;
            }
        }

        private static bool AllowHome(CommNetHome __instance)
        {
            // DLC facilities remain launchable. Relay vessels are not CommNetHome objects.
            return __instance.isKSC && __instance.GetComponentInParent<CelestialBody>() == titan;
        }

        internal static ConfigNode MissionControl(ConfigNode preset)
        {
            var stations = preset == null ? null : preset.GetNode("GroundStations");
            if (stations != null)
                foreach (var node in stations.GetNodes("STATION"))
                    if (String.Equals(node.GetValue("Guid"), KscGuid, StringComparison.OrdinalIgnoreCase))
                        return node;
            throw new InvalidOperationException("Missing Titan KSC in the RT default preset");
        }

        private static void InstallRemoteTech(Assembly rt)
        {
            ksc = MissionControl(GameDatabase.Instance.GetConfigNode("RemoteTech/Default_Settings/RemoteTechSettings"));
            int homeIndex = FlightGlobals.Bodies.IndexOf(titan);
            if (homeIndex >= 0) ksc.SetValue("Body", homeIndex.ToString(CultureInfo.InvariantCulture));
            refresh = rt.GetType("RemoteTech.MissionControlSatellite", true)
                .GetMethod("reloadUpgradeableAntennas", new[] { typeof(int) });
            rtStations = AccessTools.Field(rt.GetType("RemoteTech.Settings", true), "GroundStations");
            var patch = new HarmonyMethod(typeof(TitanKsc), nameof(StationReads));
            var harmony = new Harmony(Id + ".RemoteTech");
            harmony.Patch(rt.GetType("RemoteTech.NetworkManager", true).GetConstructor(Type.EmptyTypes),
                transpiler: patch);
            // Use one consistent station list for upgrades, map targets and queries.
            foreach (string path in new[] { "RTSpaceCentre.ReloadUpgradableAntennas", "RTUtil.TargetName",
                "UI.AntennaWindowStandalone.AddMissionControls", "API.API.GetGroundStations",
                "API.API.GetGroundStationGuid", "API.API.ChangeGroundStationRange" })
            {
                int split = path.LastIndexOf('.');
                Type owner = rt.GetType("RemoteTech." + path.Substring(0, split));
                var method = owner == null ? null : AccessTools.Method(owner, path.Substring(split + 1));
                if (method != null) harmony.Patch(method, transpiler: patch);
            }
            Debug.Log("[ASS_MarsDSN] Titan: using only the local KSC for RemoteTech.");
        }

        // Only filter the consumers of Settings.GroundStations. The original list is never
        // changed, even while RemoteTech saves its settings or reloads a previous Mars save.
        private static IEnumerable<CodeInstruction> StationReads(IEnumerable<CodeInstruction> instructions)
        {
            var select = AccessTools.Method(typeof(TitanKsc), nameof(SelectKsc))
                .MakeGenericMethod(rtStations.FieldType.GetGenericArguments()[0]);
            foreach (var op in instructions)
            {
                yield return op;
                if (op.opcode == OpCodes.Ldfld && rtStations.Equals(op.operand))
                    yield return new CodeInstruction(OpCodes.Call, select);
            }
        }

        private static class Session<T>
        {
            internal static readonly ConditionalWeakTable<List<T>,List<T>> Views =
                new ConditionalWeakTable<List<T>,List<T>>();
        }

        private static List<T> SelectKsc<T>(List<T> stations)
        {
            return Session<T>.Views.GetValue(stations, BuildView<T>);
        }

        private static List<T> BuildView<T>(List<T> saved)
        {
            T local = (T)Activator.CreateInstance(typeof(T), true);
            if (!ConfigNode.LoadObjectFromConfig(local, ksc))
                throw new InvalidOperationException("RemoteTech failed to load the local KSC");
            // Level zero asks RT to consult the current tracking station upgrade.
            if (refresh != null && HighLogic.CurrentGame != null)
                refresh.Invoke(local, new object[] { 0 });
            return new List<T> { local };
        }
    }
}
