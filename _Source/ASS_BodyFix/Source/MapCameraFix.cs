using System;
using System.Globalization;
using UnityEngine;

namespace ASSBodyFix
{
    // Keep this policy independent of Unity/KSP objects so the limits can be
    // checked without starting the game. Distances here use scaled-space units.
    public static class SmallBodyCameraPolicy
    {
        public const double RadiusLimitMeters = 1500.0;
        public const double MinimumNearPlane = 0.000001;

        public static bool TryGetNearPlane(double radiusMeters, double distanceScaled,
            double inverseScaleFactor, double originalNearPlane, out double nearPlane)
        {
            nearPlane = originalNearPlane;
            if (!IsPositiveFinite(radiusMeters) || radiusMeters >= RadiusLimitMeters
                || !IsPositiveFinite(distanceScaled) || !IsPositiveFinite(inverseScaleFactor)
                || !IsPositiveFinite(originalNearPlane))
                return false;

            double radiusScaled = radiusMeters * inverseScaleFactor;
            if (!IsPositiveFinite(radiusScaled)) return false;

            // Once zoomed out there is no benefit in sacrificing depth precision.
            double closeDistance = Math.Max(radiusScaled * 10.0, originalNearPlane * 4.0);
            if (distanceScaled > closeDistance) return false;

            // At the default 1:6000 scale this is 5.6126 m for Dimorphos.
            // Never increase an already smaller near plane supplied by another mod.
            nearPlane = Math.Min(originalNearPlane,
                Math.Max(MinimumNearPlane, radiusScaled * 0.1));
            return nearPlane < originalNearPlane;
        }

        private static bool IsPositiveFinite(double value)
        {
            return value > 0.0 && !double.IsNaN(value) && !double.IsInfinity(value);
        }
    }

    // KSP creates this independently from the UI patch loader. The scaled-space
    // camera serves map/tracking view and distant meshes in ordinary flight.
    // Local flight/PQS cameras, bodies, orbits, far planes and zoom limits are
    // deliberately left unchanged.
    [KSPAddon(KSPAddon.Startup.MainMenu, true)]
    public sealed class MapCameraFix : MonoBehaviour
    {
        private static MapCameraFix instance;
        private bool subscribed;
        private bool sceneChanging;
        private Camera patchedCamera;
        private string patchedViewMode;
        private bool reportedInactiveScaledRenderer;
        private float originalNearPlane;
        private float lastWrittenNearPlane;

        public void Awake()
        {
            if (instance != null && instance != this)
            {
                enabled = false;
                Destroy(this);
                return;
            }
            instance = this;
            DontDestroyOnLoad(gameObject);
        }

        public void OnEnable()
        {
            if (instance != this || subscribed) return;
            Camera.onPreCull += BeforeCameraCull;
            GameEvents.onGameSceneLoadRequested.Add(OnSceneChangeRequested);
            GameEvents.onLevelWasLoaded.Add(OnLevelLoaded);
            subscribed = true;
        }

        public void Update()
        {
            if (patchedCamera == null) return;
            try
            {
                Camera camera;
                string viewMode;
                // Body searches happen only at the relevant camera's pre-cull.
                // Update also releases our state when no camera renders at all.
                if (!TryGetActiveCamera(out camera, out viewMode)
                    || camera != patchedCamera || viewMode != patchedViewMode)
                    Restore("view changed");
            }
            catch (Exception exception)
            {
                DisableAfterError(exception);
            }
        }

