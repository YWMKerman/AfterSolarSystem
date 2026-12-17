using System;
using HarmonyLib;
using UnityEngine;

namespace ASSBodyFix
{
    // Metres, metres per second and real seconds. No saved state or changes to the SOI.
    internal static class SmallBodyEvaWarpPolicy
    {
        internal const double MaxPackedSeconds = 600;
        internal const double MaxResumeSeconds = 1.5;
        internal const double MaxSeparation = 3000;

        internal static bool InSystem(string name)
        {
            return name == "_Dimorphos" || name == "_Didymos";
        }

        internal static bool AllowCapture(bool highWarp, double rate, double maxPhysicsRate,
            double clearance, double anchorError, double surfaceSpeed)
        {
            return highWarp && rate > maxPhysicsRate && maxPhysicsRate >= 1 && rate < double.PositiveInfinity
                && clearance >= -0.5 && clearance <= 1.5 && anchorError >= 0 && anchorError <= 1
                && surfaceSpeed >= 0 && surfaceSpeed <= 0.15;
        }

        internal static bool AllowCorrection(double packedSeconds, double elapsedUT,
            double resumeSeconds, double coordinateError, double speed, double drift)
        {
            // A stale location or an ordinary small ground correction is never a reason to move an EVA.
            return packedSeconds >= 0 && packedSeconds <= MaxPackedSeconds
                && elapsedUT > 0 && elapsedUT < double.PositiveInfinity
                && resumeSeconds >= 0 && resumeSeconds <= MaxResumeSeconds
                && coordinateError >= 0 && coordinateError <= 1
                // A bad pose can introduce an apparent velocity. For a large jump the
                // observed frame residual was ~0.36 m/s. Still require idle on both sides.
                && speed >= 0 && speed <= (drift >= 50 ? 1.0 : 0.15)
                && drift >= 10 && drift <= MaxSeparation;
        }
    }

    [KSPAddon(KSPAddon.Startup.Flight, false)]
    public sealed class SmallBodyEvaWarpGuard : MonoBehaviour
    {
        private const string Owner = "AfterSolarSystem.ASS_BodyFix.SmallBodyEvaWarp";
        private const string Log = "[ASS_BodyFix] EVA warp guard ";
        private static SmallBodyEvaWarpGuard active;
        private static bool installed;
        private Snapshot saved;

        private sealed class Snapshot
        {
            internal Vessel Vessel;
            internal Part Part;
            internal CelestialBody Body;
            internal OrbitDriver Driver;
            internal double Lat, Lon, Alt, CaptureUT;
            internal float Start, Resume;
            internal bool Armed;
        }

        public void Awake()
        {
            if (!installed)
            {
                Harmony harmony = null;
                try
                {
                    var method = AccessTools.DeclaredMethod(typeof(OrbitDriver), nameof(OrbitDriver.UpdateOrbit),
                        new[] { typeof(bool) });
                    if (method == null || method.IsStatic || method.ReturnType != typeof(void))
                        throw new InvalidOperationException("Unsupported OrbitDriver.UpdateOrbit signature.");
                    harmony = new Harmony(Owner);
                    harmony.Patch(method, prefix: new HarmonyMethod(typeof(SmallBodyEvaWarpGuard), nameof(BeforeOrbit)));
                    installed = true;
                    Debug.Log(Log + "enabled for grounded single-part EVA on _Dimorphos and _Didymos.");
                }
                catch (Exception ex)
                {
                    if (harmony != null) harmony.UnpatchAll(Owner);
                    Debug.LogError(Log + "not installed. " + ex);
                    return;
                }
            }
            active = this;
            GameEvents.onVesselGoOnRails.Add(Pack);
            GameEvents.onVesselGoOffRails.Add(Unpack);
            GameEvents.onVesselChange.Add(Changed);
            GameEvents.onVesselSituationChange.Add(SituationChanged);
            GameEvents.onVesselDestroy.Add(Lost);
            GameEvents.onVesselUnloaded.Add(Lost);
            GameEvents.onGameSceneLoadRequested.Add(Leaving);
        }

