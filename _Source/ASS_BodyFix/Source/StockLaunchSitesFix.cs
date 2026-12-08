using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace ASSBodyFix
{
    // The native setup coroutine still owns launch registration, spawn points,
    // mobile pad supports, and PQS visibility. No game asset is redistributed.
    [KSPAddon(KSPAddon.Startup.Instantly, true)]
    public sealed class StockLaunchSitesLoader : MonoBehaviour
    {
        private static bool installed;
        public void Awake()
        {
            if (installed) return;
            var harmony = new Harmony("AfterSolarSystem.ASS_BodyFix.StockSites");
            try
            {
                MethodInfo setup = AccessTools.Method(typeof(PSystemSetup), "SetupLaunchSites", Type.EmptyTypes);
                MethodInfo bind = AccessTools.Method(typeof(LaunchSite), "Setup", new[] { typeof(UnityEngine.Object), typeof(PQS[]) });
                MethodInfo extras = AccessTools.Method(typeof(PSystemSetup), "SpawnAdditionalPrefabs",
                    new[] { typeof(bool), typeof(LaunchSite), typeof(GameObject) });
                MethodInfo orient = AccessTools.Method(typeof(PQSCity2), "Orientate", Type.EmptyTypes);
                MethodInfo editor = AccessTools.Method(typeof(EditorDriver), "setupValidLaunchSites", Type.EmptyTypes);
                if (setup == null || bind == null || extras == null || orient == null || editor == null || !editor.IsStatic)
                    throw new MissingMethodException("KSP stock launch-site API");
                harmony.Patch(setup, prefix: Hook(nameof(StockLaunchSitesFix.BeforeStockSetup)));
                harmony.Patch(bind, postfix: Hook(nameof(StockLaunchSitesFix.AfterSiteSetup)));
                harmony.Patch(extras, prefix: Hook(nameof(StockLaunchSitesFix.BeforeAdditionalPrefabs)),
                    postfix: Hook(nameof(StockLaunchSitesFix.AfterAdditionalPrefabs)));
                harmony.Patch(orient, prefix: Hook(nameof(StockLaunchSitesFix.BeforeOrientate)),
                    postfix: Hook(nameof(StockLaunchSitesFix.AfterOrientate)),
                    finalizer: Hook(nameof(StockLaunchSitesFix.FinalizeOrientate)));
                harmony.Patch(editor, prefix: Hook(nameof(StockLaunchSitesFix.BeforeEditorList)));
                installed = true;
                Debug.Log("[ASS_BodyFix] Mars hidden stock launch-site hooks installed.");
            }
            catch (Exception ex)
            {
                harmony.UnpatchAll(harmony.Id);
                Debug.LogWarning("[ASS_BodyFix] Stock launch-site hooks unavailable: " + ex);
            }
        }
        private static HarmonyMethod Hook(string name) { return new HarmonyMethod(typeof(StockLaunchSitesFix), name); }
    }

    internal static class StockLaunchSitesFix
    {
        private const string MainPath = "Assets/Scenery/PQS/Stock Launch Sites/";
        private const string ExtraPath = MainPath + "Launch Sites Set Dressings/Set Dressing Prefabs/";
        private const string SpawnPath = "MobileLaunchPad/SpawnPoint";
        private static readonly FieldInfo BundleField = AccessTools.Field(typeof(LaunchSite), "BundleName");
        private static readonly FieldInfo PrefabField = AccessTools.Field(typeof(LaunchSite), "prefabPath");
        private static readonly FieldInfo ExtrasField = AccessTools.Field(typeof(LaunchSite), "additionalprefabPaths");
        private static readonly FieldInfo LaunchBodyField = AccessTools.Field(typeof(LaunchSite), "body");
        private static readonly FieldInfo SpawnHostField = AccessTools.Field(typeof(LaunchSite.SpawnPoint), "host");
        private static readonly FieldInfo SpawnTransformField = AccessTools.Field(typeof(LaunchSite.SpawnPoint), "spawnPointTransform");
        private static readonly FieldInfo LightSetupField = AccessTools.Field(typeof(DayNightGameObjectSwitch), "setUpComplete");
        private static readonly FieldInfo CityBodyField = AccessTools.Field(typeof(PQSCity2), "body");
        private static readonly MethodInfo ResetCityMethod = AccessTools.Method(typeof(PQSCity2), "Reset", Type.EmptyTypes);
        private static readonly MethodInfo SurfaceHeightMethod = AccessTools.Method(typeof(PQS), "GetSurfaceHeight", new[] { typeof(Vector3d), typeof(bool) });
        private static readonly Dictionary<LaunchSite, OwnedSite> Owned = new Dictionary<LaunchSite, OwnedSite>();
        private static readonly Dictionary<PQSCity2, OwnedSite> Dressings = new Dictionary<PQSCity2, OwnedSite>();
        private static readonly HashSet<string> Warnings = new HashSet<string>();

        internal sealed class SiteSettings
        {
            public string Name;
            public double Latitude, Longitude, Heading, GroundAltitude;
        }
        private sealed class Identity
        {
            public readonly string Name, DisplayTag, Dressing;
            public Identity(string name, string tag, string dressing) { Name = name; DisplayTag = tag; Dressing = dressing; }
        }
        private static readonly Identity[] Identities = {
            new Identity("GlacierLake_Launch_Site", "#autoLOC_6006120", "GlacierLake_SetDressing_AngledFoundations"),
            new Identity("Cove_Launch_Site", "#autoLOC_6006119", "Cove Set Dressing"),
            new Identity("MahiMahi_Launch_Site", "#autoLOC_6006118", "MahiMahi Set Dressing"),
            new Identity("Crater_Launch_Site", "#autoLOC_6006117", "Crater Set Dressing - Angled Foundations")
        };
        private sealed class Building
        {
            public Transform Transform;
            public Vector3 OriginalPosition;
            public Vector3[] Footprint;
        }
        private sealed class OwnedSite
        {
            public LaunchSite Site;
            public CelestialBody Body;
            public PQSCity2 Main, Dressing;
            public Identity Identity;
            public SiteSettings Settings;
            public Building[] Buildings;
            public bool Grounded, PositioningDressing;
            public Vector3 LastPosition;
            public Quaternion LastRotation;
        }

        // This opt-in node is absent outside ASS. Invalid/duplicate entries reject
        // the entire file before any native object or launch definition is touched.
        internal static bool ReadSettings(out Dictionary<string, SiteSettings> settings)
        {
            settings = null;
            ConfigNode[] roots = GameDatabase.Instance == null ? null : GameDatabase.Instance.GetConfigNodes("ASS_BODYFIX_STOCK_SITES");
            if (roots == null || roots.Length == 0) return false;
            if (roots.Length != 1) { Warn("duplicate configuration roots"); return false; }
            bool enabled;
            string flag = roots[0].GetValue("enabled");
            if (flag != null && (!bool.TryParse(flag, out enabled) || !enabled)) return false;
            ConfigNode[] nodes = roots[0].GetNodes("SITE");
            if (nodes == null || nodes.Length == 0 || nodes.Length > Identities.Length) return false;
            var parsed = new Dictionary<string, SiteSettings>(StringComparer.Ordinal);
            foreach (ConfigNode node in nodes)
            {
                var site = new SiteSettings { Name = node.GetValue("name") };
                if (FindIdentity(site.Name) == null || parsed.ContainsKey(site.Name) ||
                    !Number(node, "latitude", out site.Latitude) || !Number(node, "longitude", out site.Longitude) ||
                    !Number(node, "heading", out site.Heading) ||
                    (node.HasValue("groundAltitude") && !Number(node, "groundAltitude", out site.GroundAltitude)) ||
                    Math.Abs(site.Latitude) >= 89.9 || Math.Abs(site.Longitude) > 180.0 ||
                    site.Heading < 0.0 || site.Heading >= 360.0 || site.GroundAltitude < 0.0 || site.GroundAltitude > 100000.0)
                { Warn("invalid or duplicate site configuration"); return false; }
                parsed.Add(site.Name, site);
            }
            settings = parsed;
            return true;
        }
        private static bool Number(ConfigNode node, string key, out double value)
        {
            return double.TryParse(node.GetValue(key), NumberStyles.Float, CultureInfo.InvariantCulture, out value) && Finite(value);
        }
        private static Identity FindIdentity(string name)
        {
            foreach (Identity identity in Identities) if (identity.Name == name) return identity;
            return null;
        }
        private static CelestialBody Home()
        {
            CelestialBody body = FlightGlobals.GetHomeBody();
            return body != null && body.name == "Mars" && body.isHomeWorld && body.pqsController != null &&
                Finite(body.Radius) && body.Radius > 0.0 ? body : null;
        }
        private static bool IsStock(LaunchSite site, Identity identity)
        {
            if (site == null || identity == null || BundleField == null || PrefabField == null || ExtrasField == null ||
                LaunchBodyField == null || LaunchBodyField.FieldType != typeof(CelestialBody) ||
                site.name != identity.Name || site.launchSiteName != identity.DisplayTag || site.editorFacility != EditorFacility.VAB ||
                site.launchSiteTransformURL != identity.Name || (BundleField.GetValue(site) as string) != "stock" ||
                (PrefabField.GetValue(site) as string) != MainPath + identity.Name + ".prefab" ||
                site.spawnPoints == null || site.spawnPoints.Length != 1 || site.spawnPoints[0] == null ||
                site.spawnPoints[0].name != identity.Name || site.spawnPoints[0].spawnTransformURL != SpawnPath) return false;
            string[] extra = ExtrasField.GetValue(site) as string[];
            return extra != null && extra.Length == 1 && extra[0] == ExtraPath + identity.Dressing;
        }

        public static void BeforeStockSetup(PSystemSetup __instance)
        {
            try
            {
                CelestialBody body = Home();
                Dictionary<string, SiteSettings> settings;
                if (body == null || __instance.StockLaunchSites == null || !ReadSettings(out settings)) return;
                foreach (Identity identity in Identities)
                {
                    SiteSettings target;
                    if (!settings.TryGetValue(identity.Name, out target)) continue;
                    LaunchSite definition = null;
                    int count = 0;
                    foreach (LaunchSite site in __instance.StockLaunchSites)
                        if (site != null && site.name == identity.Name) { definition = site; count++; }
                    if (count != 1 || !IsStock(definition, identity)) { Warn("missing or ambiguous native definition: " + identity.Name); continue; }
                    OwnedSite owned;
                    if (Owned.TryGetValue(definition, out owned))
                    {
                        if (owned.Body == body && owned.Main != null && owned.Main.sphere == body.pqsController &&
                            definition.pqsCity2 == owned.Main && owned.Main.transform.parent == body.pqsController.transform)
                        { definition.pqsName = body.pqsController.gameObject.name; continue; }
                        Warn("owned runtime site changed; not replacing it: " + identity.Name);
                        continue;
                    }
                    if (definition.IsSetup || (definition.pqsName != "Kerbin" && definition.pqsName != body.pqsController.gameObject.name) ||
                        body.pqsController.transform.Find(identity.Name) != null)
                    { Warn("another runtime object already owns " + identity.Name); continue; }
                    Prepare(definition, identity, target, body);
                }
            }
            catch (Exception ex) { Warn("preparation: " + ex.Message); }
        }

        private static bool ValidSource(PQSCity2 city, Identity identity)
        {
            return city != null && city.name == identity.Name && city.objectName == identity.Name &&
                city.transform.Find(SpawnPath) != null && city.GetComponent<Expansions.Missions.Scenery.Scripts.PositionMobileLaunchPad>() != null;
        }
        private static PQSCity2 NativeSource(LaunchSite site, Identity identity)
        {
            PQSCity2 source = site.pqsCity2;
            // Serialized stock definitions point at complete, unparented prefabs.
            // Never use an arbitrary active instance as a cloning source.
            if (ValidSource(source, identity) && source.transform.parent == null) return source;
            Type injector = AccessTools.TypeByName("Kopernicus.Injector");
            PropertyInfo stockProperty = injector == null ? null : injector.GetProperty("StockSystemPrefab",
                BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
            MethodInfo getter = stockProperty == null ? null : stockProperty.GetGetMethod(true);
            PSystem system = getter == null || !getter.IsStatic || getter.GetParameters().Length != 0 ? null : getter.Invoke(null, null) as PSystem;
            if (system == null || system.rootBody == null) return null;
            var queue = new Queue<PSystemBody>();
            var visited = new HashSet<PSystemBody>();
            queue.Enqueue(system.rootBody);
            PQSCity2 match = null;
            while (queue.Count != 0)
            {
                PSystemBody body = queue.Dequeue();
                if (body == null || !visited.Add(body)) continue;
                if (body.celestialBody != null && body.celestialBody.name == "Kerbin" && body.pqsVersion != null)
                    foreach (PQSCity2 candidate in body.pqsVersion.GetComponentsInChildren<PQSCity2>(true))
                        if (ValidSource(candidate, identity)) { if (match != null) return null; match = candidate; }
                if (body.children != null) foreach (PSystemBody child in body.children) queue.Enqueue(child);
            }
            return match;
        }
        private static void Prepare(LaunchSite site, Identity identity, SiteSettings settings, CelestialBody body)
        {
            GameObject staging = null, clone = null;
            string originalPqsName = site.pqsName;
            PQSCity2 originalCity = site.pqsCity2;
            bool originalDiscovery = site.requiresPOIVisit;
            CelestialBody originalBody = null;
            bool recorded = false;
            try
            {
                originalBody = LaunchBodyField.GetValue(site) as CelestialBody;
                PQSCity2 source = NativeSource(site, identity);
                GameObject dressing = AssetBase.GetPrefab(identity.Dressing);
                if (source == null || dressing == null || dressing.GetComponent<PQSCity2>() == null || dressing.transform.Find("Objects") == null)
                { Warn("native pad/dressing asset unavailable: " + identity.Name); return; }
                // Inactive staging prevents Start/visibility/positioning from seeing
                // the serialized Kerbin references while the clone is configured.
                staging = new GameObject("ASS_StockSite_Staging");
                staging.SetActive(false);
                clone = UnityEngine.Object.Instantiate(source.gameObject, staging.transform);
                clone.name = identity.Name;
                clone.SetActive(false);
                PQSCity2 city = clone.GetComponent<PQSCity2>();
                if (!ValidSource(city, identity)) throw new InvalidOperationException("incomplete native pad clone");
                clone.transform.SetParent(body.pqsController.transform, false);
                Configure(city, body, settings, false);
                var owned = new OwnedSite { Site = site, Body = body, Main = city, Settings = settings, Identity = identity };
                // Keep the prefab and source launch definition unchanged until all
                // validation/configuration succeeds. Native Setup resolves the clone.
                Owned.Add(site, owned);
                recorded = true;
                site.pqsName = body.pqsController.gameObject.name;
                site.pqsCity2 = city;
                // LaunchSite.Body is a lazy cache, not a live City2 lookup. A
                // previous reader may already have cached the original Kerbin.
                LaunchBodyField.SetValue(site, body);
                city.launchSite = site;
                clone.SetActive(true);
                clone = null;
                Debug.Log("[ASS_BodyFix] Prepared Mars stock site " + identity.Name + " at " +
                    settings.Latitude.ToString("F6", CultureInfo.InvariantCulture) + ", " + settings.Longitude.ToString("F6", CultureInfo.InvariantCulture));
            }
            catch (Exception ex)
            {
                if (recorded)
                {
                    Owned.Remove(site);
                    site.pqsName = originalPqsName;
                    site.pqsCity2 = originalCity;
                    site.requiresPOIVisit = originalDiscovery;
                    LaunchBodyField.SetValue(site, originalBody);
                }
                Warn(identity.Name + " asset preparation: " + ex.Message);
            }
            finally
            {
                if (clone != null) { clone.SetActive(false); UnityEngine.Object.Destroy(clone); }
                if (staging != null) UnityEngine.Object.Destroy(staging);
            }
        }
        private static void Configure(PQSCity2 city, CelestialBody body, SiteSettings settings, bool dressing)
        {
            city.sphere = body.pqsController;
            if (CityBodyField == null || ResetCityMethod == null || SurfaceHeightMethod == null)
                throw new MissingMemberException("native City2 body/reset/surface API");
            CityBodyField.SetValue(city, body);
            city.lat = settings.Latitude;
            city.lon = settings.Longitude;
            city.alt = settings.GroundAltitude;
            city.baseRotFacesNorthPole = false;
            city.rotation = CityRotation(settings.Heading, settings.Longitude);
            city.OrientateOnStart = false;
            city.OrientateOnPostSetup = dressing;
            city.setOnWaterSurface = false;
            ResetCityMethod.Invoke(city, null);
            foreach (DayNightGameObjectSwitch lights in city.GetComponentsInChildren<DayNightGameObjectSwitch>(true))
            {
                lights.body = body;
                lights.latitude = settings.Latitude;
                lights.longitude = settings.Longitude;
                lights.altitude = settings.GroundAltitude;
                if (LightSetupField != null) LightSetupField.SetValue(lights, false);
            }
        }

        public static void AfterSiteSetup(LaunchSite __instance, bool __result)
        {
            try
            {
                OwnedSite owned;
                if (!__result || !Owned.TryGetValue(__instance, out owned) || !Bound(owned)) return;
                // Only a successfully bound, explicitly configured ASS site skips
                // stock discovery. No save POI flags or global options are edited.
                __instance.requiresPOIVisit = false;
                owned.Main.launchSite = __instance;
            }
            catch (Exception ex) { Warn("native binding: " + ex.Message); }
        }
        private static bool Bound(OwnedSite owned)
        {
            LaunchSite site = owned.Site;
            CelestialBody body = Home();
            if (body == null || body != owned.Body || owned.Main == null || !IsStock(site, owned.Identity) || !site.IsSetup ||
                site.Body != body || site.launchsitePQS != body.pqsController || site.pqsCity2 != owned.Main ||
                site.pqsName != body.pqsController.gameObject.name || owned.Main.sphere != body.pqsController ||
                owned.Main.transform.parent != body.pqsController.transform || site.launchSiteTransform != owned.Main.transform) return false;
            Transform spawn = owned.Main.transform.Find(SpawnPath);
            return spawn != null && site.spawnPoints[0].GetSpawnPointTransform() == spawn;
        }
        public static void BeforeEditorList()
        {
            try
            {
                Dictionary<string, SiteSettings> settings;
                if (!ReadSettings(out settings)) return;
                foreach (OwnedSite owned in Owned.Values)
                {
                    if (!settings.ContainsKey(owned.Site.name) || !Bound(owned) || !owned.Main.PositioningCompleted) continue;
                    EnsureDressingPositioned(owned);
                    owned.Site.SetSpawnPointsLatLonAlt();
                    LaunchSite.SpawnPoint point = owned.Site.spawnPoints[0];
                    if (point.latlonaltSet && Finite(point.latitude) && Finite(point.longitude) && Finite(point.altitude) &&
                        Math.Abs(point.latitude) <= 90.0 && Math.Abs(point.longitude) <= 180.0)
                        owned.Site.requiresPOIVisit = false;
                }
            }
            catch (Exception ex) { Warn("editor availability: " + ex.Message); }
        }
        public static bool BeforeAdditionalPrefabs(bool __0, LaunchSite __1, GameObject __2)
        {
            OwnedSite owned;
            // Native helper unconditionally Instantiates; do not multiply the
            // surrounding buildings if another component repeats setup.
            return !__0 || __1 == null || !Owned.TryGetValue(__1, out owned) || owned.Body == null || owned.Body.pqsController == null ||
                __2 != owned.Body.pqsController.gameObject || owned.Dressing == null;
        }
        public static void AfterAdditionalPrefabs(bool __0, LaunchSite __1, GameObject __2)
        {
            PQSCity2 found = null;
            try
            {
                OwnedSite owned;
                if (!__0 || __1 == null || !Owned.TryGetValue(__1, out owned) || !Bound(owned) ||
                    __2 != owned.Body.pqsController.gameObject || owned.Dressing != null) return;
                foreach (PQSCity2 city in __2.GetComponentsInChildren<PQSCity2>(true))
                    if (city.name == owned.Identity.Dressing && city.transform.parent == __2.transform && city.sphere == owned.Body.pqsController)
                    { if (found != null) { Warn("duplicate dressing: " + owned.Identity.Name); return; } found = city; }
                if (found == null) { Warn("native dressing did not load: " + owned.Identity.Name); return; }
                Building[] buildings = CaptureBuildings(found);
                Configure(found, owned.Body, owned.Settings, true);
                // Preserve the native scenery representation: an unregistered
                // LaunchSite with an initialized empty spawn array. Null inline
                // records are not a durable invariant across Unity serialization.
                EnsureSceneryRecord(found);
                owned.Buildings = buildings;
                owned.Dressing = found;
                Dressings.Add(found, owned);
            }
            catch (Exception ex)
            {
                // Unsupported scenery must not remain visible at its original
                // Kerbin-authored altitude on Mars. The rocket pad remains usable.
                if (found != null) found.gameObject.SetActive(false);
                Warn("dressing relocation: " + ex.Message);
            }
        }

        private static Building[] CaptureBuildings(PQSCity2 city)
        {
            Transform objects = city.transform.Find("Objects");
            if (objects == null) throw new InvalidOperationException("native Objects group is missing");
            var buildings = new List<Building>();
            for (int i = 0; i < objects.childCount; i++)
            {
                Transform group = objects.GetChild(i);
                var feet = new List<Vector3>();
                foreach (MeshCollider collider in group.GetComponentsInChildren<MeshCollider>(true))
                {
                    if (collider.sharedMesh == null || (collider.sharedMesh.name != "Foundation Column" &&
                        collider.sharedMesh.name != "Foundation Corner")) continue;
                    Matrix4x4 toRoot = RelativeMatrix(city.transform, collider.transform);
                    Bounds bounds = collider.sharedMesh.bounds;
                    Vector3 minimum = new Vector3(float.PositiveInfinity, float.PositiveInfinity, float.PositiveInfinity);
                    Vector3 maximum = new Vector3(float.NegativeInfinity, float.NegativeInfinity, float.NegativeInfinity);
                    for (int corner = 0; corner < 8; corner++)
                    {
                        Vector3 point = toRoot.MultiplyPoint3x4(new Vector3(
                            (corner & 1) == 0 ? bounds.min.x : bounds.max.x,
                            (corner & 2) == 0 ? bounds.min.y : bounds.max.y,
                            (corner & 4) == 0 ? bounds.min.z : bounds.max.z));
                        minimum = Vector3.Min(minimum, point);
                        maximum = Vector3.Max(maximum, point);
                    }
                    if (!Finite(minimum.y) || !Finite(maximum.y)) throw new InvalidOperationException("invalid foundation bounds: " + group.name);
                    feet.Add(new Vector3((minimum.x + maximum.x) * 0.5f, minimum.y, (minimum.z + maximum.z) * 0.5f));
                }
                if (feet.Count == 0) throw new InvalidOperationException("native foundation colliders missing: " + group.name);
                // Every support is sampled independently: the sloped stock bases
                // have different leg lengths. Keep even the highest foot buried;
                // using the global lowest bound would suspend the shorter legs.
                // Exclude tower flares, lamps, roof meshes and platform tops.
                buildings.Add(new Building { Transform = group, OriginalPosition = group.localPosition, Footprint = feet.ToArray() });
            }
            if (buildings.Count == 0) throw new InvalidOperationException("empty native dressing");
            return buildings.ToArray();
        }
        private static Matrix4x4 RelativeMatrix(Transform root, Transform leaf)
        {
            Matrix4x4 matrix = Matrix4x4.identity;
            Transform current = leaf;
            while (current != root)
            {
                if (current == null) throw new InvalidOperationException("mesh is outside its dressing");
                matrix = Matrix4x4.TRS(current.localPosition, current.localRotation, current.localScale) * matrix;
                current = current.parent;
            }
            return matrix;
        }
        public static void BeforeOrientate(PQSCity2 __instance)
        {
            try
            {
                if (__instance == null) return;
                OwnedSite owned;
                bool scenery = Dressings.TryGetValue(__instance, out owned) && owned.Dressing == __instance && owned.Body != null &&
                    owned.Body == Home() && __instance.sphere == owned.Body.pqsController &&
                    __instance.transform.parent == owned.Body.pqsController.transform;
                LaunchSite record = __instance.launchSite;
                bool invalid = record != null && (record.spawnPoints == null || Array.Exists(record.spawnPoints, point => point == null));
                if (invalid)
                    Warn("uninitialized City2 launch record before native orientation: " + DescribeOrientation(__instance) +
                        "; ownedScenery=" + scenery);
                // Do not suppress the native method, null-check all launch sites,
                // or erase a real pad's spawns. This root is scenery owned by this
                // patch, and must never act as a separately registered launch site.
                if (scenery) EnsureSceneryRecord(__instance);
            }
            catch (Exception ex) { Warn("scenery launch-record validation: " + ex.Message); }
        }
        public static Exception FinalizeOrientate(PQSCity2 __instance, Exception __exception)
        {
            if (__exception == null) return null;
            try
            {
                Warn("City2 native orientation failed: " + DescribeOrientation(__instance) +
                    "; exception=" + __exception.GetType().FullName + ": " + __exception.Message);
            }
            catch (Exception) { /* Diagnostics must never replace the original exception. */ }
            // Return the identical exception object: do not suppress, wrap or
            // turn a failed native terrain/launch initialization into success.
            return __exception;
        }
        private static string DescribeOrientation(PQSCity2 city)
        {
            if (city == null) return "city=null";
            LaunchSite site = city.launchSite;
            string role = Dressings.ContainsKey(city) ? "ownedScenery" : "other";
            foreach (OwnedSite owned in Owned.Values) if (owned.Main == city) { role = "ownedPad"; break; }
            string result = "city=" + city.name + "; object=" + city.objectName +
                "; pqs=" + (city.sphere == null ? "null" : city.sphere.name) + "; role=" + role;
            if (site == null) return result + "; site=null";
            result += "; site=" + (site.name ?? "null") + "; setup=" + site.IsSetup +
                "; spawns=" + (site.spawnPoints == null ? "null" : site.spawnPoints.Length.ToString(CultureInfo.InvariantCulture)) +
                "; rootTransform=" + (site.launchSiteTransform == null ? "null" : site.launchSiteTransform.name);
            if (site.spawnPoints != null && site.spawnPoints.Length != 0)
            {
                LaunchSite.SpawnPoint point = site.spawnPoints[0];
                if (point == null) return result + "; firstSpawn=null";
                // Read cached fields only; calling GetSpawnPointTransform here
                // would mutate lazy state and could throw the same exception.
                LaunchSite host = SpawnHostField == null ? null : SpawnHostField.GetValue(point) as LaunchSite;
                Transform transform = SpawnTransformField == null ? null : SpawnTransformField.GetValue(point) as Transform;
                result += "; firstSpawn=" + (point.name ?? "null") + "; spawnUrl=" + (point.spawnTransformURL ?? "null") +
                    "; spawnHost=" + (host == null ? "null" : host.name) +
                    "; spawnTransform=" + (transform == null ? "null" : transform.name);
            }
            return result;
        }
        private static void EnsureSceneryRecord(PQSCity2 city)
        {
            LaunchSite record = city.launchSite;
            if (record != null && !record.IsSetup && string.IsNullOrEmpty(record.name) &&
                record.spawnPoints != null && record.spawnPoints.Length == 0) return;
            // A fresh record avoids mutating a shared real LaunchSite if another
            // serializer/caller copied its reference onto the dressing component.
            city.launchSite = new LaunchSite("", "", "", new LaunchSite.SpawnPoint[0], city.objectName, (EditorFacility)0) {
                poiName = "POIKerbin" + city.objectName
            };
        }
        public static void AfterOrientate(PQSCity2 __instance)
        {
            try
            {
                if (__instance == null) return;
                OwnedSite owned;
                if (!Dressings.TryGetValue(__instance, out owned))
                {
                    // Existing-City2 setup does not start a PQS sphere; its final
                    // ResetModList calls OnSetup only. Explicitly finish the one
                    // matching dressing after native positioning of its main pad.
                    foreach (OwnedSite candidate in Owned.Values)
                        if (candidate.Main == __instance) { EnsureDressingPositioned(candidate); break; }
                    return;
                }
                if (!__instance.PositioningCompleted ||
                    owned.Body != Home() || owned.Buildings == null || __instance.sphere != owned.Body.pqsController) return;
                Vector3 position = __instance.transform.localPosition;
                Quaternion rotation = __instance.transform.localRotation;
                if (owned.Grounded && position == owned.LastPosition && rotation == owned.LastRotation) return;
                float[] shifts = new float[owned.Buildings.Length];
                for (int i = 0; i < shifts.Length; i++)
                {
                    double shift = double.PositiveInfinity;
                    foreach (Vector3 foot in owned.Buildings[i].Footprint)
                    {
                        Vector3d radial = (Vector3d)(rotation * foot) + (Vector3d)position;
                        double radius = radial.magnitude;
                        if (!Finite(radius) || radius <= 0.0) throw new InvalidOperationException("invalid building position");
                        // Same internal overload used by native City2. The public
                        // overload passes false and can skip FlattenArea outside
                        // an active terrain quad (including the polar platform).
                        double terrain = (double)SurfaceHeightMethod.Invoke(__instance.sphere, new object[] { radial / radius, true });
                        if (!Finite(terrain) || terrain <= owned.Body.Radius || terrain > owned.Body.Radius + 100000.0)
                            throw new InvalidOperationException("building footprint is underwater or terrain is unavailable");
                        shift = Math.Min(shift, terrain - radius);
                    }
                    if (!Finite(shift) || Math.Abs(shift) > 500.0) throw new InvalidOperationException("unexpected foundation adjustment");
                    shifts[i] = (float)(shift - 0.35); // Small burial joins the native foundation to the ground.
                }
                // Apply only after all terrain samples pass validation.
                for (int i = 0; i < shifts.Length; i++)
                {
                    Building building = owned.Buildings[i];
                    Vector3 direction = building.Transform.parent.InverseTransformVector(__instance.transform.up);
                    building.Transform.localPosition = building.OriginalPosition + direction * shifts[i];
                }
                owned.Grounded = true;
                owned.LastPosition = position;
                owned.LastRotation = rotation;
            }
            catch (Exception ex) { Warn("foundation placement: " + ex.Message); }
        }
        private static void EnsureDressingPositioned(OwnedSite owned)
        {
            PQSCity2 dressing = owned.Dressing;
            if (dressing == null || owned.Main == null || owned.PositioningDressing || !owned.Main.PositioningCompleted || !Bound(owned) ||
                (dressing.PositioningCompleted && owned.Grounded)) return;
            owned.PositioningDressing = true;
            try
            {
                // The native main pad coroutine has already moved to this site
                // and completed its orientation. These calls affect only this
                // cloned scenery root, never rebuild the sphere or other sites.
                // Orientate's postfix then grounds the building supports. A guard
                // prevents reentry; later editor entry can retry failed sampling.
                dressing.OnSetup();
                dressing.OnPostSetup();
            }
            finally { owned.PositioningDressing = false; }
        }
        internal static double CityRotation(double heading, double longitude)
        {
            // Native baseRotFacesNorthPole=false gives true +Z heading
            // 90 + longitude + rotation. Do not copy Kerbin's raw rotation.
            double value = heading - 90.0 - longitude;
            return ((value + 180.0) % 360.0 + 360.0) % 360.0 - 180.0;
        }
        private static bool Finite(double value) { return !double.IsNaN(value) && !double.IsInfinity(value); }
        private static void Warn(string message)
        {
            if (Warnings.Add(message)) Debug.LogWarning("[ASS_BodyFix] Mars stock sites: " + message);
        }
    }
}
