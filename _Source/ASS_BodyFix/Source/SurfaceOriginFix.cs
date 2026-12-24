using System;
using System.Globalization;
using UnityEngine;

namespace ASSBodyFix
{
    // Use the final ModuleManager nodes to scope both independent flight fixes to ASS bodies.
    // Internal body names can differ from identifiers, localized labels and stock templates.
    internal static class SurfaceOriginScope
    {
        private static bool Under(string url, string folder)
        {
            return url != null && url.Replace('\\', '/').Trim().StartsWith(folder, StringComparison.OrdinalIgnoreCase);
        }

        private static bool Owned(ConfigNode node, ConfigNode properties)
        {
            if (Under(node.GetValue("cacheFile"), "AfterSolarSystem/ASSKopernicus/Cache/")) return true;
            // Parallax Continued replaces the mesh cache on many solid bodies.
            string map = properties == null ? null : properties.GetValue("biomeMap");
            if (Under(map, "AfterSolarSystem/Textures/")) return true;
            foreach (var scaled in node.GetNodes("ScaledVersion"))
                if (scaled.HasNode("ASS_Ellipsoid")) return true;
            return false;
        }

        internal static bool Includes(ConfigNode[] settings, ConfigNode[] systems, string name, bool home)
        {
            return Includes(settings, systems, name, home, "SurfaceOriginFix");
        }

        internal static bool Includes(ConfigNode[] settings, ConfigNode[] systems, string name, bool home,
            string setting)
        {
            if (settings == null || settings.Length != 1 || settings[0] == null || systems == null ||
                String.IsNullOrEmpty(name)) return false;
            string opt = settings[0].GetValue(setting);
            bool enabled;
            if (opt != null && (!Boolean.TryParse(opt, out enabled) || !enabled)) return false;

            // Resolve Kerbin only when both KSP and the selected ASS configuration mark it as home.
            bool alias = home && name == "Kerbin";
            bool found = false;
            foreach (var system in systems)
            {
                if (system == null) continue;
                foreach (var node in system.GetNodes("Body"))
                {
                    string internalName = node.GetValue("name");
                    if (String.IsNullOrEmpty(internalName)) continue;
                    if (!alias && internalName != name) continue;
                    var properties = node.GetNode("Properties");
                    bool isHome;
                    if (alias && (properties == null ||
                        !Boolean.TryParse(properties.GetValue("isHomeWorld"), out isHome) || !isHome)) continue;
                    if (found || !Owned(node, properties)) return false;
                    found = true;
                }
            }
            return found;
        }
    }

    // The local frame can move substantially between initial placement and physics release.
    // Shift KSP's common origin once in that interval. Never set an individual vessel's pose.
    [KSPAddon(KSPAddon.Startup.Flight, false)]
    public sealed class SurfaceOriginFix : MonoBehaviour
    {
        private const string Tag = "[ASS_BodyFix] SurfaceOrigin ";
        private const double MinimumDistance = 10000.0;
        // At 2^24 m even a 1 m step is no longer representable in a float.
        private const double MaxDistance = 16777216.0;
        private const float Window = 24f;
        private const int RequiredFrames = 3;
        private bool ended, watching;
        private float started;
        private int stable, peers;
        private Vector3d anchor;
        private Game game;
        private string save;
        private CelestialBody body;
        private Vessel focus;

        private static string F(double x) { return x.ToString("0.######", CultureInfo.InvariantCulture); }
        private static bool Finite(double x) { return !Double.IsNaN(x) && !Double.IsInfinity(x); }

        private static bool HasBody(Vessel v)
        {
            return v != null && v.orbitDriver != null && v.orbitDriver.orbit != null && v.mainBody != null;
        }

        private void Finish()
        {
            if (ended) return;
            ended = true;
            if (watching)
            {
                GameEvents.onVesselGoOffRails.Remove(OnUnpack);
                GameEvents.onGameSceneLoadRequested.Remove(OnLeave);
            }
            enabled = false;
        }

        private void OnUnpack(Vessel v) { Finish(); }
        private void OnLeave(GameScenes scene) { Finish(); }
        public void OnDisable() { Finish(); }
        public void OnDestroy() { Finish(); }

        public void Update()
        {
            if (ended) return;
            try { Check(); }
            catch (Exception ex)
            {
                Finish();
                Debug.LogWarning(Tag + "stopped without retry: " + ex);
            }
        }

