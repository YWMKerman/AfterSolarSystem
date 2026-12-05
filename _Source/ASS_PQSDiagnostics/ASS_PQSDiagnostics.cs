using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Text;
using UnityEngine;

[assembly: AssemblyTitle("ASS_PQSDiagnostics")]
[assembly: AssemblyVersion("1.1.0.0")]

namespace AfterSolarSystem.Diagnostics
{
    // Observation only. No terrain methods, map accessors, Harmony or setters.
    [KSPAddon(KSPAddon.Startup.EveryScene, false)]
    public sealed class PQSDiagnostics : MonoBehaviour
    {
        const string Prefix = "[ASS_PQSDiagnostics] ";
        const int MaxBodies = 256, MaxQuads = 8192, MaxTransforms = 512;
        const int MaxMods = 128, MaxModLines = 32, MaxSnapshots = 7;
        static readonly float[] Deadlines = { 1f, 5f, 15f, 30f, 60f, 120f };
        static readonly Dictionary<Type, Dictionary<string, FieldInfo>> Fields = new Dictionary<Type, Dictionary<string, FieldInfo>>();
        float started, lastSnapshot = -100f;
        int deadline, snapshots, showUICount;
        bool subscribed, pendingUI, failed;

        void Awake()
        {
            if (HighLogic.LoadedScene != GameScenes.SPACECENTER && HighLogic.LoadedScene != GameScenes.FLIGHT)
            { Destroy(this); return; }
            started = Time.realtimeSinceStartup;
            GameEvents.onShowUI.Add(OnShowUI);
            subscribed = true;
            Debug.Log(Prefix + "armed version=1.1 scene=" + HighLogic.LoadedScene + " checkpoints=1,5,15,30,60,120s; ShowUI<=1; scope=Mars,Titan; readOnly=true; detailedQuads<=4/body");
        }

        void OnShowUI()
        {
            if (showUICount < 1 && Time.realtimeSinceStartup - started <= 130f) pendingUI = true;
        }

        void Update()
        {
            if (!subscribed) return;
            float elapsed = Time.realtimeSinceStartup - started;
            if (snapshots >= MaxSnapshots) { Stop(); return; }
            string reason = null;
            // If a long scene frame crosses several deadlines, combine them rather than burst-log.
            while (deadline < Deadlines.Length && elapsed >= Deadlines[deadline])
            {
                reason = (reason == null ? "timer:" : reason + ",") + Deadlines[deadline].ToString(CultureInfo.InvariantCulture);
                ++deadline;
            }
            if (pendingUI && elapsed - lastSnapshot >= 2f && showUICount < 1)
            {
                pendingUI = false; ++showUICount;
                reason = (reason == null ? "" : reason + "+") + "ShowUI";
            }
            if (reason == null) { if (elapsed > 130f) Stop(); return; }
            lastSnapshot = elapsed; ++snapshots;
            try { Snapshot(reason, elapsed); }
            catch (Exception ex)
            {
                if (!failed) Debug.LogWarning(Prefix + "observation failed; terrain untouched: " + ex.GetType().Name + ": " + Clean(ex.Message));
                failed = true;
            }
        }

        void Stop()
        {
            if (subscribed) { GameEvents.onShowUI.Remove(OnShowUI); subscribed = false; }
            enabled = false;
        }
        void OnDestroy() { if (subscribed) GameEvents.onShowUI.Remove(OnShowUI); }

