using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace ASSBodyFix
{
    // Install before PSystemSetup starts its stock launch-site coroutine. The
    // game's own loader retains ownership of the DLC prefabs and PQS setup.
    [KSPAddon(KSPAddon.Startup.Instantly, true)]
    public sealed class DesertLaunchSitesLoader : MonoBehaviour
    {
        private static bool installed;
        public void Awake()
        {
            if (installed) return;
            var harmony = new Harmony("AfterSolarSystem.ASS_BodyFix.DesertSites");
            try
            {
                MethodInfo setup = AccessTools.Method(typeof(PSystemSetup), "SetupLaunchSites", Type.EmptyTypes);
                MethodInfo bind = AccessTools.Method(typeof(LaunchSite), "Setup", new[] { typeof(UnityEngine.Object), typeof(PQS[]) });
                MethodInfo extras = AccessTools.Method(typeof(PSystemSetup), "SpawnAdditionalPrefabs",
                    new[] { typeof(bool), typeof(LaunchSite), typeof(GameObject) });
                MethodInfo editor = AccessTools.Method(typeof(EditorDriver), "setupValidLaunchSites", Type.EmptyTypes);
                if (setup == null || bind == null || extras == null || editor == null || !editor.IsStatic)
                    throw new MissingMethodException("KSP stock launch-site setup API");
                harmony.Patch(setup, prefix: Hook(nameof(DesertLaunchSitesFix.BeforeStockSetup)));
                harmony.Patch(bind, prefix: Hook(nameof(DesertLaunchSitesFix.BeforeSiteSetup)));
                harmony.Patch(extras, postfix: Hook(nameof(DesertLaunchSitesFix.AfterAdditionalPrefabs)));
                harmony.Patch(editor, postfix: Hook(nameof(DesertLaunchSitesFix.AfterEditorList)));
                installed = true;
                Debug.Log("[ASS_BodyFix] Mars DLC launch-site hooks installed.");
            }
            catch (Exception ex)
            {
                harmony.UnpatchAll(harmony.Id);
                Debug.LogWarning("[ASS_BodyFix] Mars DLC launch-site hooks unavailable: " + ex);
            }
        }

        private static HarmonyMethod Hook(string name) { return new HarmonyMethod(typeof(DesertLaunchSitesFix), name); }
    }

    internal static class DesertLaunchSitesFix
    {
        internal const string Airfield = "Desert_Airfield";
        internal const string LaunchPad = "Desert_Launch_Site";
        internal const string GroundObjects = "Desert_GroundObjects";
        private const string Bundle = "makinghistory_assets";
        private static readonly FieldInfo BundleField = AccessTools.Field(typeof(LaunchSite), "BundleName");
        private static readonly FieldInfo PrefabField = AccessTools.Field(typeof(LaunchSite), "prefabPath");
        private static readonly FieldInfo ExtrasField = AccessTools.Field(typeof(LaunchSite), "additionalprefabPaths");
        private static readonly FieldInfo DayNightSetup = AccessTools.Field(typeof(DayNightGameObjectSwitch), "setUpComplete");
        private static readonly Dictionary<LaunchSite, string> SelectedSites = new Dictionary<LaunchSite, string>();
        private static readonly HashSet<LaunchSite> PreparedSites = new HashSet<LaunchSite>();
        private static string lastWarning;

        internal sealed class Settings
        {
            public double Latitude = -41.75;
            public double Longitude = 99.2;
            public double GroundAltitude = 594.0;
        }

        // An absent configuration uses the shipped ASS location; a malformed or
        // duplicate configuration disables relocation rather than selecting 0,0.
        internal static bool ReadSettings(out Settings settings)
        {
            settings = new Settings();
            ConfigNode[] nodes = GameDatabase.Instance == null ? null :
                GameDatabase.Instance.GetConfigNodes("ASS_BODYFIX_DESERT_SITES");
            if (nodes == null || nodes.Length == 0) return true;
            if (nodes.Length != 1) { Warn("ambiguous ASS_BODYFIX_DESERT_SITES nodes"); return false; }
            ConfigNode node = nodes[0];
            string enabled = node.GetValue("enabled");
            bool active;
            if (enabled != null && (!bool.TryParse(enabled, out active) || !active)) return false;
            if (!ReadNumber(node, "latitude", ref settings.Latitude) ||
                !ReadNumber(node, "longitude", ref settings.Longitude) ||
                !ReadNumber(node, "groundAltitude", ref settings.GroundAltitude) ||
                Math.Abs(settings.Latitude) >= 89.0 || Math.Abs(settings.Longitude) > 180.0 ||
                settings.GroundAltitude < 0.0 || settings.GroundAltitude > 100000.0)
            { Warn("invalid Mars DLC site coordinates or altitude"); return false; }
            return true;
        }

        private static bool ReadNumber(ConfigNode node, string key, ref double value)
        {
            string text = node.GetValue(key);
            return text == null || (double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value) && Finite(value));
        }

        private static CelestialBody Home()
        {
            CelestialBody home = FlightGlobals.GetHomeBody();
            return home != null && home.isHomeWorld && home.name == "Mars" && home.pqsController != null &&
                Finite(home.Radius) && home.Radius > 0.0 ? home : null;
        }

        private static bool HasDlc() { return Expansions.ExpansionsLoader.IsExpansionInstalled("MakingHistory"); }

        private static bool IsDesert(LaunchSite site)
        {
            if (site == null || BundleField == null || PrefabField == null || ExtrasField == null ||
                (BundleField.GetValue(site) as string) != Bundle ||
                (PrefabField.GetValue(site) as string) != "Assets/Expansions/Missions/Scenery/" + site.name + ".prefab") return false;
            string[] extras = ExtrasField.GetValue(site) as string[];
            if (site.name == LaunchPad && (extras == null || extras.Length != 1 ||
                extras[0] != "Assets/Expansions/Missions/Scenery/Desert_GroundObjects.prefab")) return false;
            if (site.name == Airfield && extras != null && extras.Length != 0) return false;
            return (site.name == Airfield && site.editorFacility == EditorFacility.SPH &&
                    site.launchSiteName == "#autoLOC_8002114" && site.launchSiteTransformURL == Airfield) ||
                (site.name == LaunchPad && site.editorFacility == EditorFacility.VAB &&
                    site.launchSiteName == "#autoLOC_8002113" && site.launchSiteTransformURL == LaunchPad);
        }

        public static void BeforeStockSetup(PSystemSetup __instance)
        {
            try
            {
                CelestialBody home = Home();
                if (home == null || __instance.StockLaunchSites == null) return;
                Settings settings;
                bool desert = HasDlc() && ReadSettings(out settings);
                foreach (LaunchSite site in __instance.StockLaunchSites)
                {
                    if (site == null) continue;
                    string original;
                    if (SelectedSites.TryGetValue(site, out original) && !desert)
                    {
                        if (!site.IsSetup && site.pqsName == home.pqsController.gameObject.name) site.pqsName = original;
                        SelectedSites.Remove(site);
                        PreparedSites.Remove(site);
                    }
                    bool island = site.name == "Island_Airfield" && site.launchSiteTransformURL == "IslandAirfield";
                    if ((island || (desert && IsDesert(site) && UniqueDefinition(__instance.StockLaunchSites, site))) &&
                        (site.pqsName == "Kerbin" || site.pqsName == home.pqsController.gameObject.name))
                    {
                        if (!island && !SelectedSites.ContainsKey(site)) SelectedSites.Add(site, site.pqsName);
                        site.pqsName = home.pqsController.gameObject.name;
                    }
                }
            }
            catch (Exception ex) { Warn("stock-site binding: " + ex.Message); }
        }

        private static bool UniqueDefinition(LaunchSite[] sites, LaunchSite target)
        {
            int count = 0;
            foreach (LaunchSite site in sites) if (site != null && site.name == target.name) count++;
            if (count != 1) Warn("duplicate stock definition for " + target.name + "; leaving it untouched");
            return count == 1;
        }

        public static bool BeforeSiteSetup(LaunchSite __instance, UnityEngine.Object __0, PQS[] __1, ref bool __result)
        {
            if (!SelectedSites.ContainsKey(__instance)) return true;
            __result = false;
            PreparedSites.Remove(__instance);
            try
            {
                CelestialBody home = Home();
                Settings settings;
                if (home == null || !HasDlc() || !IsDesert(__instance) || !ReadSettings(out settings)) return false;
                PQSCity2 city = __0 as PQSCity2;
                if (city == null || city.name != __instance.name || city.sphere != home.pqsController ||
                    city.transform.parent != home.pqsController.transform ||
                    __instance.pqsName != home.pqsController.gameObject.name || __1 == null ||
                    Array.IndexOf(__1, home.pqsController) < 0) return false;
                PQSMod_FlattenArea flatten = city.GetComponent<PQSMod_FlattenArea>();
                if (__instance.name == Airfield && flatten == null)
                { Warn("native Desert_Airfield FlattenArea is missing; launch site was not registered"); return false; }

                ConfigureCity(city, home, settings, __instance.name == Airfield);
                if (flatten != null)
                {
                    double lat, lon;
                    Relocate(-6.56, -144.04, home.Radius, settings, out lat, out lon);
                    flatten.useLatLon = true;
                    flatten.body = home;
                    flatten.bodyName = home.name;
                    flatten.lat = lat;
                    flatten.lon = lon;
                    flatten.alt = settings.GroundAltitude;
                    flatten.flattenTo = settings.GroundAltitude;
                    // Preserve the original 2 km / 4.5 km platform, smoothing,
                    // scatter exclusion and order. Native setup calls ResetModList.
                }
                Debug.Log("[ASS_BodyFix] Relocated " + city.name + " to Mars " +
                    city.lat.ToString("F8", CultureInfo.InvariantCulture) + ", " +
                    city.lon.ToString("F8", CultureInfo.InvariantCulture) + "; platform=" + settings.GroundAltitude + " m");
                PreparedSites.Add(__instance);
                return true;
            }
            catch (Exception ex) { Warn("DLC prefab positioning: " + ex.Message); }
            return false;
        }

        public static void AfterAdditionalPrefabs(bool __0, LaunchSite __1, GameObject __2)
        {
            try
            {
                CelestialBody home = Home();
                Settings settings;
                if (!__0 || home == null || __2 != home.pqsController.gameObject || !HasDlc() ||
                    !IsDesert(__1) || !PreparedSites.Contains(__1) || __1.name != LaunchPad || !ReadSettings(out settings)) return;
                PQSCity2 ground = null;
                foreach (PQSCity2 city in __2.GetComponentsInChildren<PQSCity2>(true))
                    if (city.name == GroundObjects && city.sphere == home.pqsController && city.transform.parent == __2.transform)
                    {
                        if (ground != null) { Warn("multiple Desert_GroundObjects roots; leaving them untouched"); return; }
                        ground = city;
                    }
                if (ground != null) ConfigureCity(ground, home, settings, false);
            }
            catch (Exception ex) { Warn("DLC ground-object positioning: " + ex.Message); }
        }

        internal static void ConfigureCity(PQSCity2 city, CelestialBody home, Settings settings, bool airfield)
        {
            double lat, lon;
            Relocate(airfield ? -6.52 : -6.56, airfield ? -144.04 : -143.95, home.Radius, settings, out lat, out lon);
            city.lat = lat;
            city.lon = lon;
            city.alt = settings.GroundAltitude + (airfield ? 3.0 : 0.0);
            // City2's shortest-arc orientation is longitude dependent. Preserve
            // true stock heading, including the native aircraft SpawnPoint turn.
            city.rotation = Wrap((airfield ? -125.0 - 144.04 : 54.0 - 143.95) - lon);
            // Retain native snapToSurface, snapHeightOffset and model transforms.
            foreach (DayNightGameObjectSwitch lights in city.GetComponentsInChildren<DayNightGameObjectSwitch>(true))
            {
                lights.body = home;
                lights.latitude = lat;
                lights.longitude = lon;
                lights.altitude = city.alt;
                // Native Setup samples the final light-object position at its
                // first Update, after the City is oriented on the new platform.
                if (DayNightSetup != null) DayNightSetup.SetValue(lights, false);
            }
        }

        // Map original distance and initial bearing onto the target body. Copying
        // angular offsets would separate the buildings by several kilometres.
        internal static void Relocate(double oldLat, double oldLon, double radius, Settings settings, out double lat, out double lon)
        {
            const double radians = Math.PI / 180.0;
            double a = -6.52 * radians, b = oldLat * radians, dl = (oldLon + 144.04) * radians;
            double y = Math.Sin(dl) * Math.Cos(b);
            double x = Math.Cos(a) * Math.Sin(b) - Math.Sin(a) * Math.Cos(b) * Math.Cos(dl);
            double angular = Math.Atan2(Math.Sqrt(x * x + y * y), Math.Sin(a) * Math.Sin(b) + Math.Cos(a) * Math.Cos(b) * Math.Cos(dl));
            double distance = angular * 600000.0 / radius;
            double bearing = Math.Atan2(y, x), start = settings.Latitude * radians;
            double result = Math.Asin(Math.Sin(start) * Math.Cos(distance) + Math.Cos(start) * Math.Sin(distance) * Math.Cos(bearing));
            lat = result / radians;
            lon = Wrap(settings.Longitude + Math.Atan2(Math.Sin(bearing) * Math.Sin(distance) * Math.Cos(start),
                Math.Cos(distance) - Math.Sin(start) * Math.Sin(result)) / radians);
        }

        public static void AfterEditorList()
        {
            try
            {
                CelestialBody home = Home();
                Game game = HighLogic.CurrentGame;
                Settings settings;
                if (home == null || game == null || !HasDlc() || !ReadSettings(out settings) ||
                    (game.Mode != Game.Modes.SANDBOX && game.Mode != Game.Modes.CAREER && game.Mode != Game.Modes.SCIENCE_SANDBOX) ||
                    PSystemSetup.Instance == null || PSystemSetup.Instance.LaunchSites == null || EditorDriver.ValidLaunchSites == null) return;
                foreach (LaunchSite site in PSystemSetup.Instance.LaunchSites)
                {
                    if (!IsDesert(site) || !PreparedSites.Contains(site) || site.editorFacility != EditorDriver.editorFacility || !site.IsSetup ||
                        site.Body != home || site.launchsitePQS != home.pqsController || site.pqsCity2 == null ||
                        !site.pqsCity2.PositioningCompleted || site.pqsCity2.sphere != home.pqsController || site.launchSiteTransform != site.pqsCity2.transform ||
                        site.spawnPoints == null || site.spawnPoints.Length != 1) continue;
                    LaunchSite.SpawnPoint point = site.spawnPoints[0];
                    if (point == null || point.GetSpawnPointTransform() == null) continue;
                    site.SetSpawnPointsLatLonAlt();
                    if (!point.latlonaltSet || !Finite(point.latitude) || !Finite(point.longitude) || !Finite(point.altitude) ||
                        Math.Abs(point.latitude) > 90.0 || Math.Abs(point.longitude) > 180.0) continue;
                    // Only these two ASS facilities get this availability exception.
                    // DLC ownership, native bundle IDs and global difficulty stay intact.
                    if (!EditorDriver.ValidLaunchSites.Contains(site.name)) EditorDriver.ValidLaunchSites.Add(site.name);
                }
            }
            catch (Exception ex) { Warn("DLC editor launch-site list: " + ex.Message); }
        }

        private static double Wrap(double angle) { return ((angle + 180.0) % 360.0 + 360.0) % 360.0 - 180.0; }
        private static bool Finite(double value) { return !double.IsNaN(value) && !double.IsInfinity(value); }
        private static void Warn(string message)
        {
            if (lastWarning == message) return;
            lastWarning = message;
            Debug.LogWarning("[ASS_BodyFix] Mars DLC sites: " + message);
        }
    }
}