        private void BeforeCameraCull(Camera renderingCamera)
        {
            // Unity invokes onPreCull before visibility testing. Keep this value
            // through post-processing rather than reverting in onPostRender:
            // image effects must see the same near plane as the rendered depth.
            // https://docs.unity3d.com/2019.4/Documentation/Manual/ExecutionOrder.html
            try
            {
                Camera camera;
                string viewMode;
                if (!TryGetActiveCamera(out camera, out viewMode))
                {
                    Restore("scaled view inactive");
                    return;
                }
                // Do not search bodies for UI, galaxy, reflection or local flight
                // cameras. There can be many such callbacks in a single frame.
                if (renderingCamera != camera) return;

                if (patchedCamera != null
                    && (patchedCamera != camera || patchedViewMode != viewMode))
                    Restore("camera mode changed");

                float liveNear = camera.nearClipPlane;
                bool alreadyPatched = patchedCamera == camera;
                if (!alreadyPatched || liveNear != lastWrittenNearPlane)
                {
                    // Respect a newer external setting as the restoration baseline.
                    originalNearPlane = liveNear;
                }

                CelestialBody body;
                double distance;
                double inverseScale;
                double desired;
                int candidateCount;
                int nearbyCount;
                if (!TryFindSmallBody(camera, originalNearPlane, out body, out distance,
                    out inverseScale, out desired, out candidateCount, out nearbyCount))
                {
                    Restore("no nearby rendered small body");
                    if (viewMode == "FlightScaled" && nearbyCount > 0
                        && !reportedInactiveScaledRenderer)
                    {
                        reportedInactiveScaledRenderer = true;
                        Debug.Log("[ASS_BodyFix] FlightScaled: nearby small bodies have no active "
                            + "scaled renderer in this camera. Local flight/PQS cameras are unchanged; "
                            + "this adjustment does not diagnose holes in local terrain meshes.");
                    }
                    return;
                }

                float requestedNear = (float)desired;
                if (!alreadyPatched)
                {
                    patchedCamera = camera;
                    patchedViewMode = viewMode;
                }
                // The most restrictive nearby body may change without a focus
                // change. Keep the same restoration baseline and avoid log churn.
                camera.nearClipPlane = requestedNear;
                // Read it back in case Unity clamps a value on a particular platform.
                lastWrittenNearPlane = camera.nearClipPlane;

                if (!alreadyPatched)
                {
                    Debug.Log(string.Format(CultureInfo.InvariantCulture,
                        "[ASS_BodyFix] Small-body scaled clipping: body={0}, radius={1:G9} m, "
                        + "cameraDistance={2:G9} m, scaledNear={3:G9}->{4:G9} "
                        + "({5:G9}->{6:G9} m), scaleFactor={7:G9}, view={8}, "
                        + "camera={9}, renderedCandidates={10}.",
                        body.name, body.Radius, distance / inverseScale,
                        originalNearPlane, lastWrittenNearPlane,
                        originalNearPlane / inverseScale, lastWrittenNearPlane / inverseScale,
                        1.0 / inverseScale, viewMode, camera.name, candidateCount));
                }
            }
            catch (Exception exception)
            {
                DisableAfterError(exception);
            }
        }

        private bool TryGetActiveCamera(out Camera camera, out string viewMode)
        {
            camera = null;
            viewMode = null;
            if (sceneChanging) return false;
            if (HighLogic.LoadedScene == GameScenes.TRACKSTATION
                || (HighLogic.LoadedSceneIsFlight && MapView.MapIsEnabled))
            {
                if (PlanetariumCamera.fetch == null) return false;
                camera = PlanetariumCamera.Camera;
                viewMode = HighLogic.LoadedScene == GameScenes.TRACKSTATION
                    ? "TrackingStation" : "FlightMap";
            }
            else if (HighLogic.LoadedSceneIsFlight)
            {
                ScaledCamera scaled = ScaledCamera.Instance;
                if (scaled == null || !scaled.isActiveAndEnabled) return false;
                camera = scaled.cam;
                viewMode = "FlightScaled";
            }
            else
                return false;

            return camera != null && camera.isActiveAndEnabled;
        }