        static object Field(object obj, string name)
        {
            if (obj == null) return null;
            Type type = obj.GetType();
            Dictionary<string, FieldInfo> byName;
            if (!Fields.TryGetValue(type, out byName))
            {
                byName = new Dictionary<string, FieldInfo>(StringComparer.Ordinal);
                Fields[type] = byName;
            }
            FieldInfo field;
            if (!byName.TryGetValue(name, out field))
            {
                for (Type t = type; t != null && field == null; t = t.BaseType)
                    field = t.GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
                byName[name] = field;
            }
            return field == null ? null : field.GetValue(obj);
        }
        static string Clean(string s) { return (s ?? "null").Replace('\n', ' ').Replace('\r', ' ').Replace('|', '/'); }
        static string Value(object value)
        {
            if (value == null) return "n/a";
            if (value is Vector3) { Vector3 v = (Vector3)value; return Vec(v.x, v.y, v.z); }
            if (value is Vector3d) { Vector3d v = (Vector3d)value; return Vec(v.x, v.y, v.z); }
            if (value is Vector4) { Vector4 v = (Vector4)value; return Vec(v.x, v.y, v.z) + ",w=" + Number(v.w); }
            if (value is Quaternion) { Quaternion v = (Quaternion)value; return Vec(v.x, v.y, v.z) + ",w=" + Number(v.w); }
            IFormattable formattable = value as IFormattable;
            return Clean(formattable == null ? value.ToString() : formattable.ToString(null, CultureInfo.InvariantCulture));
        }
        static string Vec(double x, double y, double z)
        { return "(" + x.ToString("G9", CultureInfo.InvariantCulture) + "," + y.ToString("G9", CultureInfo.InvariantCulture) + "," + z.ToString("G9", CultureInfo.InvariantCulture) + ")"; }
        static bool Yes(object obj, string field) { object v = Field(obj, field); return v is bool && (bool)v; }
        static string Read(object obj, params string[] names)
        {
            StringBuilder s = new StringBuilder();
            foreach (string name in names) s.Append(' ').Append(name).Append('=').Append(Value(Field(obj, name)));
            return s.ToString();
        }
        static string PathOf(Transform t)
        {
            if (t == null) return "null";
            List<string> path = new List<string>();
            for (int i = 0; t != null && i < 24; ++i, t = t.parent) path.Add(Clean(t.name));
            path.Reverse(); return string.Join("/", path.ToArray());
        }
        static string Target(object value)
        {
            Transform t = value as Transform;
            return t == null ? "null" : PathOf(t) + "#" + t.GetInstanceID() + " world=" + Value(t.position);
        }

        static string TransformState(Transform t)
        {
            if (t == null) return "null";
            return PathOf(t) + "#" + t.GetInstanceID() + " world=" + Value(t.position) + " local=" + Value(t.localPosition) +
                " localScale=" + Value(t.localScale) + " lossyScale=" + Value(t.lossyScale) + " rotation=" + Value(t.rotation);
        }
        static object StaticField(Type type, string name)
        {
            FieldInfo field = type.GetField(name, BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
            return field == null ? null : field.GetValue(null);
        }
        static void Origin()
        {
            object origin = StaticField(typeof(FloatingOrigin), "fetch");
            Debug.Log(Prefix + "origin FlightGlobals.ready=" + Value(StaticField(typeof(FlightGlobals), "ready")) +
                " fetch=" + Id(origin as UnityEngine.Object) + Read(origin, "offset", "reverseoffset", "offsetNonKrakensbane", "terrainShaderOffset", "outOfFrameAdditional", "canEngageThisFrame", "SetOffsetThisFrame", "bypassAuto") +
                " shaderGlobal_floatingOriginOffset=" + Value(Shader.GetGlobalVector("_floatingOriginOffset")));
        }

        void Snapshot(string reason, float elapsed)
        {
            Debug.Log(Prefix + "snapshot=" + snapshots + " scene=" + HighLogic.LoadedScene + " save=" + Clean(HighLogic.SaveFolder) + " frame=" + Time.frameCount + " elapsed=" + elapsed.ToString("F3", CultureInfo.InvariantCulture) + " reason=" + reason);
            Origin();
            var bodies = FlightGlobals.Bodies;
            if (bodies == null) { Debug.Log(Prefix + "bodies unavailable"); return; }
            bool mars = false, titan = false;
            for (int i = 0; i < bodies.Count && i < MaxBodies; ++i)
            {
                CelestialBody body = bodies[i];
                if (body == null || (body.name != "Mars" && body.name != "Titan")) continue;
                if (body.name == "Mars") mars = true; else titan = true;
                ObserveBody(body);
            }
            if (!mars || !titan) Debug.Log(Prefix + "bodyLookup Mars=" + mars + " Titan=" + titan + " scanned=" + Math.Min(bodies.Count, MaxBodies) + " truncated=" + (bodies.Count > MaxBodies));
        }

