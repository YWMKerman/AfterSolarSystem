using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace ASSBodyFix
{
    // Visual mesh only: never changes CelestialBody.Radius, PQS, colliders,
    // atmosphere, gravity, resource maps or Principia state.
    [KSPAddon(KSPAddon.Startup.MainMenu, true)]
    public sealed class ScaledEllipsoidLoader : MonoBehaviour
    {
        private static ScaledEllipsoidLoader instance;
        private Dictionary<string, EllipsoidSettings> settings;
        private readonly Dictionary<string, Applied> applied = new Dictionary<string, Applied>(StringComparer.Ordinal);
        private readonly HashSet<string> warned = new HashSet<string>(StringComparer.Ordinal);
        private Coroutine pending;
        private bool subscribed;

        private sealed class Applied
        {
            internal CelestialBody Body;
            internal MeshFilter Filter;
            internal Mesh Original, Owned;
            internal Vector3 Scale;
            internal double ScaleFactor;
        }

        public void Awake()
        {
            if (instance != null && instance != this) { Destroy(this); return; }
            instance = this;
            DontDestroyOnLoad(gameObject);
            try
            {
                settings = EllipsoidSettings.Read(GameDatabase.Instance == null ? null : GameDatabase.Instance.GetConfigNodes("Kopernicus"));
                if (settings.Count == 0) return;
                GameEvents.onLevelWasLoaded.Add(OnSceneLoaded);
                subscribed = true;
                Schedule();
            }
            catch (Exception exception)
            {
                Debug.LogError("[ASS_BodyFix] Visual ellipsoid configuration rejected; meshes unchanged. " + exception);
            }
        }

        private void OnSceneLoaded(GameScenes scene) { Schedule(); }

        private void Schedule()
        {
            if (settings == null || settings.Count == 0) return;
            if (pending != null) StopCoroutine(pending);
            pending = StartCoroutine(ApplyAfterScene());
        }

        private IEnumerator ApplyAfterScene()
        {
            // Fast bounded startup checks, then a cheap five-second identity
            // guard for delayed loading/replacement in heavily modded games.
            // An unchanged source/transform returns before touching mesh data.
            int attempt = 0;
            while (true)
            {
                if (attempt > 0) yield return new WaitForSecondsRealtime(attempt < 8 ? 0.5f : 5f);
                else yield return null;
                foreach (EllipsoidSettings config in settings.Values)
                {
                    try { Apply(config); }
                    catch (Exception exception)
                    {
                        if (warned.Add(config.Name)) Debug.LogWarning("[ASS_BodyFix] Visual ellipsoid skipped for " + config.Name + ": " + exception);
                    }
                }
                if (attempt < 8) attempt++;
            }
        }

        private void Apply(EllipsoidSettings config)
        {
            // Its getter returns 1 when Instance is absent; that fallback is
            // unsuitable for converting real metre axes into scaled space.
            if (ScaledSpace.Instance == null) return;
            CelestialBody body = null;
            if (FlightGlobals.Bodies != null)
                foreach (CelestialBody candidate in FlightGlobals.Bodies)
                    if (candidate != null && candidate.bodyName == config.Name) { body = candidate; break; }
            if (body == null || body.scaledBody == null) return;
            MeshFilter filter = body.scaledBody.GetComponent<MeshFilter>();
            if (filter == null || filter.sharedMesh == null) return;
            Vector3 scale = MeasuredScale(filter.transform);
            double scaleFactor = ScaledSpace.ScaleFactor;
            Applied old;
            applied.TryGetValue(config.Name, out old);
            if (old != null && old.Body == body && old.Filter == filter && filter.sharedMesh == old.Owned
                && old.Scale == scale && old.ScaleFactor == scaleFactor) return;

            Mesh source = old != null && filter.sharedMesh == old.Owned ? old.Original : filter.sharedMesh;
            Mesh owned = BuildMesh(source, config, scaleFactor, scale);
            // Build and validate first; failure leaves the previous mesh intact.
            if (old != null) Release(old);
            filter.sharedMesh = owned;
            applied[config.Name] = new Applied { Body = body, Filter = filter, Original = source,
                Owned = owned, Scale = scale, ScaleFactor = scaleFactor };
            Debug.Log(String.Format(CultureInfo.InvariantCulture,
                "[ASS_BodyFix] Visual ellipsoid {0}: equatorial={1:G12} m, polar={2:G12} m; " +
                "base radius={3:G12} m unchanged; vertices={4}, metres/scaled unit={5:G12}.",
                config.Name, config.Equatorial, config.Polar, body.Radius, owned.vertexCount, scaleFactor));
        }

        private static Vector3 MeasuredScale(Transform transform)
        {
            Matrix4x4 matrix = transform.localToWorldMatrix;
            Vector3 x = matrix.MultiplyVector(Vector3.right), y = matrix.MultiplyVector(Vector3.up), z = matrix.MultiplyVector(Vector3.forward);
            var scale = new Vector3(x.magnitude, y.magnitude, z.magnitude);
            if (scale.x <= 0f || scale.y <= 0f || scale.z <= 0f ||
                Math.Abs(Vector3.Dot(x.normalized, y.normalized)) > 0.0001f ||
                Math.Abs(Vector3.Dot(x.normalized, z.normalized)) > 0.0001f ||
                Math.Abs(Vector3.Dot(y.normalized, z.normalized)) > 0.0001f ||
                Vector3.Dot(Vector3.Cross(x, y), z) <= 0f)
                throw new InvalidOperationException("Scaled body has zero scale, shear or reflected axes.");
            return scale;
        }

        private static Mesh BuildMesh(Mesh source, EllipsoidSettings config, double scaleFactor, Vector3 scale)
        {
            Vector3[] input = source.vertices;
            Vector2[] uv = source.uv;
            if (uv == null || uv.Length != input.Length) throw new InvalidOperationException("Scaled mesh has no complete UV map.");
            // Cached meshes can retain stale Bounds. Measure the actual vertex
            // envelope instead of trusting metadata from a former cache build.
            Vector3 minimum = new Vector3(Single.PositiveInfinity, Single.PositiveInfinity, Single.PositiveInfinity);
            Vector3 maximum = new Vector3(Single.NegativeInfinity, Single.NegativeInfinity, Single.NegativeInfinity);
            var points = new EllipsoidGeometry.V3[input.Length];
            for (int i = 0; i < input.Length; i++)
            {
                points[i] = new EllipsoidGeometry.V3(input[i].x, input[i].y, input[i].z);
                minimum = Vector3.Min(minimum, input[i]); maximum = Vector3.Max(maximum, input[i]);
            }
            Vector3 extent = (maximum - minimum) * 0.5f;
            Vector3 centre = (maximum + minimum) * 0.5f;
            if (centre.magnitude > Math.Max(extent.x, Math.Max(extent.y, extent.z)) * 0.001f)
                throw new InvalidOperationException("Scaled source mesh is not centred on its body.");
            EllipsoidGeometry.V3 axes = EllipsoidGeometry.LocalAxes(config.Equatorial, config.Polar, scaleFactor,
                new EllipsoidGeometry.V3(scale.x, scale.y, scale.z));
            EllipsoidGeometry.V3[] positions, normals;
            EllipsoidGeometry.Rebuild(points, new EllipsoidGeometry.V3(extent.x, extent.y, extent.z), axes, out positions, out normals);
            Vector3[] vertices = new Vector3[input.Length], newNormals = new Vector3[input.Length];
            for (int i = 0; i < input.Length; i++)
            {
                vertices[i] = ToVector(positions[i]); newNormals[i] = ToVector(normals[i]);
            }
            Mesh result = Instantiate(source);
            try
            {
                result.name = "ASS_Ellipsoid_" + config.Name;
                result.vertices = vertices;
                result.normals = newNormals;
                result.RecalculateTangents();
                result.RecalculateBounds();
                return result;
            }
            catch { Destroy(result); throw; }
        }

        private static Vector3 ToVector(EllipsoidGeometry.V3 p)
        {
            if (!EllipsoidGeometry.Finite(p.X) || !EllipsoidGeometry.Finite(p.Y) || !EllipsoidGeometry.Finite(p.Z)
                || Math.Abs(p.X) > Single.MaxValue || Math.Abs(p.Y) > Single.MaxValue || Math.Abs(p.Z) > Single.MaxValue)
                throw new InvalidOperationException("Ellipsoid coordinates exceed Unity float range.");
            return new Vector3((float)p.X, (float)p.Y, (float)p.Z);
        }

        private static void Release(Applied item)
        {
            if (item.Filter != null && item.Filter.sharedMesh == item.Owned) item.Filter.sharedMesh = item.Original;
            if (item.Owned != null) Destroy(item.Owned);
        }

        public void OnDestroy()
        {
            if (instance != this) return;
            if (subscribed) GameEvents.onLevelWasLoaded.Remove(OnSceneLoaded);
            if (pending != null) StopCoroutine(pending);
            foreach (Applied item in applied.Values) Release(item);
            applied.Clear();
            instance = null;
        }
    }
}
