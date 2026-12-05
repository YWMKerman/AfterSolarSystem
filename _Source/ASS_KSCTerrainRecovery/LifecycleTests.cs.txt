using System;
using System.Collections.Generic;
using System.Reflection;
using AfterSolarSystem.KSCTerrainRecovery;
namespace UnityEngine {
 public class Object { public string name = "object"; public int GetInstanceID()=>GetHashCode(); public static void Destroy(Object o){} }
 public class GameObject : Object {public bool activeInHierarchy=true;}
 public class Transform : Object {}
 public class MonoBehaviour : Object {public bool enabled=true; public GameObject gameObject=new GameObject();}
 public class Canvas : MonoBehaviour {}
 public static class Time {public static float realtimeSinceStartup;}
 public static class Debug {public static List<string> Logs=new List<string>(); public static void Log(object o)=>Logs.Add(o.ToString()); public static void LogWarning(object o)=>Logs.Add(o.ToString());}
}
public enum GameScenes {MAINMENU,SPACECENTER,FLIGHT,TRACKSTATION}
public class KSPAddon : Attribute {public enum Startup {EveryScene} public KSPAddon(Startup a,bool b){} }
public static class HighLogic {public static GameScenes LoadedScene;public static string SaveFolder;}
public class Event<T> {readonly List<Action<T>> callbacks=new List<Action<T>>(); public void Add(Action<T> a)=>callbacks.Add(a);public void Remove(Action<T> a)=>callbacks.Remove(a);public int Count=>callbacks.Count;public void Fire(T v){foreach(var a in callbacks.ToArray())a(v);}}
public static class GameEvents {public static Event<GameScenes> onGameSceneLoadRequested=new Event<GameScenes>();}
public class PQS : UnityEngine.MonoBehaviour {
 public bool isStarted=true,isAlive=true,isActive=true,isBuildingMaps,Throw;public int minLevel=2,maxLevel=10,Rebuilds; public double targetAltitude=3726.48; public object[] quads=new object[6]; public UnityEngine.Transform target=new UnityEngine.Transform();
 public void RebuildSphere(){++Rebuilds;if(Throw)throw new InvalidOperationException("simulated rebuild failure");}
}
public class CelestialBody : UnityEngine.Object {public bool isHomeWorld=true;public PQS pqsController=new PQS();}
public static class FlightGlobals {public static CelestialBody Home;public static CelestialBody GetHomeBody()=>Home;}
namespace KSP.UI {public class UIMasterController {public static UIMasterController Instance;public UnityEngine.Canvas mainCanvas=new UnityEngine.Canvas();}}
class Program {
 static readonly Type Plugin=typeof(KSCTerrainRecovery); static KSCTerrainRecovery current; static int passed;
 static void Call(object o,string m)=>Plugin.GetMethod(m,BindingFlags.Instance|BindingFlags.NonPublic).Invoke(o,null);
 static void Assert(bool b,string m){if(!b)throw new Exception(m);}
 static void Reset(){if(current!=null)Call(current,"OnDestroy");current=null;Plugin.GetField("lastGameplaySave",BindingFlags.Static|BindingFlags.NonPublic).SetValue(null,null);GameEvents.onGameSceneLoadRequested=new Event<GameScenes>();UnityEngine.Debug.Logs.Clear();UnityEngine.Time.realtimeSinceStartup=0;FlightGlobals.Home=new CelestialBody{name="Mars"};KSP.UI.UIMasterController.Instance=new KSP.UI.UIMasterController();}
 static void Scene(GameScenes scene,string save){if(current!=null)Call(current,"OnDestroy");HighLogic.LoadedScene=scene;HighLogic.SaveFolder=save;current=new KSCTerrainRecovery();Call(current,"Awake");}
 static void Tick(float t){UnityEngine.Time.realtimeSinceStartup=t;Call(current,"Update");}
 static void Arm(){Scene(GameScenes.FLIGHT,"A");Scene(GameScenes.MAINMENU,"A");Scene(GameScenes.SPACECENTER,"B");}
 static void Test(string name,Action f){Reset();f();++passed;Console.WriteLine("PASS "+name);}
 static void Main(){
 Test("fresh startup does not arm",()=>{Scene(GameScenes.SPACECENTER,"A");Tick(50);Tick(100);Assert(FlightGlobals.Home.pqsController.Rebuilds==0,"rebuilt initial save");Assert(GameEvents.onGameSceneLoadRequested.Count==0,"subscribed initial save");});
 Test("same-save flight return does not arm",()=>{Scene(GameScenes.SPACECENTER,"A");Scene(GameScenes.FLIGHT,"A");Scene(GameScenes.SPACECENTER,"A");Tick(50);Assert(FlightGlobals.Home.pqsController.Rebuilds==0,"rebuilt same save");});
 Test("cross-save KSC rebuilds once at 50s",()=>{Arm();Tick(44);Tick(45);Tick(49.9f);Assert(FlightGlobals.Home.pqsController.Rebuilds==0,"too early");Tick(50);Tick(100);Tick(149);Assert(FlightGlobals.Home.pqsController.Rebuilds==1,"wrong attempt count");Assert(GameEvents.onGameSceneLoadRequested.Count==0,"event leak after rebuild");});
 Test("not-ready times out",()=>{Arm();FlightGlobals.Home.pqsController.isAlive=false;Tick(45);Tick(149);Tick(150);FlightGlobals.Home.pqsController.isAlive=true;Tick(160);Assert(FlightGlobals.Home.pqsController.Rebuilds==0,"rebuilt after timeout");Assert(GameEvents.onGameSceneLoadRequested.Count==0,"event leak on timeout");});
 Test("scene request cancels",()=>{Arm();Tick(45);GameEvents.onGameSceneLoadRequested.Fire(GameScenes.FLIGHT);Tick(50);Assert(FlightGlobals.Home.pqsController.Rebuilds==0,"rebuilt during departure");Assert(GameEvents.onGameSceneLoadRequested.Count==0,"event leak on scene request");});
 Test("save change cancels",()=>{Arm();Tick(45);HighLogic.SaveFolder="C";Tick(50);Assert(FlightGlobals.Home.pqsController.Rebuilds==0,"rebuilt wrong save");Assert(GameEvents.onGameSceneLoadRequested.Count==0,"event leak on save change");});
 Test("rebuild exception is not retried",()=>{Arm();FlightGlobals.Home.pqsController.Throw=true;Tick(45);Tick(50);Tick(100);Assert(FlightGlobals.Home.pqsController.Rebuilds==1,"retried failed rebuild");Assert(GameEvents.onGameSceneLoadRequested.Count==0,"event leak on exception");});
 Test("target change restarts stability timer",()=>{Arm();Tick(45);FlightGlobals.Home.pqsController.target=new UnityEngine.Transform();Tick(48);Tick(50);Assert(FlightGlobals.Home.pqsController.Rebuilds==0,"ignored target change");Tick(53);Assert(FlightGlobals.Home.pqsController.Rebuilds==1,"never rebuilt stable target");});
 Test("hidden UI delays until visible and stable",()=>{Arm();KSP.UI.UIMasterController.Instance.mainCanvas.enabled=false;Tick(45);Tick(50);KSP.UI.UIMasterController.Instance.mainCanvas.enabled=true;Tick(60);Tick(64);Assert(FlightGlobals.Home.pqsController.Rebuilds==0,"ignored UI stability");Tick(65);Assert(FlightGlobals.Home.pqsController.Rebuilds==1,"failed visible UI");});
 Test("non-Mars home world is skipped",()=>{Arm();FlightGlobals.Home.name="Kerbin";Tick(45);Tick(100);Assert(FlightGlobals.Home.pqsController.Rebuilds==0,"rebuilt another body");Assert(GameEvents.onGameSceneLoadRequested.Count==0,"event leak on wrong home world");});
 Test("disable cancels and unsubscribes",()=>{Arm();Tick(45);Call(current,"OnDisable");Tick(50);Assert(FlightGlobals.Home.pqsController.Rebuilds==0,"rebuilt disabled component");Assert(GameEvents.onGameSceneLoadRequested.Count==0,"event leak on disable");});
 Test("map export suppresses rebuild",()=>{Arm();FlightGlobals.Home.pqsController.isBuildingMaps=true;Tick(45);Tick(50);Assert(FlightGlobals.Home.pqsController.Rebuilds==0,"rebuilt during map export");FlightGlobals.Home.pqsController.isBuildingMaps=false;Tick(60);Tick(65);Assert(FlightGlobals.Home.pqsController.Rebuilds==1,"failed after map export ended");});
 Console.WriteLine("Passed "+passed+" lifecycle simulations; not an in-game terrain test.");
 }
}