        static void ObserveBody(CelestialBody body)
        {
            PQS pqs = body.pqsController;
            if (pqs == null) { Debug.Log(Prefix + body.name + " mainPQS=null"); return; }
            Debug.Log(Prefix + body.name + " mainPQS=" + PathOf(pqs.transform) + "#" + pqs.GetInstanceID() + " enabled=" + pqs.enabled + " activeInHierarchy=" + pqs.gameObject.activeInHierarchy +
                Read(pqs, "isStarted", "isAlive", "isActive", "isDisabled", "isThinking", "isSubdivisionEnabled", "cancelUpdate", "quadAllowBuild", "targetAltitude", "targetHeight", "targetDistance", "relativeTargetPosition", "radius", "radiusMin", "radiusMax", "minLevel", "maxLevel", "maxLevelAtCurrentTgtSpeed", "maxDetailDistance", "subdivisionThreshold", "quadCount", "angularTargetSpeed", "targetSpeed"));
            Debug.Log(Prefix + body.name + " target=" + Target(Field(pqs, "target")) + " secondaryTarget=" + Target(Field(pqs, "secondaryTarget")));
            Transform secondary = Field(pqs, "secondaryTarget") as Transform;
            Camera camera = secondary == null ? null : secondary.GetComponent<Camera>();
            if (camera != null) Debug.Log(Prefix + body.name + " targetCamera=" + Id(camera) + " near=" + Number(camera.nearClipPlane) + " far=" + Number(camera.farClipPlane) + " cullingMask=" + camera.cullingMask + " enabled=" + camera.enabled);
            Debug.Log(Prefix + body.name + " coordinates body=" + TransformState(body.transform) + " pqs=" + TransformState(pqs.transform) + Read(pqs, "precisePosition", "transformPosition", "transformRotation", "surfaceRelativeQuads", "isBuildingMaps", "isFakeBuild", "modCount", "modRequirements", "reqVertexMapCoods", "reqGnomonicCoords", "reqCustomNormals", "reqColorChannel", "reqBuildTangents", "reqSphereUV", "reqUVQuad", "useSharedMaterial"));
            GameObject storage = Field(pqs, "LocalSpacePQStorage") as GameObject;
            Debug.Log(Prefix + body.name + " quadStorage=" + TransformState(storage == null ? null : storage.transform));
            Quads(body, pqs);
            Mods(body.name, pqs);
        }

        // Enumerate the existing quad tree only. Never use PQS.ChildSpheres (lazy cache getter).
        static void Quads(CelestialBody body, PQS pqs)
        {
            Stack<object> stack = new Stack<object>();
            bool capped = PushArray(stack, Field(pqs, "quads"), 12);
            HashSet<object> seen = new HashSet<object>(ReferenceComparer.Instance);
            SortedDictionary<int, int> leaves = new SortedDictionary<int, int>();
            SortedDictionary<int, int> activeLeaves = new SortedDictionary<int, int>();
            int count = 0, meshes = 0, renderers = 0, colliders = 0, builtLeaves = 0;
            object[] nearest = new object[4];
            double[] distances = { double.PositiveInfinity, double.PositiveInfinity, double.PositiveInfinity, double.PositiveInfinity };
            Vector3d targetLocal;
            bool haveTarget = ToVector(Field(pqs, "relativeTargetPosition"), out targetLocal);
            while (stack.Count != 0 && count < MaxQuads)
            {
                object q = stack.Pop();
                if (q == null || !seen.Add(q)) continue;
                object owner = Field(q, "sphereRoot");
                if (owner != null && !ReferenceEquals(owner, pqs)) continue;
                ++count;
                bool subdivided = Yes(q, "isSubdivided");
                object level = Field(q, "subdivision");
                int lod = level is int ? (int)level : -1;
                if (!subdivided)
                {
                    Increment(leaves, lod);
                    if (Yes(q, "isActive")) Increment(activeLeaves, lod);
                    if (Yes(q, "isBuilt")) ++builtLeaves;
                    Vector3d position;
                    if (lod == 10 && Yes(q, "isActive") && haveTarget && ToVector(Field(q, "positionPlanet"), out position))
                        KeepNearest(nearest, distances, q, Squared(position - targetLocal));
                }
                if (Field(q, "mesh") as Mesh != null) ++meshes;
                Renderer renderer = Field(q, "meshRenderer") as Renderer;
                if (renderer != null && renderer.enabled && renderer.gameObject.activeInHierarchy) ++renderers;
                Collider collider = Field(q, "meshCollider") as Collider;
                if (collider != null && collider.enabled && collider.gameObject.activeInHierarchy) ++colliders;
                // Cached/inactive nodes are included, but reported separately from active leaves.
                capped |= PushArray(stack, Field(q, "subNodes"), 4);
            }
            capped |= stack.Count != 0;
            Debug.Log(Prefix + body.name + " quadTree visited=" + count + " capped=" + capped + " leaves=" + Histogram(leaves) + " activeLeaves=" + Histogram(activeLeaves) + " builtLeaves=" + builtLeaves + " meshes=" + meshes + " activeRenderers=" + renderers + " activeColliders=" + colliders);
            for (int i = 0; i < nearest.Length; ++i)
                if (nearest[i] != null) QuadDetail(body, pqs, nearest[i], i, Math.Sqrt(distances[i]));
        }

