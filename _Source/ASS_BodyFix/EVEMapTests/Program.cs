using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using ASSBodyFix;

namespace UnityEngine
{
    public class MonoBehaviour { }
    public struct Vector3 { public float x,y,z; public Vector3(float a,float b,float c){x=a;y=b;z=c;} }
    public class Material
    {
        public int Parting=1, IntWrites, VectorWrites;
        public float Opacity=0.75f;
        public Vector3 MousePosition=new Vector3(13,14,15);
        public void SetInt(string name,int value) { if(name!="mapViewParting")throw new Exception(name);Parting=value;IntWrites++; }
        public void SetVector(string name,Vector3 value) { if(name!="scaledMouseCloudIntersect")throw new Exception(name);MousePosition=value;VectorWrites++; }
    }
    public static class Debug
    {
        public static readonly List<string> Messages=new List<string>();
        public static void Log(object value)=>Messages.Add(value.ToString());
        public static void LogWarning(object value)=>Messages.Add(value.ToString());
    }
}
public sealed class KSPAddon : Attribute
{
    public enum Startup { MainMenu=2 }
    public Startup startup; public bool once;
    public KSPAddon(Startup startup,bool once){this.startup=startup;this.once=once;}
}
public sealed class ConfigNode
{
    public readonly Dictionary<string,string> Values=new Dictionary<string,string>();
    public string GetValue(string name)=>Values.TryGetValue(name,out string value)?value:null;
}
public sealed class GameDatabase
{
    public static GameDatabase Instance;
    public ConfigNode[] Nodes=Array.Empty<ConfigNode>();
    public ConfigNode[] GetConfigNodes(string name)
    { if(name!="ASS_BODYFIX_EVE")throw new Exception("Unexpected config lookup");return Nodes; }
}
namespace HarmonyLib
{
    public static class AccessTools
    {
        public static Type ResolvedType;
        public static Type VolumeType, QualityType, LegacyType;
        public static bool MissingMethod;
        public static int TypeLookups;
        public static string TypeName;
        public static readonly List<string> TypeRequests=new List<string>();
        public static Type TypeByName(string name)
        {
            TypeName=name;TypeLookups++;TypeRequests.Add(name);
            if(name=="Atmosphere.Clouds2D")return ResolvedType;
            if(name=="Atmosphere.CloudsRaymarchedVolume")return VolumeType;
            if(name=="Atmosphere.RaymarchedCloudsQualityManager")return QualityType;
            if(name=="Atmosphere.CloudsVolume")return LegacyType;
            throw new Exception("Unexpected type lookup: "+name);
        }
        public static MethodInfo Method(Type type,string name,Type[] args)=>MissingMethod?null:
            type.GetMethod(name,BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance|BindingFlags.Static,null,args,null);
    }
    public sealed class HarmonyMethod
    {
        public MethodInfo method;
        public HarmonyMethod(Type type,string name){method=type.GetMethod(name,BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Static);}
    }
    public sealed class Harmony
    {
        public static int Attempts, Patches, Unpatches;
        public static bool Fail;
        public static string LastId, UnpatchId;
        public static MethodInfo Target, Prefix;
        public Harmony(string id){LastId=id;}
        public void Patch(MethodInfo target,HarmonyMethod prefix)
        {
            Attempts++;
            // Record a partial patch before failure, to exercise explicit cleanup.
            Target=target;Prefix=prefix.method;
            if(Fail)throw new InvalidOperationException("simulated Harmony installation failure");
            Patches++;
        }
        public void UnpatchAll(string id){Unpatches++;UnpatchId=id;Target=null;Prefix=null;}
    }
}
namespace Atmosphere
{
    public sealed class CloudsRaymarchedVolume { }
    public sealed class RaymarchedCloudsQualityManager { }
    public sealed class CloudsVolume { }
    public sealed class Clouds2D
    {
        // Host representation of the inspected EVE helper IL. This is a contract
        // fixture, not a Unity renderer or a real Harmony detour.
        private void SetMapViewPartingShaderProperties(UnityEngine.Material material,int parting,UnityEngine.Vector3 point)
        {
            material.SetInt("mapViewParting",parting);
            if(parting==1)material.SetVector("scaledMouseCloudIntersect",point);
        }
        public void InvokeOriginal(UnityEngine.Material material,int parting,UnityEngine.Vector3 point)
            =>SetMapViewPartingShaderProperties(material,parting,point);
    }
    public sealed class StaticApi
    {
        private static void SetMapViewPartingShaderProperties(UnityEngine.Material material,int parting,UnityEngine.Vector3 point) { }
    }
    public sealed class WrongReturnApi
    {
        private int SetMapViewPartingShaderProperties(UnityEngine.Material material,int parting,UnityEngine.Vector3 point)=>parting;
    }
    public sealed class WrongArgumentApi
    {
        private void SetMapViewPartingShaderProperties(UnityEngine.Material material,float parting,UnityEngine.Vector3 point) { }
    }
}
internal static class Program
{
    private static readonly List<string> Passed=new List<string>();
    private static readonly BindingFlags Hidden=BindingFlags.Static|BindingFlags.NonPublic;
    private static void Require(bool condition,string message){if(!condition)throw new Exception(message);}
    private static void Reset()
    {
        typeof(EVEMapCloudFix).GetField("installed",Hidden).SetValue(null,false);
        GameDatabase.Instance=new GameDatabase();
        HarmonyLib.AccessTools.ResolvedType=typeof(Atmosphere.Clouds2D);
        HarmonyLib.AccessTools.VolumeType=typeof(Atmosphere.CloudsRaymarchedVolume);
        HarmonyLib.AccessTools.QualityType=typeof(Atmosphere.RaymarchedCloudsQualityManager);
        HarmonyLib.AccessTools.LegacyType=null;HarmonyLib.AccessTools.TypeRequests.Clear();
        HarmonyLib.AccessTools.MissingMethod=false;HarmonyLib.AccessTools.TypeLookups=0;HarmonyLib.AccessTools.TypeName=null;
        HarmonyLib.Harmony.Attempts=0;HarmonyLib.Harmony.Patches=0;HarmonyLib.Harmony.Unpatches=0;
        HarmonyLib.Harmony.Fail=false;HarmonyLib.Harmony.LastId=null;HarmonyLib.Harmony.UnpatchId=null;
        HarmonyLib.Harmony.Target=null;HarmonyLib.Harmony.Prefix=null;UnityEngine.Debug.Messages.Clear();
    }
    private static ConfigNode Node(string value=null)
    {var node=new ConfigNode();if(value!=null)node.Values["disableMapCloudParting"]=value;return node;}
    private static void Run(string name,Action action)
    {Reset();action();Passed.Add(name);Console.WriteLine("PASS "+name);}
    private static void InvokePatched(UnityEngine.Material material,int state)
    {
        object[] prefixArgs={state};
        HarmonyLib.Harmony.Prefix.Invoke(null,prefixArgs);
        var clouds=new Atmosphere.Clouds2D();
        HarmonyLib.Harmony.Target.Invoke(clouds,new object[]{material,(int)prefixArgs[0],new UnityEngine.Vector3(91,92,93)});
    }
    public static void Main(string[] args)
    {
        Run("MainMenu once addon uses optional runtime type lookup",()=>{
            var addon=(KSPAddon)Attribute.GetCustomAttribute(typeof(EVEMapCloudFix),typeof(KSPAddon));
            Require(addon.startup==KSPAddon.Startup.MainMenu&&addon.once,"Incorrect addon lifecycle");
            Require(!typeof(EVEMapCloudFix).Assembly.GetReferencedAssemblies().Any(a=>a.Name=="Atmosphere"),"Hard EVE assembly dependency");
        });
        Run("missing settings use the requested default and valid true enables",()=>{
            GameDatabase.Instance=null;Require(EVEMapCloudFix.Requested(),"Null database default");
            GameDatabase.Instance=new GameDatabase();Require(EVEMapCloudFix.Requested(),"Missing node default");
            GameDatabase.Instance.Nodes=new[]{Node()};Require(EVEMapCloudFix.Requested(),"Missing value default");
            GameDatabase.Instance.Nodes=new[]{Node("True")};Require(EVEMapCloudFix.Requested(),"True value");
        });
        Run("false malformed and duplicate configuration fail closed",()=>{
            foreach(ConfigNode[] nodes in new[]{new[]{Node("false")},new[]{Node("invalid")},new[]{Node("true"),Node("true")}})
            {
                GameDatabase.Instance.Nodes=nodes;new EVEMapCloudFix().Awake();
                Require(HarmonyLib.Harmony.Patches==0&&HarmonyLib.AccessTools.TypeLookups==0,"Disabled or malformed config performed lookup/patch");
            }
        });
        Run("absent EVE is harmless and a later available type can initialize",()=>{
            HarmonyLib.AccessTools.ResolvedType=null;new EVEMapCloudFix().Awake();
            Require(HarmonyLib.Harmony.Attempts==0,"Absent EVE was patched");
            HarmonyLib.AccessTools.ResolvedType=typeof(Atmosphere.Clouds2D);new EVEMapCloudFix().Awake();
            Require(HarmonyLib.Harmony.Patches==1,"Absent dependency permanently blocked later initialization");
        });
        Run("ordinary EVE Clouds2D without raymarched engine is untouched",()=>{
            HarmonyLib.AccessTools.VolumeType=null;HarmonyLib.AccessTools.QualityType=null;
            new EVEMapCloudFix().Awake();
            Require(HarmonyLib.Harmony.Attempts==0,"Ordinary EVE incorrectly received raymarched compatibility hook");
        });
        Run("legacy particle volume is not accepted as the raymarched engine",()=>{
            HarmonyLib.AccessTools.VolumeType=null;HarmonyLib.AccessTools.QualityType=null;
            HarmonyLib.AccessTools.LegacyType=typeof(Atmosphere.CloudsVolume);
            new EVEMapCloudFix().Awake();
            Require(HarmonyLib.Harmony.Attempts==0,"Legacy particles incorrectly identified as raymarched clouds");
            Require(!HarmonyLib.AccessTools.TypeRequests.Contains("Atmosphere.CloudsVolume"),"Legacy marker used for build identification");
        });
        Run("missing raymarched quality manager fails closed",()=>{
            HarmonyLib.AccessTools.QualityType=null;new EVEMapCloudFix().Awake();
            Require(HarmonyLib.Harmony.Attempts==0,"Incomplete raymarched API was accepted");
        });
        Run("raymarched marker types from another assembly fail closed",()=>{
            HarmonyLib.AccessTools.VolumeType=typeof(string);new EVEMapCloudFix().Awake();
            Require(HarmonyLib.Harmony.Attempts==0,"Foreign assembly volume type accepted");
            HarmonyLib.AccessTools.VolumeType=typeof(Atmosphere.CloudsRaymarchedVolume);
            HarmonyLib.AccessTools.QualityType=typeof(string);new EVEMapCloudFix().Awake();
            Require(HarmonyLib.Harmony.Attempts==0,"Foreign assembly quality type accepted");
        });
        Run("missing static wrong-return and wrong-argument helpers are rejected",()=>{
            HarmonyLib.AccessTools.MissingMethod=true;new EVEMapCloudFix().Awake();
            Require(HarmonyLib.Harmony.Attempts==0,"Missing helper accepted");
            HarmonyLib.AccessTools.MissingMethod=false;
            foreach(Type type in new[]{typeof(Atmosphere.StaticApi),typeof(Atmosphere.WrongReturnApi),typeof(Atmosphere.WrongArgumentApi)})
            {
                HarmonyLib.AccessTools.ResolvedType=type;new EVEMapCloudFix().Awake();
                Require(HarmonyLib.Harmony.Attempts==0,"Incompatible helper accepted: "+type.Name);
            }
        });
        Run("valid private helper installs exactly once with correct ref argument",()=>{
            new EVEMapCloudFix().Awake();new EVEMapCloudFix().Awake();
            Require(HarmonyLib.Harmony.Patches==1,"Repeated addon installed duplicate hook");
            Require(HarmonyLib.AccessTools.TypeRequests.SequenceEqual(new[]{"Atmosphere.Clouds2D","Atmosphere.CloudsRaymarchedVolume","Atmosphere.RaymarchedCloudsQualityManager"}),"Wrong EVE build detection");
            Require(HarmonyLib.Harmony.Target.IsPrivate&&!HarmonyLib.Harmony.Target.IsStatic,"Incorrect binding");
            ParameterInfo p=HarmonyLib.Harmony.Prefix.GetParameters().Single();
            Require(p.Name=="__1"&&p.ParameterType==typeof(int).MakeByRefType(),"Prefix did not bind the original second argument");
            Require(HarmonyLib.Harmony.Prefix.ReturnType==typeof(void),"Prefix might suppress the original helper");
        });
        Run("failed installation removes partial hook and permits clean retry",()=>{
            HarmonyLib.Harmony.Fail=true;new EVEMapCloudFix().Awake();
            Require(HarmonyLib.Harmony.Unpatches==1&&HarmonyLib.Harmony.Target==null,"Failure left partial patch");
            Require(HarmonyLib.Harmony.UnpatchId==HarmonyLib.Harmony.LastId,"Removed another owner's hooks");
            HarmonyLib.Harmony.Fail=false;new EVEMapCloudFix().Awake();
            Require(HarmonyLib.Harmony.Patches==1&&HarmonyLib.Harmony.Attempts==2,"Retry did not succeed");
        });
        Run("unpatched control enables map parting and sets cursor coordinates",()=>{
            var material=new UnityEngine.Material();
            new Atmosphere.Clouds2D().InvokeOriginal(material,1,new UnityEngine.Vector3(91,92,93));
            Require(material.Parting==1&&material.VectorWrites==1&&material.MousePosition.x==91,"Contract fixture is not exercising the EVE branch");
        });
        Run("cloud and shadow retain original writes while clearing enabled state",()=>{
            new EVEMapCloudFix().Awake();var cloud=new UnityEngine.Material();var shadow=new UnityEngine.Material();
            InvokePatched(cloud,1);InvokePatched(shadow,1);
            Require(cloud.Parting==0&&shadow.Parting==0,"Parting not disabled for both materials");
            Require(cloud.IntWrites==1&&shadow.IntWrites==1,"Original material setter was suppressed");
            Require(cloud.VectorWrites==0&&shadow.VectorWrites==0,"Cursor position still changed");
            Require(cloud.Opacity==0.75f&&shadow.Opacity==0.75f,"Unrelated material state changed");
        });
        Run("already disabled non-map path stays disabled without coordinate writes",()=>{
            new EVEMapCloudFix().Awake();var material=new UnityEngine.Material{Parting=0};
            InvokePatched(material,0);
            Require(material.Parting==0&&material.IntWrites==1&&material.VectorWrites==0,"Disabled branch regressed");
            Require(material.MousePosition.x==13&&material.MousePosition.y==14&&material.MousePosition.z==15,"Untouched cursor vector changed");
        });
        Run("successive frames keep coverage after an external stale enable",()=>{
            new EVEMapCloudFix().Awake();var material=new UnityEngine.Material();
            InvokePatched(material,1);material.Parting=1;InvokePatched(material,1);
            Require(material.Parting==0&&material.IntWrites==2,"Stale shader state survived next EVE helper call");
        });
        var source=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../Source/EVEMapCloudFix.cs"));
        var report=new {
            passed=Passed.Count,checks=Passed,actualSource=source,
            sourceSHA=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(source))).ToLowerInvariant(),
            nativeRuntimeTest=false,
            limitations="Real patch source is compiled with host stand-ins. The helper fixture follows inspected EVE IL, but native Harmony detours, Unity rendering and visual coverage require a KSP restart test."
        };
        string json=JsonSerializer.Serialize(report,new JsonSerializerOptions{WriteIndented=true})+"\n";
        if(args.Length>0){Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(args[0])));File.WriteAllText(args[0],json);}
        Console.WriteLine("Passed "+Passed.Count+" EVE map-parting simulations; not an in-game render test.");
    }
}
