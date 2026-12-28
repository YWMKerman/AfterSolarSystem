using System;
using System.Globalization;
using UnityEngine;

namespace ASSBodyFix
{
    // One observer per resumed flight. The existing space-centre recovery is independent.
    [KSPAddon(KSPAddon.Startup.Flight, false)]
    public sealed class FlightTerrainRecovery : MonoBehaviour
    {
        const string Tag = "[ASS_FlightTerrainRecovery] ";
        const float Window = 120f, Settle = 2f, Interval = 0.4f, VerifyWindow = 10f;
        const int Confirmations = 4;
        const int TerrainMask = 1 << 15; // Vessel.GetHeightFromTerrain, local scenery
        enum Result { Skip, Hit, Missing }

        Game game;
        string save;
        Vessel vessel;
        CelestialBody body;
        PQS pqs;
        Transform target;
        bool subscribed, armed, attempted, ended, reportedGap;
        float deadline, nextProbe;
        int misses, probes, hits;
        double suspectLat, suspectLon, suspectHeight;

        public void Start()
        {
            if (!TerrainLoading.Enabled("FlightTerrainRecovery", true))
            { Stop(null); return; }
            var mode = FlightDriver.StartupBehaviour;
            if (HighLogic.LoadedScene != GameScenes.FLIGHT ||
                (mode != FlightDriver.StartupBehaviours.RESUME_SAVED_FILE &&
                 mode != FlightDriver.StartupBehaviours.RESUME_SAVED_CACHE))
            { Stop(null); return; }

            deadline = Time.fixedTime + Window;
            GameEvents.onGameSceneLoadRequested.Add(OnLeave);
            subscribed = true;
        }

        void OnLeave(GameScenes scene) { Stop("scene switch"); }
        public void OnDisable() { Stop(null); }
        public void OnDestroy() { Stop(null); }

        void Stop(string why)
        {
            if (ended) return;
            ended = true;
            if (subscribed) GameEvents.onGameSceneLoadRequested.Remove(OnLeave);
            if (armed && why != null)
                Debug.Log(Tag + why + " probes=" + probes + " hits=" + hits + " attempts=" + (attempted ? 1 : 0));
            enabled = false;
        }

        static string F(double n) { return n.ToString("0.######", CultureInfo.InvariantCulture); }
        static bool Finite(double n) { return !double.IsNaN(n) && !double.IsInfinity(n); }

        public void LateUpdate()
        {
            if (ended || !subscribed) return;
            try { Check(Time.fixedTime); }
            catch (Exception ex)
            {
                Stop(null);
                Debug.LogWarning(Tag + "stopped attempted=" + attempted + " no retry " + ex);
            }
        }

        void Check(float now)
        {
            if (HighLogic.LoadedScene != GameScenes.FLIGHT || now >= deadline)
            { Stop(attempted ? "unverified" : "window closed"); return; }
            if (!FlightGlobals.ready || HighLogic.CurrentGame == null)
            { if (armed) Stop("flight ended"); return; }

            var v = FlightGlobals.ActiveVessel;
            if (armed && (vessel == null || v != vessel || game != HighLogic.CurrentGame ||
                save != HighLogic.SaveFolder || body == null || v.mainBody != body ||
                pqs == null || body.pqsController != pqs))
            { Stop("flight context changed"); return; }
            if (v == null || !v.loaded || v.packed || v.mainBody == null)
            { if (armed) Stop("vessel packed or unloaded"); return; }
            if (v.LandedOrSplashed || (v.situation != Vessel.Situations.FLYING &&
                v.situation != Vessel.Situations.SUB_ORBITAL))
            { Stop("outside airborne descent or flight"); return; }

            if (!armed)
            {
                var db = GameDatabase.Instance;
                body = v.mainBody;
                pqs = body.pqsController;
                if (pqs == null || db == null || !SurfaceOriginScope.Includes(
                    db.GetConfigNodes("AfterSolarSystemSettings"), db.GetConfigNodes("Kopernicus"),
                    body.bodyName, body.isHomeWorld, "FlightTerrainRecovery"))
                { Stop(null); return; }
                game = HighLogic.CurrentGame;
                save = HighLogic.SaveFolder;
                vessel = v;
                armed = true;
                deadline = now + Window;
                Debug.Log(Tag + "armed body=" + body.bodyName + " mode=" + FlightDriver.StartupBehaviour +
                    " window=120s attempts<=1");
            }

            // Never let a miss survive a pause, a change of focus or a temporary LOD limit.
            if (MapView.MapIsEnabled || FlightDriver.Pause || TimeWarp.CurrentRate != 1f ||
                !pqs.isStarted || !pqs.isAlive || !pqs.isActive || pqs.isThinking || !pqs.enabled ||
                pqs.isBuildingMaps || !pqs.gameObject.activeInHierarchy || pqs.target == null ||
                pqs.maxLevelAtCurrentTgtSpeed < pqs.maxLevel)
            { target = null; misses = 0; return; }
            if (target != pqs.target)
            {
                target = pqs.target;
                misses = 0;
                nextProbe = now + (attempted ? 0.5f : Settle);
                return;
            }
            if (now < nextProbe) return;
            nextProbe = now + Interval;

            if (attempted)
            {
                // The aircraft can be hundreds of metres beyond the hole by now.
                if (Ray(suspectLat, suspectLon, suspectHeight) == Result.Hit)
                    Stop("verified original site has terrain collision");
                return;
            }

            double height;
            Result result = Probe(v, out height);
            if (result != Result.Skip) probes++;
            if (result == Result.Hit && ++hits == 1)
                Debug.Log(Tag + "terrain collider detected body=" + body.bodyName + " groundASL=" + F(height) +
                    " agl=" + F(v.altitude - height) + " continuing checks");
            if (result != Result.Missing) { misses = 0; return; }
            ++misses;
            if (!reportedGap)
            {
                reportedGap = true;
                Debug.Log(Tag + "possible gap body=" + body.bodyName + " lat=" + F(v.latitude) +
                    " lon=" + F(v.longitude) + " groundASL=" + F(height) + " vesselASL=" + F(v.altitude));
            }
            if (misses < Confirmations) return;

            // A body with no active terrain collider mod does not promise land collisions.
            // Avoid walking the hierarchy until the last check before the rebuild.
            bool expectsColliders = false;
            foreach (var mod in pqs.GetComponentsInChildren<PQSMod_QuadMeshColliders>(true))
                if (mod != null && mod.sphere == pqs && mod.modEnabled)
                { expectsColliders = true; break; }
            if (!expectsColliders) { Stop("no terrain collider mod"); return; }

            // A rebuild also resets child spheres. Do not pull the floor out from another craft.
            var peers = FlightGlobals.VesselsLoaded;
            if (peers == null || !peers.Contains(v)) { misses = 0; return; }
            foreach (var peer in peers)
                if (peer != null && peer != v && peer.loaded && peer.mainBody == body && peer.LandedOrSplashed)
                { Stop("another loaded vessel on the surface"); return; }

            // Latch before any terrain lifecycle callbacks. A thrown or failed rebuild is final.
            attempted = true;
            suspectLat = v.latitude;
            suspectLon = v.longitude;
            suspectHeight = height;
            deadline = now + VerifyWindow;
            nextProbe = now + 1f;
            Debug.LogWarning(Tag + "attempt=1 body=" + body.bodyName + " lat=" + F(suspectLat) +
                " lon=" + F(suspectLon) + " groundASL=" + F(height) + " agl=" + F(v.altitude - height) +
                " level=" + pqs.maxLevel + " consecutiveMisses=" + misses);
            pqs.RebuildSphere();
            Debug.Log(Tag + "RebuildSphere returned, checking original site");
        }