        static void KeepNearest(object[] candidates, double[] distances, object quad, double distance)
        {
            if (double.IsNaN(distance) || double.IsInfinity(distance)) return;
            for (int i = 0; i < candidates.Length; ++i)
                if (distance < distances[i])
                {
                    for (int j = candidates.Length - 1; j > i; --j) { candidates[j] = candidates[j - 1]; distances[j] = distances[j - 1]; }
                    candidates[i] = quad; distances[i] = distance; return;
                }
        }
        static bool ToVector(object value, out Vector3d v)
        {
            if (value is Vector3d) { v = (Vector3d)value; return true; }
            if (value is Vector3) { Vector3 f = (Vector3)value; v = new Vector3d(f.x, f.y, f.z); return true; }
            v = new Vector3d(); return false;
        }
        static double Squared(Vector3d v) { return v.x * v.x + v.y * v.y + v.z * v.z; }
        static double Length(Vector3d v) { return Math.Sqrt(Squared(v)); }
        static Vector3d Point(Matrix4x4 m, Vector3d v)
        {
            // Double arithmetic prevents adding another float rounding step to large world coordinates.
            return new Vector3d(m.m00 * v.x + m.m01 * v.y + m.m02 * v.z + m.m03,
                m.m10 * v.x + m.m11 * v.y + m.m12 * v.z + m.m13,
                m.m20 * v.x + m.m21 * v.y + m.m22 * v.z + m.m23);
        }
        static string Id(UnityEngine.Object o) { return o == null ? "null" : Clean(o.name) + "#" + o.GetInstanceID(); }
        static string BoundsValue(Bounds b) { return "center=" + Value(b.center) + ",size=" + Value(b.size); }
        static string Number(double value) { return value.ToString("G10", CultureInfo.InvariantCulture); }

