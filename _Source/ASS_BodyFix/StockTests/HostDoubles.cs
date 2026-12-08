using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using N = System.Numerics;

// Contract doubles only. They do not emulate native physics, KSP asset lifetime,
// PQS mesh generation, or Harmony IL detours. Those require the actual game.
namespace UnityEngine
{
    public class Object
    {
        public virtual string name { get; set; }
        public bool Destroyed;
        public static T Instantiate<T>(T value, Transform parent) where T : Object
        {
            if (value is not GameObject original) throw new InvalidOperationException();
            var copy = GameObject.Clone(original);
            copy.name += "(Clone)";
            copy.transform.SetParent(parent, false);
            return (T)(Object)copy;
        }
        public static void Destroy(Object value)
        {
            value.Destroyed = true;
            if (value is GameObject go) go.transform.SetParent(null, false);
        }
    }
    public class GameObject : Object
    {
        public Transform transform;
        public bool activeSelf = true;
        internal List<Component> Components = new();
        public GameObject(string name) { this.name=name; transform=new Transform(this); }
        public static string FailActivationName;
        public void SetActive(bool value) { if(value&&name==FailActivationName)throw new Exception("simulated activation failure");activeSelf=value; }
        public T Add<T>(T component) where T:Component { component.gameObject=this; Components.Add(component);return component; }
        public T GetComponent<T>() => Components.OfType<T>().FirstOrDefault();
        public T[] GetComponentsInChildren<T>(bool inactive) => Components.OfType<T>().Concat(transform.Children.SelectMany(c=>c.gameObject.GetComponentsInChildren<T>(inactive))).ToArray();
        internal static GameObject Clone(GameObject original)
        {
            var copy=new GameObject(original.name);copy.activeSelf=original.activeSelf;
            copy.transform.localPosition=original.transform.localPosition;copy.transform.localRotation=original.transform.localRotation;copy.transform.localScale=original.transform.localScale;
            foreach(Component component in original.Components)
            {
                var c=(Component)Activator.CreateInstance(component.GetType());copy.Add(c);
                for(Type t=component.GetType();t!=typeof(Component);t=t.BaseType)
                    foreach(FieldInfo field in t.GetFields(BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.DeclaredOnly))field.SetValue(c,field.GetValue(component));
            }
            foreach(Transform child in original.transform.Children)Clone(child.gameObject).transform.SetParent(copy.transform,false);
            return copy;
        }
    }
    public class Component : Object
    {
        public GameObject gameObject;
        public Transform transform => gameObject.transform;
        public override string name {get=>gameObject.name;set=>gameObject.name=value;}
        public T GetComponent<T>() => gameObject.GetComponent<T>();
        public T[] GetComponentsInChildren<T>(bool inactive) => gameObject.GetComponentsInChildren<T>(inactive);
    }
    public class MonoBehaviour:Component { }
    public class Transform:Object
    {
        public GameObject gameObject;
        public Vector3 localPosition,localScale=new Vector3(1,1,1);
        public Quaternion localRotation=Quaternion.identity;
        public Transform parent;
        public List<Transform> Children=new();
        public Transform(GameObject value){gameObject=value;}
        public override string name {get=>gameObject.name;set=>gameObject.name=value;}
        public int childCount=>Children.Count;
        public Transform GetChild(int n)=>Children[n];
        public void SetParent(Transform p,bool worldPositionStays=false){parent?.Children.Remove(this);parent=p;p?.Children.Add(this);}
        public Transform Find(string path)
        {
            Transform t=this;
            foreach(string part in path.Split('/')){t=t.Children.FirstOrDefault(c=>c.name==part);if(t==null)return null;}return t;
        }
        public T[] GetComponentsInChildren<T>(bool inactive)=>gameObject.GetComponentsInChildren<T>(inactive);
        public Matrix4x4 World=>parent==null?Matrix4x4.TRS(localPosition,localRotation,localScale):parent.World*Matrix4x4.TRS(localPosition,localRotation,localScale);
        public Vector3 up=>World.MultiplyVector(Vector3.up).normalized;
        public Vector3 InverseTransformVector(Vector3 v)=>World.inverse.MultiplyVector(v);
    }
    public struct Vector3
    {
        public float x,y,z;
        public Vector3(float a,float b,float c){x=a;y=b;z=c;}
        public Vector3 normalized {get{float s=(float)Math.Sqrt(x*x+y*y+z*z);return this*(1/s);}}
        public static Vector3 up=>new(0,1,0);
        internal N.Vector3 N=>new(x,y,z);
        internal static Vector3 From(N.Vector3 v)=>new(v.X,v.Y,v.Z);
        public static Vector3 operator+(Vector3 a,Vector3 b)=>new(a.x+b.x,a.y+b.y,a.z+b.z);
        public static Vector3 operator*(Vector3 a,float b)=>new(a.x*b,a.y*b,a.z*b);
        public static bool operator==(Vector3 a,Vector3 b)=>a.x==b.x&&a.y==b.y&&a.z==b.z;
        public static bool operator!=(Vector3 a,Vector3 b)=>!(a==b);
        public override bool Equals(object o)=>o is Vector3 v&&this==v;
        public override int GetHashCode()=>HashCode.Combine(x,y,z);
        public static Vector3 Min(Vector3 a,Vector3 b)=>From(System.Numerics.Vector3.Min(a.N,b.N));
        public static Vector3 Max(Vector3 a,Vector3 b)=>From(System.Numerics.Vector3.Max(a.N,b.N));
    }
    public struct Quaternion
    {
        internal N.Quaternion Q;
        public static Quaternion identity=>new(){Q=N.Quaternion.Identity};
        public static Quaternion Angle(float rad,Vector3 axis)=>new(){Q=N.Quaternion.CreateFromAxisAngle(axis.N,rad)};
        public static Vector3 operator*(Quaternion q,Vector3 v)=>Vector3.From(N.Vector3.Transform(v.N,q.Q));
        public static bool operator==(Quaternion a,Quaternion b)=>a.Q==b.Q;
        public static bool operator!=(Quaternion a,Quaternion b)=>!(a==b);
        public override bool Equals(object o)=>o is Quaternion q&&this==q;
        public override int GetHashCode()=>Q.GetHashCode();
    }
    public struct Matrix4x4
    {
        internal N.Matrix4x4 M;
        public static Matrix4x4 identity=>new(){M=N.Matrix4x4.Identity};
        public static Matrix4x4 TRS(Vector3 t,Quaternion q,Vector3 s)=>new(){M=N.Matrix4x4.CreateScale(s.N)*N.Matrix4x4.CreateFromQuaternion(q.Q)*N.Matrix4x4.CreateTranslation(t.N)};
        public static Matrix4x4 operator*(Matrix4x4 a,Matrix4x4 b)=>new(){M=b.M*a.M};
        public Vector3 MultiplyPoint3x4(Vector3 p)=>Vector3.From(N.Vector3.Transform(p.N,M));
        public Vector3 MultiplyVector(Vector3 p)=>Vector3.From(N.Vector3.TransformNormal(p.N,M));
        public Matrix4x4 inverse {get{N.Matrix4x4.Invert(M,out var value);return new(){M=value};}}
    }
    public struct Bounds { public Vector3 min,max; public Bounds(Vector3 a,Vector3 b){min=a;max=b;} }
    public class Mesh:Object {public Bounds bounds;}
    public class MeshCollider:Component {public Mesh sharedMesh;}
    public static class Debug
    {
        public static List<string> Logs=new();
        public static void Log(object value)=>Logs.Add(value.ToString());
        public static void LogWarning(object value)=>Logs.Add(value.ToString());
    }
}
namespace HarmonyLib
{
    public static class AccessTools
    {
        public static FieldInfo Field(Type t,string n)=>t.GetField(n,BindingFlags.Instance|BindingFlags.Static|BindingFlags.Public|BindingFlags.NonPublic);
        public static MethodInfo Method(Type t,string n,Type[] args)=>t.GetMethod(n,BindingFlags.Instance|BindingFlags.Static|BindingFlags.Public|BindingFlags.NonPublic,null,args,null);
        public static Type TypeByName(string name)=>AppDomain.CurrentDomain.GetAssemblies().Select(a=>a.GetType(name)).FirstOrDefault(t=>t!=null);
    }
    public class HarmonyMethod { public HarmonyMethod(Type t,string n){} }
    public class Harmony
    {
        public string Id;public static int Patches,Unpatches,ThrowAt;
        public Harmony(string id){Id=id;}
        public void Patch(MethodInfo method,HarmonyMethod prefix=null,HarmonyMethod postfix=null,HarmonyMethod finalizer=null){if(++Patches==ThrowAt)throw new Exception("Injected detour failure");}
        public void UnpatchAll(string id){Unpatches++;}
    }
}
public class KSPAddon:Attribute { public enum Startup{Instantly} public KSPAddon(Startup a,bool b){} }
public enum EditorFacility { VAB=1,SPH=2 }
public struct Vector3d
{
    public double x,y,z;public Vector3d(double a,double b,double c){x=a;y=b;z=c;}
    public double magnitude=>Math.Sqrt(x*x+y*y+z*z);
    public static implicit operator Vector3d(UnityEngine.Vector3 v)=>new(v.x,v.y,v.z);
    public static Vector3d operator+(Vector3d a,Vector3d b)=>new(a.x+b.x,a.y+b.y,a.z+b.z);
    public static Vector3d operator/(Vector3d a,double k)=>new(a.x/k,a.y/k,a.z/k);
}
public class CelestialBody:UnityEngine.Object {public bool isHomeWorld;public double Radius=3375800;public PQS pqsController;}
public class PQS:UnityEngine.Component
{
    public CelestialBody Body;
    public Func<Vector3d,bool,double> Surface;
    public bool LastOverride;
    internal double GetSurfaceHeight(Vector3d v,bool bypass){LastOverride=bypass;return Surface?.Invoke(v,bypass)??Body.Radius+100;}
}
public class PQSCity2:UnityEngine.Component
{
    public PQS sphere;
    public string objectName;
    public double lat,lon,alt,rotation;
    public bool OrientateOnStart,OrientateOnPostSetup,setOnWaterSurface,baseRotFacesNorthPole,PositioningCompleted;
    public LaunchSite launchSite;
    private CelestialBody body=null; // Assigned by the same reflection path as native City2.
    public CelestialBody ReadBody=>body;
    internal void Reset(){PositioningCompleted=false;}
    public int SetupCalls,PostSetupCalls,OrientateCalls;
    public static bool RunOrientationPrefix=true;
    public void OnSetup(){SetupCalls++;}
    public void OnPostSetup(){PostSetupCalls++;if(OrientateOnPostSetup)Orientate();}
    public void Orientate()
    {
        if(RunOrientationPrefix)ASSBodyFix.StockLaunchSitesFix.BeforeOrientate(this);
        OrientateCalls++;
        if(!PositioningCompleted)
        {
            double height=sphere.GetSurfaceHeight(new Vector3d(0,1,0),true);
            alt=height-body.Radius;
            transform.localPosition=new UnityEngine.Vector3(0,(float)height,0);
            PositioningCompleted=true;
        }
        // Real native Orientate calls this before the Harmony postfix. A nonnull
        // inline LaunchSite whose spawnPoints is null throws here in stock KSP.
        if(launchSite!=null)launchSite.SetSpawnPointsLatLonAlt();
        // Simulates the registered postfix contract, not a real Harmony detour.
        ASSBodyFix.StockLaunchSitesFix.AfterOrientate(this);
    }
}
public class DayNightGameObjectSwitch:UnityEngine.Component
{
    public CelestialBody body;public double latitude,longitude,altitude;private bool setUpComplete=true;
    public bool SetupComplete=>setUpComplete;
}
namespace Expansions.Missions.Scenery.Scripts { public class PositionMobileLaunchPad:UnityEngine.Component { } }
public class LaunchSite
{
    public LaunchSite(){}
    public LaunchSite(string n,string pqs,string display,SpawnPoint[] points,string url,EditorFacility facility)
    {name=n;pqsName=pqs;launchSiteName=display;spawnPoints=points;launchSiteTransformURL=url;editorFacility=facility;}
    public string name,pqsName,launchSiteName,launchSiteTransformURL,poiName;
    internal string BundleName,prefabPath;
    internal string[] additionalprefabPaths;
    public EditorFacility editorFacility;
    public SpawnPoint[] spawnPoints;
    public PQSCity2 pqsCity2;
    public PQS launchsitePQS;
    public UnityEngine.Transform launchSiteTransform;
    public bool requiresPOIVisit=true,IsSetup;
    private CelestialBody body=null;
    public CelestialBody Body=>body??=pqsCity2?.ReadBody;
    public bool Setup(UnityEngine.Object city,PQS[] spheres)
    {
        pqsCity2=city as PQSCity2;launchsitePQS=spheres.FirstOrDefault(p=>p.name==pqsName);
        launchSiteTransform=launchsitePQS?.transform.Find(launchSiteTransformURL);
        if(launchSiteTransform==null)return false;
        foreach(var point in spawnPoints)point.Setup(this);
        return IsSetup=true;
    }
    public void SetSpawnPointsLatLonAlt(){foreach(var p in spawnPoints)p.SetSpawnPointLatLonAlt();}
    public class SpawnPoint
    {
        public string name,spawnTransformURL;
        private LaunchSite host;
        private UnityEngine.Transform spawnPointTransform;
        public bool latlonaltSet;public double latitude,longitude,altitude;
        public void Setup(LaunchSite value){host=value;}
        public UnityEngine.Transform GetSpawnPointTransform()=>spawnPointTransform??=host.launchSiteTransform.Find(spawnTransformURL);
        public void SetSpawnPointLatLonAlt()
        {
            var spawn=GetSpawnPointTransform();
            // Native code dereferences host.Body after resolving the cached spawn.
            _=host.Body.Radius;_=spawn.name;
            latitude=host.pqsCity2.lat;longitude=host.pqsCity2.lon;altitude=host.pqsCity2.alt+2;latlonaltSet=true;
        }
    }
}
public class PSystemSetup
{
    public LaunchSite[] StockLaunchSites;
    public List<LaunchSite> LaunchSites=new();
    public void SetupLaunchSites(){}
    public void SpawnAdditionalPrefabs(bool result,LaunchSite site,UnityEngine.GameObject root){}
}
public static class EditorDriver { public static void setupValidLaunchSites(){} }
public class PSystem:UnityEngine.Object {public PSystemBody rootBody;}
public class PSystemBody:UnityEngine.Object {public CelestialBody celestialBody;public PQS pqsVersion;public List<PSystemBody> children=new();}
namespace Kopernicus {public static class Injector{public static PSystem StockSystemPrefab {get;set;}}}
public static class FlightGlobals{public static CelestialBody Home;public static CelestialBody GetHomeBody()=>Home;}
public static class AssetBase
{
    public static Dictionary<string,UnityEngine.GameObject> Prefabs=new();
    public static UnityEngine.GameObject GetPrefab(string name)=>Prefabs.TryGetValue(name,out var value)?value:null;
}
public class ConfigNode
{
    public Dictionary<string,string> Values=new();public List<ConfigNode> Nodes=new();public string Name;
    public string GetValue(string name)=>Values.TryGetValue(name,out var value)?value:null;
    public bool HasValue(string name)=>Values.ContainsKey(name);
    public ConfigNode[] GetNodes(string name)=>Nodes.Where(n=>n.Name==name).ToArray();
}
public class GameDatabase
{
    public static GameDatabase Instance=new();public ConfigNode[] Roots=Array.Empty<ConfigNode>();
    public ConfigNode[] GetConfigNodes(string name)=>Roots;
}
