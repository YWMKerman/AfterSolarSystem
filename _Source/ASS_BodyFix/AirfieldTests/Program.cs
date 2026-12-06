using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using ASSBodyFix;

// Host doubles reproduce the inspected KSP public API and lazy cache behavior.
// They do not emulate Unity placement, terrain, native Harmony detours, or flight.
namespace UnityEngine
{
    public class Object { public virtual string name { get; set; } }
    public class GameObject : Object
    {
        public Transform transform;
        public GameObject(string name) { this.name=name; transform=new Transform(this); }
    }
    public class Transform : Object
    {
        public GameObject gameObject;
        public Vector3d position;
        public Transform parent;
        public readonly List<Transform> children=new List<Transform>();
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
    }
    public static class Debug
    {
        public static readonly List<string> Logs=new List<string>();
        public static void Log(object o) => Logs.Add(o.ToString());
        public static void LogWarning(object o) => Logs.Add(o.ToString());
    }
}
public class KSPAddon : Attribute
{
    public enum Startup { MainMenu=2 }
    public Startup startup; public bool once;
    public KSPAddon(Startup s,bool o) { startup=s; once=o; }
}
namespace HarmonyLib
{
    public static class AccessTools
    {
        public static bool SuppressMethod;
        public static FieldInfo Field(Type t,string name) => t.GetField(name,BindingFlags.Instance|BindingFlags.Static|BindingFlags.NonPublic|BindingFlags.Public);
        public static MethodInfo Method(Type t,string name,Type[] args) => SuppressMethod?null:t.GetMethod(name,BindingFlags.Instance|BindingFlags.Static|BindingFlags.NonPublic|BindingFlags.Public,null,args,null);
    }
    public class HarmonyMethod
    {
        public MethodInfo Method;
        public HarmonyMethod(Type type,string name) { Method=type.GetMethod(name,BindingFlags.Static|BindingFlags.Public|BindingFlags.NonPublic); }
    }
    public class Harmony
    {
        public static int PatchCalls; public static bool Throw; public static MethodInfo Target,Prefix;
        public Harmony(string id) { }
        public void Patch(MethodInfo target,HarmonyMethod prefix=null)
        {
            if(Throw)throw new InvalidOperationException("simulated hook failure");
            ++PatchCalls; Target=target; Prefix=prefix.Method;
        }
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
public class PQS : UnityEngine.Component
{
    public readonly List<PQSCity> Cities=new List<PQSCity>();
    public T[] GetComponentsInChildren<T>(bool includeInactive) => Cities.OfType<T>().ToArray();
}
public class PQSCity : UnityEngine.Component
{
    public PQS sphere; public CelestialBody celestialBody; public LaunchSite launchSite;
}
public static class FlightGlobals { public static CelestialBody Home; public static CelestialBody GetHomeBody()=>Home; }
public class PSystemSetup
{
    public static PSystemSetup Instance;
    public List<LaunchSite> LaunchSites=new List<LaunchSite>();
    public LaunchSite[] StockLaunchSites;
}
public class LaunchSite
{
    public string name,pqsName,launchSiteName,launchSiteTransformURL,poiName;
    internal string BundleName;
    public PQS launchsitePQS;
    public PQSCity pqsCity;
    public UnityEngine.Transform launchSiteTransform;
    public SpawnPoint[] spawnPoints;
    public EditorFacility editorFacility;
    public SiteType nodeType;
    public bool requiresPOIVisit;
    private bool isSetup;
    private CelestialBody body;
    public static bool SetupThrows,SetupFails;
    // Failure injection represents a disappearing spawn transform during sampling.
    public static bool CoordinateSampleUnavailable,CoordinateSampleThrows;
    public static int SetupCalls;
    public static int CoordinateSamples;
    public bool IsSetup => isSetup;
    public CelestialBody Body { get { if(body==null&&pqsCity!=null)body=pqsCity.celestialBody;return body; } }
    public LaunchSite(string n,string p,string display,SpawnPoint[] points,string url,EditorFacility f)
    { name=n;pqsName=p;launchSiteName=display;spawnPoints=points;launchSiteTransformURL=url;editorFacility=f; }
    public bool Setup(UnityEngine.Object obj,PQS[] spheres)
    {
        ++SetupCalls;
        if(SetupThrows)throw new InvalidOperationException("simulated native Setup failure");
        if(SetupFails)return false;
        pqsCity=obj as PQSCity; if(pqsCity==null)return false;
        foreach(PQS pqs in spheres) if(pqs.gameObject.name==pqsName)
        { launchsitePQS=pqs; launchSiteTransform=pqs.transform.Find(launchSiteTransformURL)??pqs.transform.Find(launchSiteTransformURL+"(Clone)");break; }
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
        { if(spawnPointTransform==null)spawnPointTransform=host.launchSiteTransform.Find(spawnTransformURL);return spawnPointTransform; }
        public void SetSpawnPointLatLonAlt()
        {
            ++CoordinateSamples;
            if(CoordinateSampleThrows)throw new InvalidOperationException("simulated coordinate sampling exception");
            if(CoordinateSampleUnavailable||GetSpawnPointTransform()==null||host.Body==null){latlonaltSet=false;return;}
            host.Body.GetLatLonAlt(spawnPointTransform.position,out latitude,out longitude,out altitude);
            latlonaltSet=true;
        }
    }
}
public static class EditorDriver
{
    public static EditorFacility editorFacility=EditorFacility.SPH;
    public static bool Career;
    public static readonly List<string> Valid=new List<string>();
    internal static void setupValidLaunchSites()
    {
        Valid.Clear();
        foreach(LaunchSite s in PSystemSetup.Instance.LaunchSites)
            if(s.editorFacility==editorFacility&&(s.BundleName=="stock"||(!Career&&s.BundleName==""))&&!s.requiresPOIVisit)Valid.Add(s.name);
    }
}
class Program
{
    static readonly BindingFlags PrivateStatic=BindingFlags.Static|BindingFlags.NonPublic;
    static CelestialBody home; static PQS pqs; static PQSCity city; static UnityEngine.Transform spawn; static LaunchSite stock;
    static readonly List<string> Passed=new List<string>();
    static void Assert(bool b,string message) { if(!b)throw new Exception(message); }
    static Vector3d PositionAt(double latitude,double longitude,double altitude)
    {
        double lat=latitude*Math.PI/180,lon=longitude*Math.PI/180,r=3375800+altitude;
        return new Vector3d(r*Math.Cos(lat)*Math.Cos(lon),r*Math.Sin(lat),r*Math.Cos(lat)*Math.Sin(lon));
    }
    static void CheckCoordinates(LaunchSite site,double lat,double lon,double alt)
    {
        var p=site.spawnPoints[0];Assert(p.latlonaltSet,"coordinates not ready");
        Assert(Math.Abs(p.latitude-lat)<1e-8&&Math.Abs(p.longitude-lon)<1e-8&&Math.Abs(p.altitude-alt)<1e-5,"coordinates do not match live spawn transform");
    }
    static void Reset()
    {
        typeof(IslandAirfieldLoader).GetField("installed",PrivateStatic).SetValue(null,false);
        typeof(IslandAirfieldLaunchFix).GetField("ownedSite",PrivateStatic).SetValue(null,null);
        typeof(IslandAirfieldLaunchFix).GetField("lastStatus",PrivateStatic).SetValue(null,null);
        HarmonyLib.AccessTools.SuppressMethod=false;HarmonyLib.Harmony.Throw=false;HarmonyLib.Harmony.PatchCalls=0;HarmonyLib.Harmony.Prefix=null;HarmonyLib.Harmony.Target=null;
        UnityEngine.Debug.Logs.Clear();LaunchSite.SetupCalls=0;LaunchSite.SetupThrows=false;LaunchSite.SetupFails=false;LaunchSite.CoordinateSampleUnavailable=false;LaunchSite.CoordinateSampleThrows=false;LaunchSite.CoordinateSamples=0;
        home=new CelestialBody{name="Mars",isHomeWorld=true};pqs=new PQS{gameObject=new UnityEngine.GameObject("MarsPQS")};home.pqsController=pqs;
        city=new PQSCity{gameObject=new UnityEngine.GameObject("IslandAirfield"),sphere=pqs,celestialBody=home};city.transform.SetParent(pqs.transform);pqs.Cities.Add(city);
        spawn=new UnityEngine.GameObject("SpawnPoint").transform;spawn.SetParent(city.transform);spawn.position=PositionAt(25.91098361,-64.06579869,116);
        stock=new LaunchSite("Island_Airfield","Kerbin","#autoLOC_8006102",new[]{new LaunchSite.SpawnPoint{name="Island_Airfield",spawnTransformURL="SpawnPoint"}},"IslandAirfield",EditorFacility.SPH){BundleName="",nodeType=SiteType.LaunchSite,poiName="",requiresPOIVisit=false};
        FlightGlobals.Home=home;PSystemSetup.Instance=new PSystemSetup{StockLaunchSites=new[]{stock}};
        EditorDriver.Career=false;EditorDriver.editorFacility=EditorFacility.SPH;EditorDriver.Valid.Clear();
    }
    static bool Ensure()=>IslandAirfieldLaunchFix.EnsureRegistered();
    static LaunchSite Registered=>PSystemSetup.Instance.LaunchSites.Single();
    static void NoMutation(string context)
    { Assert(PSystemSetup.Instance.LaunchSites.Count==0,context+" registered a site");Assert(city.launchSite==null,context+" changed City ownership");Assert(stock.pqsName=="Kerbin",context+" mutated stock definition"); }
    static void Test(string name,Action body)
    { Reset();body();Passed.Add(name);Console.WriteLine("PASS "+name); }
    static void Main(string[] args)
    {
        Test("MainMenu addon and hook preserve original method",()=>{
            var a=(KSPAddon)Attribute.GetCustomAttribute(typeof(IslandAirfieldLoader),typeof(KSPAddon));Assert(a.startup==KSPAddon.Startup.MainMenu&&a.once,"wrong startup");
            new IslandAirfieldLoader().Awake();Assert(HarmonyLib.Harmony.PatchCalls==1&&HarmonyLib.Harmony.Target.Name=="setupValidLaunchSites"&&HarmonyLib.Harmony.Prefix.Name=="BeforeLaunchSiteList","wrong hook");Assert(Registered.IsSetup,"startup not registered");new IslandAirfieldLoader().Awake();Assert(HarmonyLib.Harmony.PatchCalls==1,"duplicate patch");
        });
        Test("missing hook target leaves data alone and permits retry",()=>{HarmonyLib.AccessTools.SuppressMethod=true;new IslandAirfieldLoader().Awake();NoMutation("missing hook");HarmonyLib.AccessTools.SuppressMethod=false;new IslandAirfieldLoader().Awake();Assert(Registered.IsSetup,"no retry");});
        Test("hook exception leaves data alone and permits retry",()=>{HarmonyLib.Harmony.Throw=true;new IslandAirfieldLoader().Awake();NoMutation("hook exception");HarmonyLib.Harmony.Throw=false;new IslandAirfieldLoader().Awake();Assert(Registered.IsSetup,"no retry");});
        Test("prefix registers before career SPH enumeration",()=>{new IslandAirfieldLoader().Awake();EditorDriver.Career=true;HarmonyLib.Harmony.Prefix.Invoke(null,null);EditorDriver.setupValidLaunchSites();Assert(EditorDriver.Valid.SequenceEqual(new[]{"Island_Airfield"}),"career airport absent");EditorDriver.editorFacility=EditorFacility.VAB;EditorDriver.setupValidLaunchSites();Assert(EditorDriver.Valid.Count==0,"VAB incorrectly offered airport");});
        Test("first registration uses actual PQS name and fresh native objects",()=>{Assert(Ensure(),"failed");var r=Registered;Assert(r!=stock&&r.spawnPoints!=stock.spawnPoints&&r.spawnPoints[0]!=stock.spawnPoints[0],"not fresh");Assert(r.pqsName=="MarsPQS"&&r.Body==home&&r.pqsCity==city&&r.launchSiteTransform==city.transform,"wrong binding");Assert(r.spawnPoints[0].GetSpawnPointTransform()==spawn&&city.launchSite==r,"wrong spawn");Assert(stock.pqsName=="Kerbin"&&stock.BundleName=="","stock mutated");});
        Test("repeated refresh and simulated save change are idempotent",()=>{Assert(Ensure(),"first");var r=Registered;int count=LaunchSite.SetupCalls;for(int i=0;i<6;i++)IslandAirfieldLaunchFix.BeforeLaunchSiteList();Assert(Registered==r&&LaunchSite.SetupCalls==count,"recreated on refresh");});
        Test("missing body and non-Mars home cannot mutate airport",()=>{FlightGlobals.Home=null;Assert(!Ensure(),"null home");FlightGlobals.Home=home;home.name="Kerbin";Assert(!Ensure(),"wrong home");home.name="Mars";home.isHomeWorld=false;Assert(!Ensure(),"nonhome");NoMutation("invalid home");});
        Test("missing PQS system or stock arrays is safe",()=>{home.pqsController=null;Assert(!Ensure(),"null pqs");home.pqsController=pqs;var system=PSystemSetup.Instance;PSystemSetup.Instance=null;Assert(!Ensure(),"null system");PSystemSetup.Instance=system;system.StockLaunchSites=null;Assert(!Ensure(),"null stocks");NoMutation("missing resources");});
        Test("missing airport fails closed",()=>{pqs.Cities.Clear();Assert(!Ensure(),"missing city");NoMutation("missing city");});
        Test("foreign sphere City does not match",()=>{city.sphere=new PQS();Assert(!Ensure(),"foreign sphere accepted");NoMutation("foreign sphere");});
        Test("duplicate City objects fail closed",()=>{pqs.Cities.Add(new PQSCity{gameObject=new UnityEngine.GameObject("IslandAirfield"),sphere=pqs,celestialBody=home});Assert(!Ensure(),"duplicate city accepted");NoMutation("duplicate City");});
        Test("detached City fails closed",()=>{city.transform.SetParent(null);Assert(!Ensure(),"detached accepted");NoMutation("detached City");});
        Test("nested City path is bound correctly",()=>{var folder=new UnityEngine.GameObject("Cities").transform;folder.SetParent(pqs.transform);city.transform.SetParent(folder);Assert(Ensure(),"nested failed");Assert(Registered.launchSiteTransformURL=="Cities/IslandAirfield","wrong path");});
        Test("missing SpawnPoint does not register",()=>{spawn.SetParent(null);Assert(!Ensure(),"missing spawn accepted");NoMutation("missing spawn");});
        Test("malformed spawn definitions fail closed",()=>{stock.spawnPoints=null;Assert(!Ensure(),"null spawn array");stock.spawnPoints=new LaunchSite.SpawnPoint[1];Assert(!Ensure(),"null spawn");stock.spawnPoints=new[]{new LaunchSite.SpawnPoint{name="wrong",spawnTransformURL="SpawnPoint"}};Assert(!Ensure(),"wrong name");stock.spawnPoints[0].name="Island_Airfield";stock.spawnPoints[0].spawnTransformURL="Other";Assert(!Ensure(),"wrong path");NoMutation("bad spawn");});
        Test("ambiguous stock definitions fail closed",()=>{PSystemSetup.Instance.StockLaunchSites=new[]{stock,stock};Assert(!Ensure(),"duplicate stock accepted");NoMutation("duplicate stock");});
        Test("foreign bundle and wrong stock label are untouched",()=>{stock.BundleName="makinghistory_assets";Assert(!Ensure(),"foreign bundle accepted");stock.BundleName="";stock.launchSiteName="other";Assert(!Ensure(),"wrong label accepted");NoMutation("foreign definition");});
        Test("duplicate active entries are untouched",()=>{PSystemSetup.Instance.LaunchSites.Add(stock);PSystemSetup.Instance.LaunchSites.Add(stock);Assert(!Ensure(),"duplicates changed");Assert(PSystemSetup.Instance.LaunchSites.Count==2&&city.launchSite==null,"duplicate list changed");});
        Test("incompatible third-party owner is not replaced",()=>{var other=new LaunchSite(stock.name,"Elsewhere",stock.launchSiteName,stock.spawnPoints,"Elsewhere",EditorFacility.SPH);PSystemSetup.Instance.LaunchSites.Add(other);Assert(!Ensure(),"third-party accepted");Assert(Registered==other&&city.launchSite==null,"third-party changed");});
        Test("failed original active stock entry is replaced once",()=>{PSystemSetup.Instance.LaunchSites.Add(stock);Assert(Ensure(),"original replacement failed");Assert(Registered!=stock&&PSystemSetup.Instance.StockLaunchSites[0]==stock,"original not kept");});
        Test("fresh replacement does not inherit stale body or spawn coordinates",()=>{
            stock.pqsName=pqs.name;Assert(stock.Setup(city,new[]{pqs}),"precondition");Assert(stock.Body==home&&stock.spawnPoints[0].GetSpawnPointTransform()==spawn,"cache precondition");stock.spawnPoints[0].latlonaltSet=true;stock.spawnPoints[0].latitude=-80;
            var newHome=new CelestialBody{name="Mars",isHomeWorld=true,pqsController=pqs};FlightGlobals.Home=newHome;city.celestialBody=newHome;
            Assert(Ensure(),"stale refresh failed");Assert(Registered.Body==newHome&&Registered.spawnPoints[0].latitude!=-80,"stale cache copied");CheckCoordinates(Registered,25.91098361,-64.06579869,116);
        });
        Test("owned entry rebinds when PQS City is replaced",()=>{Assert(Ensure(),"first");var first=Registered;var next=new PQSCity{gameObject=new UnityEngine.GameObject("IslandAirfield"),sphere=pqs,celestialBody=home};city.transform.SetParent(null);next.transform.SetParent(pqs.transform);spawn=new UnityEngine.GameObject("SpawnPoint").transform;spawn.SetParent(next.transform);spawn.position=PositionAt(25.91098361,-64.06579869,116);pqs.Cities.Clear();pqs.Cities.Add(next);city=next;Assert(Ensure(),"rebind");Assert(Registered!=first&&Registered.pqsCity==next&&Registered.spawnPoints[0].GetSpawnPointTransform()==spawn,"stale owned entry");CheckCoordinates(Registered,25.91098361,-64.06579869,116);});
        Test("Setup failure leaves active list and City untouched then retries",()=>{LaunchSite.SetupFails=true;Assert(!Ensure(),"false Setup accepted");NoMutation("false Setup");LaunchSite.SetupFails=false;Assert(Ensure(),"no retry");});
        Test("Setup exception leaves active list and City untouched then retries",()=>{LaunchSite.SetupThrows=true;Assert(!Ensure(),"exception escaped");NoMutation("Setup exception");LaunchSite.SetupThrows=false;Assert(Ensure(),"no retry");});
        Test("already bound stock with empty bundle becomes career eligible without rebuild",()=>{stock.pqsName=pqs.name;Assert(stock.Setup(city,new[]{pqs}),"precondition");PSystemSetup.Instance.LaunchSites.Add(stock);EditorDriver.Career=true;EditorDriver.setupValidLaunchSites();Assert(EditorDriver.Valid.Count==0,"mock empty-bundle rule wrong");int count=LaunchSite.SetupCalls;Assert(Ensure(),"existing binding rejected");EditorDriver.setupValidLaunchSites();Assert(Registered==stock&&LaunchSite.SetupCalls==count&&stock.BundleName=="stock"&&EditorDriver.Valid.Contains(stock.name),"career not enabled");});
        Test("readiness failure at menu retries on editor prefix",()=>{spawn.SetParent(null);new IslandAirfieldLoader().Awake();NoMutation("missing startup spawn");spawn.SetParent(city.transform);HarmonyLib.Harmony.Prefix.Invoke(null,null);Assert(Registered.IsSetup,"prefix did not retry");});
        Test("first registration populates waypoint coordinates before any launch",()=>{Assert(Ensure(),"first registration failed");CheckCoordinates(Registered,25.91098361,-64.06579869,116);Assert(LaunchSite.CoordinateSamples==1,"coordinates not sampled once");Assert(stock.spawnPoints[0].latitude==0&&!stock.spawnPoints[0].latlonaltSet,"changed source metadata");});
        Test("invalid NaN coordinates are rejected without publishing a site",()=>{spawn.position=new Vector3d(double.NaN,0,0);Assert(!Ensure(),"NaN coordinates accepted");NoMutation("NaN coordinates");spawn.position=PositionAt(25.91098361,-64.06579869,116);Assert(Ensure(),"not retried after valid coordinates");CheckCoordinates(Registered,25.91098361,-64.06579869,116);});
        Test("infinite altitude is rejected without publishing a site",()=>{spawn.position=new Vector3d(double.PositiveInfinity,0,0);Assert(!Ensure(),"infinite altitude accepted");NoMutation("infinite altitude");});
        Test("unready coordinate sampling defers registration",()=>{LaunchSite.CoordinateSampleUnavailable=true;Assert(!Ensure(),"unready coordinates accepted");NoMutation("unready coordinates");LaunchSite.CoordinateSampleUnavailable=false;Assert(Ensure(),"not retried");CheckCoordinates(Registered,25.91098361,-64.06579869,116);});
        Test("coordinate sampling exception does not publish partial state",()=>{LaunchSite.CoordinateSampleThrows=true;Assert(!Ensure(),"sampling exception escaped");NoMutation("sampling exception");LaunchSite.CoordinateSampleThrows=false;Assert(Ensure(),"no retry after sampling exception");});
        Test("repeated refresh resamples waypoint coordinates without duplicate registration",()=>{Assert(Ensure(),"first");var r=Registered;int setups=LaunchSite.SetupCalls;spawn.position=PositionAt(25.92,-64.07,117);Assert(Ensure(),"refresh");Assert(Registered==r&&LaunchSite.SetupCalls==setups,"refresh recreated site");CheckCoordinates(Registered,25.92,-64.07,117);Assert(LaunchSite.CoordinateSamples==2,"bound path did not resample");});
        Test("already bound native site samples coordinates before career enablement",()=>{stock.pqsName=pqs.name;Assert(stock.Setup(city,new[]{pqs}),"precondition");PSystemSetup.Instance.LaunchSites.Add(stock);Assert(!stock.spawnPoints[0].latlonaltSet,"precondition coords");Assert(Ensure(),"ready native failed");Assert(Registered==stock&&stock.BundleName=="stock","not enabled");CheckCoordinates(stock,25.91098361,-64.06579869,116);});
        Test("unready native site is not newly enabled for career",()=>{stock.pqsName=pqs.name;Assert(stock.Setup(city,new[]{pqs}),"precondition");PSystemSetup.Instance.LaunchSites.Add(stock);LaunchSite.CoordinateSampleUnavailable=true;Assert(!Ensure(),"unready native accepted");Assert(stock.BundleName==""&&city.launchSite==null,"unready native enabled");EditorDriver.Career=true;EditorDriver.setupValidLaunchSites();Assert(EditorDriver.Valid.Count==0,"unready native listed in career");});
        var report=new {passed=Passed.Count,tests=Passed,actualSource="../Source/IslandAirfieldLaunchFix.cs",nativeRuntimeTest=false,limitations="Host stand-ins cover registration/state transitions, not Harmony detours or Unity launch placement."};
        if(args.Length>0)System.IO.File.WriteAllText(args[0],JsonSerializer.Serialize(report,new JsonSerializerOptions{WriteIndented=true})+"\n");
        Console.WriteLine("Passed "+Passed.Count+" registration simulations; not an in-game launch test.");
    }
}