        static void QuadDetail(CelestialBody body, PQS pqs, object q, int rank, double cachedDistance)
        {
            Transform t = Field(q, "quadTransform") as Transform;
            if (t == null) { Debug.Log(Prefix + body.name + " detailedQuad rank=" + rank + " transform=null"); return; }
            string label = Prefix + body.name + " detailedQuad rank=" + rank + " id=" + Value(Field(q, "id"));
            Vector3d position, actual = (Vector3d)t.position;
            string residual = "n/a";
            if (ToVector(Field(q, "positionPlanet"), out position))
                residual = Value(actual - Point(pqs.transform.localToWorldMatrix, position));
            Debug.Log(label + " cachedDistance=" + Number(cachedDistance) + " transform=" + TransformState(t) + " actualMinusExpectedCenter=" + residual +
                Read(q, "subdivision", "isActive", "isBuilt", "isCached", "isVisible", "isForcedInvisible", "isPendingCollapse", "positionPlanet", "positionPlanetRelative", "positionPlanePosition", "PrecisePosition", "meshVertMin", "meshVertMax", "edgeState", "newEdgeState"));
            Mesh fieldMesh = Field(q, "mesh") as Mesh;
            MeshFilter filter = Field(q, "meshFilter") as MeshFilter;
            Mesh drawMesh = filter == null ? null : filter.sharedMesh;
            MeshCollider collider = Field(q, "meshCollider") as MeshCollider;
            Renderer renderer = Field(q, "meshRenderer") as Renderer;
            Material material = renderer == null ? null : renderer.sharedMaterial;
            Debug.Log(label + " meshField=" + Id(fieldMesh) + " filter=" + Id(filter) + " filterShared=" + Id(drawMesh) +
                " colliderShared=" + Id(collider == null ? null : collider.sharedMesh) + " colliderEnabled=" + (collider != null && collider.enabled) +
                " colliderBounds=" + (collider == null ? "n/a" : BoundsValue(collider.bounds)) +
                " renderer=" + Id(renderer) + " rendererEnabled=" + (renderer != null && renderer.enabled) + " activeInHierarchy=" + t.gameObject.activeInHierarchy +
                " isVisible=" + (renderer != null && renderer.isVisible) + " layer=" + t.gameObject.layer +
                " rendererBounds=" + (renderer == null ? "n/a" : BoundsValue(renderer.bounds)) + " sharedMaterial=" + Id(material) +
                " shader=" + Id(material == null ? null : material.shader) + " renderQueue=" + (material == null ? "n/a" : material.renderQueue.ToString(CultureInfo.InvariantCulture)) +
                " meshBounds=" + (drawMesh == null ? "n/a" : BoundsValue(drawMesh.bounds)));
            // MeshFilter.sharedMesh is the actual draw mesh; never call .mesh/.material (instantiating getters).
            if (drawMesh == null || !drawMesh.isReadable || drawMesh.vertexCount < 1 || drawMesh.vertexCount > 4096)
            {
                Debug.Log(label + " vertices skipped reason=null/unreadable/outOfBound count=" + (drawMesh == null ? "n/a" : drawMesh.vertexCount.ToString(CultureInfo.InvariantCulture))); return;
            }
            Vector3[] meshVertices = drawMesh.vertices; // bounded <=4096 copy, no terrain or pixel sampling
            Vector3[] cached = Field(q, "verts") as Vector3[];
            int n = meshVertices.Length, samples = Math.Min(9, n);
            int side = (int)Math.Sqrt(n);
            bool squareGrid = samples == 9 && side * side == n;
            Matrix4x4 matrix = t.localToWorldMatrix;
            Vector3d bodyCenter = (Vector3d)body.transform.position;
            List<string> values = new List<string>();
            double maxDelta = 0;
            for (int j = 0; j < samples; ++j)
            {
                int index = squareGrid ? ((j / 3) * (side - 1) / 2) * side + (j % 3) * (side - 1) / 2 : (samples == 1 ? 0 : j * (n - 1) / (samples - 1));
                Vector3d meshV = (Vector3d)meshVertices[index];
                double radius = Length(Point(matrix, meshV) - bodyCenter);
                string entry = index + ":r=" + Number(radius) + ",h=" + Number(radius - body.Radius);
                if (cached != null && index < cached.Length)
                {
                    Vector3d cacheV = (Vector3d)cached[index];
                    double delta = Length(meshV - cacheV); maxDelta = Math.Max(delta, maxDelta);
                    entry += ",cacheH=" + Number(Length(Point(matrix, cacheV) - bodyCenter) - body.Radius) + ",delta=" + Number(delta);
                }
                else entry += ",cache=n/a";
                if (j == 0 || j == samples / 2 || j == samples - 1) entry += ",meshLocal=" + Value(meshV) + ",cacheLocal=" + (cached != null && index < cached.Length ? Value(cached[index]) : "n/a");
                values.Add(entry);
            }
            Debug.Log(label + " vertices count=" + n + " cacheCount=" + (cached == null ? 0 : cached.Length) + " sampleCount=" + samples + " pattern=" + (squareGrid ? "3x3" : "even") + " maxSampleDelta=" + Number(maxDelta) + " samples=[" + string.Join(";", values.ToArray()) + "]");
        }
        static bool PushArray(Stack<object> stack, object value, int maximum)
        {
            Array array = value as Array;
            if (array == null) return false;
            for (int i = 0; i < array.Length && i < maximum; ++i) { object item = array.GetValue(i); if (item != null) stack.Push(item); }
            return array.Length > maximum;
        }
        static void Increment(SortedDictionary<int, int> histogram, int key)
        { int n; histogram.TryGetValue(key, out n); histogram[key] = n + 1; }
        static string Histogram(SortedDictionary<int, int> histogram)
        {
            List<string> s = new List<string>();
            foreach (var item in histogram) s.Add(item.Key + ":" + item.Value);
            return "{" + string.Join(",", s.ToArray()) + "}";
        }