        private void Check()
        {
            if (!FlightGlobals.ready) { if (watching) Finish(); return; }
            var v = FlightGlobals.ActiveVessel;
            if (HighLogic.LoadedScene != GameScenes.FLIGHT || HighLogic.CurrentGame == null ||
                MapView.MapIsEnabled || !HasBody(v) || !v.loaded || !v.packed ||
                !v.Landed || v.situation != Vessel.Situations.LANDED || TimeWarp.CurrentRate != 1f)
            { Finish(); return; }

            if (!watching)
            {
                game = HighLogic.CurrentGame;
                save = HighLogic.SaveFolder;
                body = v.mainBody;
                focus = v;
                var db = GameDatabase.Instance;
                if (db == null || !SurfaceOriginScope.Includes(db.GetConfigNodes("AfterSolarSystemSettings"),
                    db.GetConfigNodes("Kopernicus"), body.bodyName, body.isHomeWorld))
                { Finish(); return; }
                started = Time.realtimeSinceStartup;
                watching = true;
                GameEvents.onVesselGoOffRails.Add(OnUnpack);
                GameEvents.onGameSceneLoadRequested.Add(OnLeave);
            }
            if (v != focus || v.mainBody != body || HighLogic.CurrentGame != game || HighLogic.SaveFolder != save ||
                Time.realtimeSinceStartup - started > Window)
            { Finish(); return; }

            var origin = FloatingOrigin.fetch;
            if (origin == null || origin.continuous || v.transform == null) { stable = 0; return; }
            Vector3d p = v.transform.position;
            double distance = p.magnitude, threshold = origin.threshold;
            // Distance to Unity's origin is independent of radius. A radius-derived ceiling
            // made the old trial unreachable on tiny bodies such as Dimorphos.
            if (!Finite(distance) || !Finite(threshold) || threshold <= 0 || distance >= MaxDistance ||
                !Finite(body.Radius) || body.Radius <= 0)
            { Finish(); return; }
            if (distance < Math.Max(MinimumDistance, threshold * 2)) { stable = 0; return; }

            var list = FlightGlobals.VesselsLoaded;
            if (list == null || list.Count == 0 || !list.Contains(v)) { stable = 0; return; }
            int count = list.Count;
            for (int i = 0; i < count; i++)
            {
                var u = list[i];
                if (u == null || !u.loaded || !u.packed) { Finish(); return; }
                if (!HasBody(u) || u.mainBody != body || !u.LandedOrSplashed ||
                    u.rootPart == null || u.precalc == null || u.transform == null) { stable = 0; return; }
                Vector3d delta = (Vector3d)u.transform.position - p;
                if (!Finite(delta.sqrMagnitude) || delta.sqrMagnitude > 2500d * 2500d) { stable = 0; return; }
            }

            // ASS's irregular bodies can have real terrain above 50 km ASL. Validate the
            // current geodetic position against the body frame, including negative heights.
            double lat = v.latitude, lon = v.longitude, alt = v.altitude;
            if (!Finite(lat) || Math.Abs(lat) > 90 || !Finite(lon) || !Finite(alt) ||
                body.Radius + alt <= 0 || Math.Abs(alt) > Math.Min(100000d, 4d * body.Radius) ||
                !Finite(v.srfSpeed) || Math.Abs(v.srfSpeed) > 1)
            { stable = 0; return; }
            double mismatch = (p - body.GetWorldSurfacePosition(lat, lon, alt)).magnitude;
            double tolerance = Math.Min(12d, Math.Max(0.25d, body.Radius * 0.01d));
            if (!Finite(mismatch) || mismatch > tolerance) { stable = 0; return; }

            if (stable == 0 || peers != count || (p - anchor).sqrMagnitude > 0.25d)
            {
                anchor = p;
                peers = count;
                stable = 1;
                return;
            }
            if (++stable < RequiredFrames) return;
            if (ended || !FlightGlobals.ready || HighLogic.LoadedScene != GameScenes.FLIGHT ||
                game != HighLogic.CurrentGame || save != HighLogic.SaveFolder || v != FlightGlobals.ActiveVessel ||
                !v.packed || !v.Landed || v.mainBody != body || list.Count != count || origin != FloatingOrigin.fetch ||
                origin.continuous || TimeWarp.CurrentRate != 1f || MapView.MapIsEnabled)
            { Finish(); return; }

            bool clear = FloatingOrigin.TerrainShaderOffset.sqrMagnitude < 1e-12;
            Vector3d relative = p - body.position;
            // Mark the attempt consumed before dispatching any stock events, even if a listener fails.
            Finish();
            FloatingOrigin.SetOffset(p);
            if (clear && FloatingOrigin.TerrainShaderOffset.sqrMagnitude > 1.0)
                FloatingOrigin.ResetTerrainShaderOffset();
            Vector3d after = v.transform.position;
            Debug.Log(Tag + "applied body=" + body.bodyName + " frame=" + Time.frameCount +
                " loaded=" + count + " packed=" + v.packed + " before_m=" + F(distance) +
                " after_m=" + F(after.magnitude) + " bodyRelativeError_m=" + F(((after - body.position) - relative).magnitude) +
                " dLat=" + F(v.latitude - lat) + " dLon=" + F(v.longitude - lon) + " dASL_m=" + F(v.altitude - alt));
        }
    }
}
