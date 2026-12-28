using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace ASSBodyFix
{
    // Installation needs no persistent component or per-frame terrain work.
    [KSPAddon(KSPAddon.Startup.MainMenu, true)]
    public sealed class IslandAirfieldLoader : MonoBehaviour
    {
        private static bool installed;

        public void Awake()
        {
            if (installed) return;
            try
            {
                MethodInfo target = AccessTools.Method(typeof(EditorDriver), "setupValidLaunchSites", Type.EmptyTypes);
                if (target == null || !target.IsStatic || target.ReturnType != typeof(void))
                    throw new MissingMethodException("EditorDriver.setupValidLaunchSites");
                var harmony = new Harmony("AfterSolarSystem.ASS_BodyFix.IslandAirfield");
                harmony.Patch(target, prefix: new HarmonyMethod(typeof(IslandAirfieldLaunchFix),
                    nameof(IslandAirfieldLaunchFix.BeforeLaunchSiteList)));
                installed = true;
                IslandAirfieldLaunchFix.EnsureRegistered();
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[ASS_BodyFix] Island airfield hook unavailable: " + ex);
            }
        }
    }

    internal static class IslandAirfieldLaunchFix
    {
        internal const string SiteName = "Island_Airfield";
        internal const string CityName = "IslandAirfield";
        private const string DisplayTag = "#autoLOC_8006102";
        private static readonly FieldInfo BundleField = AccessTools.Field(typeof(LaunchSite), "BundleName");
        private static LaunchSite ownedSite;
        private static string lastStatus;

        public static void BeforeLaunchSiteList() { EnsureRegistered(); }

        // Both entry points run on Unity's main thread. A failed attempt leaves the
        // active list and city alone; the next editor-list refresh may try again.
        internal static bool EnsureRegistered()
        {
            try
            {
                CelestialBody home = FlightGlobals.GetHomeBody();
                if (home == null || !home.isHomeWorld || home.name != "Mars") return false;
                PQS pqs = home.pqsController;
                PSystemSetup system = PSystemSetup.Instance;
                if (pqs == null || system == null || system.LaunchSites == null || system.StockLaunchSites == null)
                    return Report(false, "waiting for Mars PQS and stock launch-site definitions");
                if (BundleField == null || BundleField.FieldType != typeof(string))
                    return Report(false, "unsupported LaunchSite.BundleName field");

                LaunchSite stock = null;
                foreach (LaunchSite site in system.StockLaunchSites)
                {
                    if (site == null || site.name != SiteName) continue;
                    if (stock != null) return Report(false, "ambiguous stock Island_Airfield definitions");
                    stock = site;
                }
                if (stock == null || stock.launchSiteName != DisplayTag || stock.editorFacility != EditorFacility.SPH)
                    return Report(false, "stock Island_Airfield SPH definition not found");
                string bundle = BundleField.GetValue(stock) as string;
                if (!string.IsNullOrEmpty(bundle) && bundle != "stock")
                    return Report(false, "Island_Airfield definition belongs to another asset bundle");

                PQSCity city = null;
                foreach (PQSCity candidate in pqs.GetComponentsInChildren<PQSCity>(true))
                {
                    if (candidate == null || candidate.name != CityName || candidate.sphere != pqs) continue;
                    if (city != null) return Report(false, "ambiguous IslandAirfield City objects");
                    city = candidate;
                }
                if (city == null) return Report(false, "IslandAirfield City not present on Mars");
                string cityPath = RelativePath(pqs.transform, city.transform);
                if (string.IsNullOrEmpty(cityPath) || pqs.transform.Find(cityPath) != city.transform)
                    return Report(false, "airport is not uniquely reachable under the Mars PQS");
                if (!ValidSpawnDefinitions(stock, city.transform))
                    return Report(false, "native airport SpawnPoint missing or ambiguous");

                List<LaunchSite> sites = system.LaunchSites;
                int index = -1;
                for (int i = 0; i < sites.Count; i++)
                {
                    LaunchSite site = sites[i];
                    if (site == null || (site.name != SiteName && site.launchSiteName != DisplayTag)) continue;
                    if (index >= 0) return Report(false, "duplicate registered island-airfield entries; leaving them untouched");
                    index = i;
                }
                LaunchSite current = index < 0 ? null : sites[index];
                if (IsBound(current, home, pqs, city, cityPath))
                {
                    if (!InitializeCoordinates(current))
                        return Report(false, "airport SpawnPoint coordinates are not ready");
                    // Treat this ASS facility as available in all ordinary game modes.
                    // No global difficulty flags or exploration progress are modified.
                    BundleField.SetValue(current, "stock");
                    current.requiresPOIVisit = false;
                    city.launchSite = current;
                    return Report(true, "ready: body=Mars site=Island_Airfield facility=SPH spawn=SpawnPoint");
                }
                if (current != null && !ReferenceEquals(current, stock) && !ReferenceEquals(current, ownedSite))
                    return Report(false, "another component owns an incompatible Island_Airfield entry");

                // Fresh runtime objects avoid stale body, great-circle and spawn
                // coordinate caches after a failed stock setup or a PQS replacement.
                var points = new LaunchSite.SpawnPoint[stock.spawnPoints.Length];
                for (int i = 0; i < points.Length; i++)
                    points[i] = new LaunchSite.SpawnPoint {
                        name = stock.spawnPoints[i].name,
                        spawnTransformURL = stock.spawnPoints[i].spawnTransformURL
                    };
                var replacement = new LaunchSite(stock.name, pqs.gameObject.name, stock.launchSiteName,
                    points, cityPath, EditorFacility.SPH) {
                    nodeType = stock.nodeType,
                    requiresPOIVisit = false,
                    poiName = stock.poiName
                };
                BundleField.SetValue(replacement, "stock");
                if (!replacement.Setup(city, new[] { pqs }) || !IsBound(replacement, home, pqs, city, cityPath) ||
                    !InitializeCoordinates(replacement))
                    return Report(false, "native LaunchSite.Setup or SpawnPoint validation failed");

                // Match KSP's stock registration path. AddLaunchSite additionally
                // changes object lifetime; RemoveLaunchSite destroys the model.
                if (index < 0) sites.Add(replacement);
                else sites[index] = replacement;
                city.launchSite = replacement;
                ownedSite = replacement;
                return Report(true, "registered: body=Mars site=Island_Airfield facility=SPH city=" + cityPath +
                    " spawn=SpawnPoint nativePosition=True available=True");
            }
            catch (Exception ex)
            {
                return Report(false, "registration exception: " + ex.GetType().Name + ": " + ex.Message);
            }
        }

        private static bool ValidSpawnDefinitions(LaunchSite site, Transform city)
        {
            // The KSP 1.12 stock airfield has one named spawn, directly on the apron.
            if (site.spawnPoints == null || site.spawnPoints.Length != 1) return false;
            LaunchSite.SpawnPoint point = site.spawnPoints[0];
            return point != null && point.name == SiteName && point.spawnTransformURL == "SpawnPoint" &&
                city.Find(point.spawnTransformURL) != null;
        }

        private static bool IsBound(LaunchSite site, CelestialBody home, PQS pqs, PQSCity city, string cityPath)
        {
            if (site == null || site.name != SiteName || site.launchSiteName != DisplayTag ||
                !site.IsSetup || site.editorFacility != EditorFacility.SPH ||
                site.pqsCity != city || site.launchsitePQS != pqs || site.pqsName != pqs.gameObject.name ||
                site.launchSiteTransform != city.transform || site.launchSiteTransformURL != cityPath ||
                site.Body != home || !ValidSpawnDefinitions(site, city.transform)) return false;
            return site.spawnPoints[0].GetSpawnPointTransform() == city.transform.Find("SpawnPoint");
        }

        private static bool InitializeCoordinates(LaunchSite site)
        {
            // Map waypoints read these fields directly before the first launch.
            // This only samples the existing Transform; it does not move the City,
            // shift the floating origin, or rebuild terrain. Orientate refreshes
            // them again in KSP's normal flight-start sequence.
            site.SetSpawnPointsLatLonAlt();
            LaunchSite.SpawnPoint point = site.spawnPoints[0];
            return point.latlonaltSet && Finite(point.latitude) && Finite(point.longitude) &&
                Finite(point.altitude) && Math.Abs(point.latitude) <= 90.0 && Math.Abs(point.longitude) <= 180.0;
        }

        private static bool Finite(double value) { return !double.IsNaN(value) && !double.IsInfinity(value); }

        private static string RelativePath(Transform root, Transform child)
        {
            var names = new List<string>();
            Transform cursor = child;
            while (cursor != null && cursor != root)
            {
                names.Add(cursor.name);
                cursor = cursor.parent;
            }
            if (cursor != root || names.Count == 0) return null;
            names.Reverse();
            return string.Join("/", names.ToArray());
        }

        private static bool Report(bool success, string status)
        {
            if (status == lastStatus) return success;
            lastStatus = status;
            string message = "[ASS_BodyFix] Island airfield " + status;
            if (success) Debug.Log(message);
            else Debug.LogWarning(message);
            return success;
        }
    }
}