        static void Mods(string body, PQS pqs)
        {
            Queue<Transform> queue = new Queue<Transform>(); queue.Enqueue(pqs.transform);
            int transforms = 0, mods = 0, lines = 0;
            bool capped = false;
            while (queue.Count != 0 && transforms < MaxTransforms && mods < MaxMods)
            {
                Transform t = queue.Dequeue();
                if (t == null) continue;
                ++transforms;
                // Do not cross into ocean/child spheres or quad hierarchies.
                if (t != pqs.transform && (t.GetComponent<PQS>() != null || t.GetComponent<PQ>() != null)) continue;
                PQSMod[] components = t.GetComponents<PQSMod>();
                for (int i = 0; i < components.Length && mods < MaxMods; ++i)
                {
                    PQSMod mod = components[i]; ++mods;
                    string type = mod.GetType().Name;
                    object heightMap = Field(mod, "heightMap");
                    bool decal = type.IndexOf("MapDecal", StringComparison.OrdinalIgnoreCase) >= 0;
                    bool height = type.IndexOf("HeightMap", StringComparison.OrdinalIgnoreCase) >= 0;
                    if (!decal && !height) continue;
                    if (lines >= MaxModLines) { capped = true; continue; }
                    ++lines;
                    Debug.Log(Prefix + body + " mod=" + type + " path=" + PathOf(t) + " enabled=" + mod.enabled + " activeInHierarchy=" + mod.gameObject.activeInHierarchy + Read(mod, "modEnabled", "order", "deformity", "offset", "radius", "position", "absolute", "absoluteOffset", "heightMapDeformity", "posNorm", "rot", "quadActive", "buildHeight", "inclusionAngle"));
                    Map(body, type + ".heightMap", heightMap);
                }
                int available = MaxTransforms - transforms - queue.Count;
                int children = Math.Min(t.childCount, Math.Max(0, available));
                if (children < t.childCount) capped = true;
                for (int i = 0; i < children; ++i) queue.Enqueue(t.GetChild(i));
            }
            capped |= queue.Count != 0 || mods >= MaxMods;
            Debug.Log(Prefix + body + " modScan transforms=" + transforms + " mods=" + mods + " reported=" + lines + " capped=" + capped);
        }

        static void Map(string body, string label, object map)
        {
            if (map == null) { Debug.Log(Prefix + body + " " + label + "=null"); return; }
            // Field reads only: no virtual map getters, texture sampling or automatic loading.
            object state = Field(map, "<State>k__BackingField");
            object loaded = Field(map, "<IsLoaded>k__BackingField") ?? Field(map, "IsLoaded");
            string readiness = state == null ? "IsLoadedRaw=" + Value(loaded) : "State=" + Value(state);
            Debug.Log(Prefix + body + " " + label + " type=" + map.GetType().FullName + " " + readiness + Read(map, "_name", "_width", "_height", "_bpp", "_isCompiled") + " path=" + Value(Field(map, "<Path>k__BackingField")) + " handlePresent=" + (Field(map, "<Handle>k__BackingField") != null));
        }

        sealed class ReferenceComparer : IEqualityComparer<object>
        {
            public static readonly ReferenceComparer Instance = new ReferenceComparer();
            public new bool Equals(object x, object y) { return ReferenceEquals(x, y); }
            public int GetHashCode(object obj) { return System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(obj); }
        }
    }
}