        public void OnDestroy()
        {
            saved = null;
            if (ReferenceEquals(active, this)) active = null;
            GameEvents.onVesselGoOnRails.Remove(Pack);
            GameEvents.onVesselGoOffRails.Remove(Unpack);
            GameEvents.onVesselChange.Remove(Changed);
            GameEvents.onVesselSituationChange.Remove(SituationChanged);
            GameEvents.onVesselDestroy.Remove(Lost);
            GameEvents.onVesselUnloaded.Remove(Lost);
            GameEvents.onGameSceneLoadRequested.Remove(Leaving);
        }

        private void Changed(Vessel v) { saved = null; }
        private void SituationChanged(GameEvents.HostedFromToAction<Vessel, Vessel.Situations> change)
        {
            if (change.to != Vessel.Situations.LANDED) Lost(change.host);
        }
        private void Leaving(GameScenes scene) { saved = null; }
        private void Lost(Vessel v) { if (saved != null && ReferenceEquals(saved.Vessel, v)) saved = null; }

        private static bool Standing(Vessel v)
        {
            if (!HighLogic.LoadedSceneIsFlight || !FlightGlobals.ready || FlightGlobals.overrideOrbit
                || FlightGlobals.warpDriveActive || !FlightGlobals.RefFrameIsRotating
                || v == null || v != FlightGlobals.ActiveVessel || !v.loaded || !v.isEVA
                || !v.Landed || v.Splashed || v.situation != Vessel.Situations.LANDED
                || v.easingInToSurface || v.vesselSpawning || v.state == Vessel.State.DEAD
                || v.Parts.Count != 1 || v.rootPart == null || v.rootPart.rb == null
                || v.rootPart.partTransform == null || v.vesselTransform == null || v.precalc == null
                || v.orbitDriver == null || v.mainBody == null || v.mainBody != FlightGlobals.currentMainBody
                || !SmallBodyEvaWarpPolicy.InSystem(v.mainBody.bodyName)) return false;
            var eva = v.evaController;
            return eva != null && eva.fsm != null && eva.fsm.CurrentState != null
                && (eva.fsm.CurrentState == eva.st_idle_gr || eva.fsm.CurrentState == eva.st_idle_b_gr)
                && !eva.isRagdoll && !eva.OnALadder && !eva.IsChuteState
                && !eva.JetpackDeployed && !eva.JetpackIsThrusting;
        }

        private void Pack(Vessel v)
        {
            if (v != FlightGlobals.ActiveVessel) return;
            saved = null;
            try
            {
                // KSP fires onVesselGoOnRails before setting packed. Mirror OrbitPhysicsManager.LateUpdate.
                if (v == null || v.packed || !Standing(v)) return;
                var anchor = v.mainBody.GetWorldSurfacePosition(v.latitude, v.longitude, v.altitude);
                if (!SmallBodyEvaWarpPolicy.AllowCapture(TimeWarp.WarpMode == TimeWarp.Modes.HIGH,
                    TimeWarp.CurrentRate, TimeWarp.MaxPhysicsRate, v.heightFromTerrain,
                    (anchor - (Vector3d)v.vesselTransform.position).magnitude, v.srfSpeed)) return;
                Debug.Log(Log + "captured " + v.vesselName + " on " + v.mainBody.bodyName + ".");
                saved = new Snapshot {
                    Vessel = v, Part = v.rootPart, Body = v.mainBody, Driver = v.orbitDriver,
                    Lat = v.latitude, Lon = v.longitude, Alt = v.altitude,
                    Start = Time.realtimeSinceStartup, CaptureUT = Planetarium.GetUniversalTime()
                };
            }
            catch (Exception ex) { Fail(ex); }
        }

        private void Unpack(Vessel v)
        {
            var s = saved;
            if (s == null || !ReferenceEquals(s.Vessel, v)) return;
            saved = null;
            // Other subscribers can still run CheckGroundCollision. Defer to the first physics orbit update.
            if (s.Armed || v == null || v.packed || v != FlightGlobals.ActiveVessel) return;
            s.Resume = Time.realtimeSinceStartup;
            s.Armed = true;
            saved = s;
        }

        public void Update()
        {
            var s = saved;
            if (s == null) return;
            if (s.Vessel == null || s.Vessel != FlightGlobals.ActiveVessel || FlightGlobals.overrideOrbit
                || FlightGlobals.warpDriveActive || s.Vessel.easingInToSurface || !s.Vessel.Landed
                || s.Vessel.orbitDriver != s.Driver || s.Driver == null || s.Driver.orbit == null
                || s.Vessel.mainBody != s.Body || s.Vessel.rootPart != s.Part
                || Time.realtimeSinceStartup - s.Start > SmallBodyEvaWarpPolicy.MaxPackedSeconds
                // Render frames and physics ticks need not coincide at high display refresh rates.
                || (s.Armed && Time.realtimeSinceStartup - s.Resume > SmallBodyEvaWarpPolicy.MaxResumeSeconds))
                saved = null;
        }