        Result Probe(Vessel v, out double height)
        {
            height = 0;
            double lat = v.latitude, lon = v.longitude, alt = v.altitude;
            int level = pqs.maxLevel;
            var limits = pqs.subdivisionThresholds;
            if (limits == null || level < 1 || level > limits.Length || !Finite(limits[level - 1]) ||
                !Finite(lat) || Math.Abs(lat) >= 89.9 || !Finite(lon) || !Finite(alt) ||
                !Finite(body.Radius) || body.Radius <= 0) return Result.Skip;

            // Stay well inside the last subdivision distance. Airless terrain may be below datum.
            double limit = Math.Min(3500, 0.25 * limits[level - 1]);
            if (limit <= 0 || (body.ocean && alt <= 25)) return Result.Skip;
            Vector3d expected = body.GetWorldSurfacePosition(lat, lon, alt);
            double offset = (expected - (Vector3d)target.position).magnitude;
            if (!Finite(offset) || offset > Math.Min(2000, limit)) return Result.Skip;

            // The height path is independent of the raycast and the vessel's cached radar altitude.
            if (!Land(lat, lon, out height) || alt - height < 10 || alt - height > limit) return Result.Skip;
            Result centre = Ray(lat, lon, height);
            if (centre != Result.Missing) return centre;

            // Test a cross only on a miss. Mixed shoreline, a single mesh edge or an
            // unrelated scenery collider is inconclusive and breaks the streak.
            double dy = Math.Min(20, limit * 0.05) * (180 / Math.PI) / body.Radius;
            double dx = dy / Math.Cos(lat * (Math.PI / 180));
            for (int i = 0; i < 4; ++i)
            {
                double y = lat + (i == 0 ? dy : i == 1 ? -dy : 0);
                double x = lon + (i == 2 ? dx : i == 3 ? -dx : 0);
                double h;
                if (Math.Abs(y) >= 90 || !Land(y, x, out h) ||
                    Ray(y, x, h) != Result.Missing) return Result.Skip;
            }
            return Result.Missing;
        }

        bool Land(double lat, double lon, out double height)
        {
            height = pqs.GetSurfaceHeight(body.GetRelSurfaceNVector(lat, lon)) - body.Radius;
            return Finite(height) && body.Radius + height > 0 && (!body.ocean || height > 25);
        }

        Result Ray(double lat, double lon, double height)
        {
            // Cast through the full column above sea level, including coarse terrain
            // lower than the sampled map. Keep water itself outside the segment.
            double top = Math.Max(height + 600, vessel.altitude);
            double bottom = body.ocean ? 2 : height - 600;
            if (!Finite(top) || !Finite(bottom) || top <= bottom || top - bottom > 100000)
                return Result.Skip;
            Vector3d origin = body.GetWorldSurfacePosition(lat, lon, top);
            Vector3d up = body.GetSurfaceNVector(lat, lon);
            if (!Finite(origin.sqrMagnitude) || !Finite(up.sqrMagnitude) ||
                Math.Abs(up.sqrMagnitude - 1) > 0.001) return Result.Skip;
            RaycastHit hit;
            if (!Physics.Raycast((Vector3)origin, -(Vector3)up, out hit, (float)(top - bottom),
                TerrainMask, QueryTriggerInteraction.Ignore)) return Result.Missing;
            var quad = hit.collider == null ? null : hit.collider.GetComponent<PQ>();
            return quad != null && quad.sphereRoot == pqs ? Result.Hit : Result.Skip;
        }
    }
}
