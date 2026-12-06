using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

// These doubles model only the KSP API/state needed by the production hooks.
// Native object creation, geometry, PQS terrain, Unity lifetime, and Harmony
// detours are outside this process and remain in-game validation requirements.
namespace UnityEngine
{
    public class Object { public virtual string name { get; set; } }
    public class GameObject : Object
    {
        public Transform transform;
        internal readonly List<Component> Components = new List<Component>();
        public GameObject(string name) { this.name = name; transform = new Transform(this); }
        public T Add<T>(T component) where T: Component { component.gameObject = this; Components.Add(component); return component; }
        public T GetComponent<T>() => Components.OfType<T>().FirstOrDefault();
        public T[] GetComponentsInChildren<T>(bool includeInactive)
        {
            return Components.OfType<T>().Concat(transform.children.SelectMany(t => t.gameObject.GetComponentsInChildren<T>(includeInactive))).ToArray();
        }
    }
    public class Transform : Object
    {
        public GameObject gameObject;
        public Vector3d position,localPosition,localScale = new Vector3d(1,1,1);
        public Transform parent;
        public readonly List<Transform> children = new List<Transform>();
        public override string name { get => gameObject.name; set => gameObject.name=value; }
        public Transform(GameObject go) { gameObject=go; }
        public void SetParent(Transform p) { parent?.children.Remove(this); parent=p; p?.children.Add(this); }
        public Transform Find(string path)
        {
            Transform result=this;
            foreach(string part in path.Split('/')) { result=result.children.FirstOrDefault(t=>t.name==part); if(result==null)return null; }
            return result;
        }
    }
    public class MonoBehaviour : Object { }
    public class Component : Object
    {
        public GameObject gameObject;
        public Transform transform => gameObject.transform;
        public override string name { get=>gameObject.name; set=>gameObject.name=value; }
        public T GetComponent<T>() => gameObject.GetComponent<T>();
        public T[] GetComponentsInChildren<T>(bool includeInactive) => gameObject.GetComponentsInChildren<T>(includeInactive);
    }
    public static class Debug
    {
        public static readonly List<string> Logs = new List<string>();
        public static void Log(object o) => Logs.Add(o.ToString());
        public static void LogWarning(object o) => Logs.Add(o.ToString());
    }
}
public class KSPAddon : Attribute
{
    public enum Startup { Instantly=-2,MainMenu=2 }
    public Startup startup; public bool once;
    public KSPAddon(Startup s,bool o) { startup=s; once=o; }
}
namespace HarmonyLib
{
    public static class AccessTools
    {
        public static string SuppressedMethod;
        public static FieldInfo Field(Type t,string name) => t.GetField(name,BindingFlags.Instance|BindingFlags.Static|BindingFlags.NonPublic|BindingFlags.Public);
        public static MethodInfo Method(Type t,string name,Type[] args) => name==SuppressedMethod?null:t.GetMethod(name,BindingFlags.Instance|BindingFlags.Static|BindingFlags.NonPublic|BindingFlags.Public,null,args,null);
    }
    public class HarmonyMethod
    {
        public MethodInfo Method;
        public HarmonyMethod(Type type,string name) { Method=type.GetMethod(name,BindingFlags.Static|BindingFlags.Public|BindingFlags.NonPublic); }
    }
    public class Harmony
    {
        public static int FailAtPatch,PatchCalls,UnpatchCalls;
        public static readonly List<(MethodInfo target,MethodInfo prefix,MethodInfo postfix)> Hooks = new List<(MethodInfo,MethodInfo,MethodInfo)>();
        public string Id;
        public Harmony(string id) { Id=id; }
        public void Patch(MethodInfo target,HarmonyMethod prefix=null,HarmonyMethod postfix=null)
        {
            ++PatchCalls;if(PatchCalls==FailAtPatch)throw new InvalidOperationException("simulated hook failure");
            Hooks.Add((target,prefix?.Method,postfix?.Method));
        }
        public void UnpatchAll(string id) { ++UnpatchCalls; Hooks.Clear(); }
    }
}
public enum EditorFacility { VAB=1,SPH=2 }
public enum SiteType { LaunchSite=1 }
public struct Vector3d { public double x,y,z; public Vector3d(double x,double y,double z){this.x=x;this.y=y;this.z=z;} }
public class CelestialBody : UnityEngine.Object
{
    public bool isHomeWorld; public PQS pqsController;
    public double Radius=3375800;
    public void GetLatLonAlt(Vector3d p,out double latitude,out double longitude,out double altitude)
    {
        double radius=Math.Sqrt(p.x*p.x+p.y*p.y+p.z*p.z);
        latitude=Math.Asin(p.y/radius)*180/Math.PI;
        longitude=Math.Atan2(p.z,p.x)*180/Math.PI;
        altitude=radius-Radius;
    }
}
public class PQS : UnityEngine.Component { }
public class PQSCity : UnityEngine.Component { public PQS sphere; public CelestialBody celestialBody; public LaunchSite launchSite; }
public class PQSCity2 : UnityEngine.Component
{
    public PQS sphere; public CelestialBody celestialBody; public LaunchSite launchSite;
    public double lat,lon,alt,rotation,snapHeightOffset;
    public bool snapToSurface,raycastSurface,setOnWaterSurface,baseRotFacesNorthPole;
    public bool PositioningCompleted = true;
}
public class PQSMod_FlattenArea : UnityEngine.Component
{
    public double outerRadius,innerRadius,flattenTo,smoothStart,smoothEnd,lat,lon,alt;
    public bool removeScatter,useLatLon; public string bodyName; public CelestialBody body; public int order;
}
public static class FlightGlobals { public static CelestialBody Home; public static CelestialBody GetHomeBody()=>Home; }
public class PSystemSetup
{
    public static PSystemSetup Instance;
    public List<LaunchSite> LaunchSites = new List<LaunchSite>();
    public LaunchSite[] StockLaunchSites;
    private void SetupLaunchSites() { }
    private void SpawnAdditionalPrefabs(bool active,LaunchSite site,UnityEngine.GameObject pqs) { }
}
public class LaunchSite
{
    public string name,pqsName,launchSiteName,launchSiteTransformURL,poiName;
    internal string BundleName;
    internal string prefabPath="";
    internal string[] additionalprefabPaths=Array.Empty<string>();
    public PQS launchsitePQS;
    public PQSCity pqsCity; public PQSCity2 pqsCity2;
    public UnityEngine.Transform launchSiteTransform;
    public SpawnPoint[] spawnPoints;
    public EditorFacility editorFacility;
    public SiteType nodeType;
    public bool requiresPOIVisit;
    private bool isSetup;
    private CelestialBody body;
    public static bool SetupThrows,SetupFails,CoordinateSampleUnavailable,CoordinateSampleThrows;
    public static int SetupCalls,CoordinateSamples;
    public bool IsSetup => isSetup;
    public CelestialBody Body { get { if(body==null)body=pqsCity2?.celestialBody??pqsCity?.celestialBody;return body; } }
    public LaunchSite(string n,string p,string display,SpawnPoint[] points,string url,EditorFacility f)
    { name=n;pqsName=p;launchSiteName=display;spawnPoints=points;launchSiteTransformURL=url;editorFacility=f; }
    public bool Setup(UnityEngine.Object obj,PQS[] spheres)
    {
        ++SetupCalls;if(SetupThrows)throw new InvalidOperationException("simulated native Setup failure");if(SetupFails)return false;
        pqsCity2=obj as PQSCity2;pqsCity=obj as PQSCity;if(pqsCity2==null&&pqsCity==null)return false;
        foreach(PQS pqs in spheres)if(pqs.gameObject.name==pqsName)
        { launchsitePQS=pqs;launchSiteTransform=pqs.transform.Find(launchSiteTransformURL);break; }
        if(launchsitePQS==null||launchSiteTransform==null)return false;
        foreach(SpawnPoint point in spawnPoints)point.Setup(this);
        isSetup=true;return true;
    }
    public void SetSpawnPointsLatLonAlt() { foreach(SpawnPoint point in spawnPoints)point.SetSpawnPointLatLonAlt(); }
    public class SpawnPoint
    {
        public string name,spawnTransformURL;
        public double latitude,longitude,altitude;
        public bool latlonaltSet;
        private LaunchSite host;
        private UnityEngine.Transform spawnPointTransform;
        public void Setup(LaunchSite site) { host=site; }
        public UnityEngine.Transform GetSpawnPointTransform()
        { if(spawnPointTransform==null)spawnPointTransform=host?.launchSiteTransform?.Find(spawnTransformURL);return spawnPointTransform; }
        public void SetSpawnPointLatLonAlt()
        {
            ++CoordinateSamples;if(CoordinateSampleThrows)throw new InvalidOperationException("simulated coordinate sampling exception");
            if(CoordinateSampleUnavailable||GetSpawnPointTransform()==null||host.Body==null){latlonaltSet=false;return;}
            host.Body.GetLatLonAlt(spawnPointTransform.position,out latitude,out longitude,out altitude);latlonaltSet=true;
        }
    }
}
public static class EditorDriver
{
    public static EditorFacility editorFacility=EditorFacility.SPH;
    public static List<string> ValidLaunchSites=new List<string>();
    private static void setupValidLaunchSites() { }
}
public class ConfigNode
{
    private readonly Dictionary<string,string> values=new Dictionary<string,string>();
    public string GetValue(string key) => values.TryGetValue(key,out var value)?value:null;
    public void AddValue(string key,object value) { values[key]=Convert.ToString(value,System.Globalization.CultureInfo.InvariantCulture); }
}
public class GameDatabase
{
    public static GameDatabase Instance; public ConfigNode[] Nodes=Array.Empty<ConfigNode>();
    public ConfigNode[] GetConfigNodes(string name) => name=="ASS_BODYFIX_DESERT_SITES"?Nodes:Array.Empty<ConfigNode>();
}
public class Game { public enum Modes { SANDBOX,CAREER,SCIENCE_SANDBOX,MISSION,MISSION_BUILDER } public Modes Mode; }
public static class HighLogic { public static Game CurrentGame; }
namespace Expansions
{
    public static class ExpansionsLoader
    {
        public static bool Installed=true; public static string LastRequested;
        public static bool IsExpansionInstalled(string name) { LastRequested=name;return Installed&&name=="MakingHistory"; }
    }
}

public class DayNightGameObjectSwitch : UnityEngine.Component
{
    public CelestialBody body; public double latitude,longitude,altitude;
    private bool setUpComplete = true;
    public bool IsSetUp => setUpComplete;
}