        private static bool TryFindSmallBody(Camera camera, double baselineNear,
            out CelestialBody selectedBody, out double selectedDistance,
            out double inverseScale, out double selectedNear, out int candidateCount,
            out int nearbyCount)
        {
            selectedBody = null;
            selectedDistance = 0.0;
            inverseScale = ScaledSpace.InverseScaleFactor;
            selectedNear = baselineNear;
            candidateCount = 0;
            nearbyCount = 0;
            var bodies = FlightGlobals.Bodies;
            if (bodies == null) return false;

            // Sample the actual, already smoothed transform positions, rather than
            // PlanetariumCamera.Distance, which is the requested zoom distance.
            Vector3 cameraPosition = camera.transform.position;
            for (int i = 0; i < bodies.Count; i++)
            {
                CelestialBody body = bodies[i];
                if (body == null || !(body.Radius > 0.0)
                    || body.Radius >= SmallBodyCameraPolicy.RadiusLimitMeters
                    || body.scaledBody == null)
                    continue;

                Vector3 bodyPosition = body.scaledBody.transform.position;
                double dx = (double)cameraPosition.x - bodyPosition.x;
                double dy = (double)cameraPosition.y - bodyPosition.y;
                double dz = (double)cameraPosition.z - bodyPosition.z;
                double distance = Math.Sqrt(dx * dx + dy * dy + dz * dz);
                double desired;
                if (!SmallBodyCameraPolicy.TryGetNearPlane(body.Radius, distance,
                    inverseScale, baselineNear, out desired))
                    continue;
                nearbyCount++;

                // ScaledSpaceFader explicitly disables this renderer while local
                // PQS terrain takes over. Do not change a local flight camera to
                // compensate. Renderer.isVisible is intentionally not consulted:
                // a mesh cut off by the old near plane may report false there.
                if (!body.scaledBody.activeInHierarchy) continue;
                Renderer renderer = body.scaledBody.GetComponent<Renderer>();
                if (renderer == null || !renderer.enabled
                    || !renderer.gameObject.activeInHierarchy
                    || (camera.cullingMask & (1 << renderer.gameObject.layer)) == 0)
                    continue;

                candidateCount++;
                // Select the smallest required plane across the nearby rendered
                // bodies, including moons next to a focused body or EVA/vessel.
                // Equal values keep body-list order, preventing selection jitter.
                if (selectedBody == null || desired < selectedNear)
                {
                    selectedBody = body;
                    selectedDistance = distance;
                    selectedNear = desired;
                }
            }
            return selectedBody != null;
        }

        private void Restore(string reason)
        {
            Camera camera = patchedCamera;
            string viewMode = patchedViewMode;
            patchedCamera = null;
            patchedViewMode = null;
            if (camera == null) return;

            // Exact comparison is intentional: the value was read back after our
            // last write. Do not overwrite even a small subsequent external change.
            if (camera.nearClipPlane == lastWrittenNearPlane)
            {
                camera.nearClipPlane = originalNearPlane;
                Debug.Log(string.Format(CultureInfo.InvariantCulture,
                    "[ASS_BodyFix] Restored scaled-camera near plane to {0:G9} (view={1}, {2}).",
                    originalNearPlane, viewMode, reason));
            }
            else
            {
                Debug.Log("[ASS_BodyFix] Released scaled-camera clipping adjustment; "
                    + "preserved a newer external near-plane value (" + reason + ").");
            }
        }

        private void OnSceneChangeRequested(GameScenes scene)
        {
            sceneChanging = true;
            reportedInactiveScaledRenderer = false;
            Restore("scene change");
        }

        private void OnLevelLoaded(GameScenes scene)
        {
            sceneChanging = false;
            reportedInactiveScaledRenderer = false;
        }

        private void DisableAfterError(Exception exception)
        {
            Debug.LogError("[ASS_BodyFix] Disabled the map-camera fix after an error: " + exception);
            enabled = false; // OnDisable also restores and unregisters the callbacks.
        }

        private void Cleanup()
        {
            if (subscribed)
            {
                Camera.onPreCull -= BeforeCameraCull;
                GameEvents.onGameSceneLoadRequested.Remove(OnSceneChangeRequested);
                GameEvents.onLevelWasLoaded.Remove(OnLevelLoaded);
                subscribed = false;
            }
            sceneChanging = false;
            Restore("addon disabled");
        }

        public void OnDisable()
        {
            Cleanup();
        }

        public void OnDestroy()
        {
            Cleanup();
            if (instance == this) instance = null;
        }
    }
}
