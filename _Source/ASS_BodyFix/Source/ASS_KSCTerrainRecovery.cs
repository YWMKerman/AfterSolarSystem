using System;
using System.Globalization;
using UnityEngine;

namespace AfterSolarSystem.KSCTerrainRecovery
{
    // Experimental recovery, not a diagnosis of the underlying terrain failure.
    [KSPAddon(KSPAddon.Startup.EveryScene, false)]
    public sealed class KSCTerrainRecovery : MonoBehaviour
    {
        const string Prefix = "[ASS_KSCTerrainRecovery] ";
        const float EarliestAttempt = 45f, StableSeconds = 5f, Timeout = 150f;
        static string lastGameplaySave;
        string save;
        float started, readySince = -1f;
        bool armed, subscribed, attempted;
        PQS readyPqs;
        Transform readyTarget;

        void Awake()
        {
            GameScenes scene = HighLogic.LoadedScene;
            if (scene != GameScenes.SPACECENTER && scene != GameScenes.FLIGHT)
            { Destroy(this); return; }

            if (!ASSBodyFix.TerrainLoading.Enabled("KSCTerrainRecovery", true))
            { Destroy(this); return; }

            string previous = lastGameplaySave;
            save = HighLogic.SaveFolder;
            if (!string.IsNullOrEmpty(save)) lastGameplaySave = save;
            if (scene != GameScenes.SPACECENTER || string.IsNullOrEmpty(previous) ||
                string.IsNullOrEmpty(save) || string.Equals(previous, save, StringComparison.Ordinal))
            { Destroy(this); return; }

            started = Time.realtimeSinceStartup;
            armed = true;
            GameEvents.onGameSceneLoadRequested.Add(OnSceneRequested);
            subscribed = true;
            Debug.Log(Prefix + "armed previousSave=" + Clean(previous) + " save=" + Clean(save) +
                " scene=SPACECENTER earliest=45s stable=5s timeout=150s target=Mars attempts<=1");
        }

        void OnSceneRequested(GameScenes scene)
        { if (armed) Stop("cancelled: scene transition requested to " + scene); }

        void Update()
        {
            if (!armed || attempted) return;
            if (HighLogic.LoadedScene != GameScenes.SPACECENTER ||
                !string.Equals(HighLogic.SaveFolder, save, StringComparison.Ordinal))
            { Stop("cancelled: scene or save changed"); return; }

            float elapsed = Time.realtimeSinceStartup - started;
            if (elapsed >= Timeout) { Stop("abandoned: readiness timeout"); return; }
            if (elapsed < EarliestAttempt) return;

            try
            {
                CelestialBody home = FlightGlobals.GetHomeBody();
                if (home != null && (!home.isHomeWorld || home.name != "Mars"))
                { Stop("skipped: home world is not Mars"); return; }
                PQS pqs = home == null ? null : home.pqsController;
                Transform target = pqs == null ? null : pqs.target;
                KSP.UI.UIMasterController ui = KSP.UI.UIMasterController.Instance;
                bool visibleUI = ui != null && ui.mainCanvas != null && ui.mainCanvas.enabled &&
                    ui.mainCanvas.gameObject.activeInHierarchy;
                bool ready = visibleUI && pqs != null &&
                    pqs.isStarted && pqs.isAlive && pqs.isActive && pqs.enabled &&
                    !pqs.isBuildingMaps && pqs.gameObject.activeInHierarchy && target != null;
                if (!ready)
                { readySince = -1f; readyPqs = null; readyTarget = null; return; }

                if (readySince < 0f || readyPqs != pqs || readyTarget != target)
                { readySince = elapsed; readyPqs = pqs; readyTarget = target; return; }
                if (elapsed - readySince < StableSeconds) return;

                // Latch and unsubscribe BEFORE invoking terrain lifecycle callbacks.
                attempted = true;
                armed = false;
                Unsubscribe();
                Debug.Log(Prefix + "attempt=1 elapsed=" + Number(elapsed) + " save=" + Clean(save) +
                    " before=" + State(pqs));
                pqs.RebuildSphere();
                Debug.Log(Prefix + "completed=1 meaning=RebuildSphereReturned after=" + State(pqs) +
                    " visualRecovery=unverified");
                enabled = false;
            }
            catch (Exception ex)
            {
                Debug.LogWarning(Prefix + "exception attempted=" + attempted + " type=" + ex.GetType().Name +
                    " message=" + Clean(ex.Message) + "; no retry");
                Stop(null);
            }
        }

        static string Number(double n) { return n.ToString("G9", CultureInfo.InvariantCulture); }
        static string Clean(string s) { return (s ?? "null").Replace('\n', ' ').Replace('\r', ' '); }
        static string State(PQS pqs)
        {
            if (pqs == null) return "PQS=null";
            Transform t = pqs.target;
            return "PQS#" + pqs.GetInstanceID() + " started=" + pqs.isStarted + " alive=" + pqs.isAlive +
                " active=" + pqs.isActive + " minLevel=" + pqs.minLevel + " maxLevel=" + pqs.maxLevel +
                " roots=" + (pqs.quads == null ? 0 : pqs.quads.Length) + " target=" +
                (t == null ? "null" : Clean(t.name) + "#" + t.GetInstanceID()) +
                " targetAltitude=" + Number(pqs.targetAltitude);
        }
        void Unsubscribe()
        {
            if (!subscribed) return;
            GameEvents.onGameSceneLoadRequested.Remove(OnSceneRequested);
            subscribed = false;
        }
        void Stop(string reason)
        {
            if (reason != null) Debug.Log(Prefix + reason);
            armed = false;
            Unsubscribe();
            enabled = false;
        }
        void OnDisable() { armed = false; Unsubscribe(); }
        void OnDestroy() { armed = false; Unsubscribe(); }
    }
}