        private static void BeforeOrbit(OrbitDriver __instance)
        {
            var owner = active;
            if (ReferenceEquals(owner, null)) return;
            var s = owner.saved;
            if (s == null || !s.Armed || !ReferenceEquals(s.Driver, __instance)) return;
            owner.saved = null; // Consume even on rejection, exceptions or re-entry.
            try { RestoreIfDisplaced(s); }
            catch (Exception ex) { owner.Fail(ex); }
        }

        private void Fail(Exception ex)
        {
            saved = null;
            Debug.LogWarning(Log + "aborted. " + ex);
        }

        private static void RestoreIfDisplaced(Snapshot s)
        {
            Vessel v = s.Vessel;
            if (v == null) return;
            if (!Standing(v) || v.packed || v.rootPart != s.Part || v.mainBody != s.Body
                || v.orbitDriver != s.Driver || !s.Driver.Ready || s.Driver.vessel != v
                || s.Driver.updateMode != OrbitDriver.UpdateMode.TRACK_Phys || s.Part.rb.isKinematic
                || TimeWarp.CurrentRate > TimeWarp.MaxPhysicsRate || TimeWarp.WarpMode != TimeWarp.Modes.HIGH)
            {
                Debug.Log(Log + "skipped after unpack, EVA or physics state changed.");
                return;
            }
            // Reproject in the live body frame. Never retain a Unity world point over time warp.
            var anchor = s.Body.GetWorldSurfacePosition(s.Lat, s.Lon, s.Alt);
            var reported = s.Body.GetWorldSurfacePosition(v.latitude, v.longitude, v.altitude);
            var rb = s.Part.rb;
            double drift = (v.CoMD - anchor).magnitude;
            double resumeSpeed = rb.velocity.magnitude;
            if (!SmallBodyEvaWarpPolicy.AllowCorrection(s.Resume - s.Start,
                Planetarium.GetUniversalTime() - s.CaptureUT,
                Time.realtimeSinceStartup - s.Resume, (reported - anchor).magnitude,
                resumeSpeed, drift) || FlightGlobals.getMainBody(anchor) != s.Body)
            {
                Debug.Log(string.Format(System.Globalization.CultureInfo.InvariantCulture,
                    "{0}unchanged on {1}, CoM error {2:F3} m, coordinates changed by {3:F3} m, local speed {4:F3} m/s.",
                    Log, s.Body.bodyName, drift, (reported - anchor).magnitude, resumeSpeed));
                return;
            }

            // If only the cached CoM is wrong, keep the actual ground contact untouched.
            double poseError = (anchor - (Vector3d)v.vesselTransform.position).magnitude;
            if (!(poseError <= SmallBodyEvaWarpPolicy.MaxSeparation)) return;
            double partError = (anchor - (Vector3d)s.Part.partTransform.position).magnitude;
            if (!(partError <= SmallBodyEvaWarpPolicy.MaxSeparation)) return;
            if (poseError >= 10 || partError >= 10)
                v.SetPosition(anchor, true); // Match KSP's packed positioning using the part's original offset.
            // An unpacked single EVA can have a stale physics pose even when its Transform is correct.
            // Mirror stock Part.ResumeVelocity's landed branch only for this one stationary rigidbody.
            rb.position = s.Part.partTransform.position;
            rb.velocity = Vector3.zero;
            Physics.SyncTransforms();
            v.precalc.CalculatePhysicsStats();
            double residual = (v.CoMD - anchor).magnitude;
            string result = string.Format(System.Globalization.CultureInfo.InvariantCulture,
                "{0} on {1}, CoM error {2:F3} m, pose error {3:F3} m, residual {4:F3} m, initial local speed {5:F3} m/s.",
                v.vesselName, s.Body.bodyName, drift, poseError, residual, resumeSpeed);
            if (residual <= 2) Debug.Log(Log + "restored " + result);
            else Debug.LogWarning(Log + "could not verify " + result);
        }
    }
}
