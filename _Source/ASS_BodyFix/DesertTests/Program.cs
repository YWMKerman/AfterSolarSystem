using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using ASSBodyFix;
using UnityEngine;

class Program
{
    static readonly BindingFlags PrivateStatic=BindingFlags.Static|BindingFlags.NonPublic;
    static readonly List<string> Passed=new List<string>();
    static CelestialBody home;static PQS pqs;static PQSCity2 air, pad, grounds;static PQSMod_FlattenArea flatten;
    static LaunchSite airport,launchpad,island;
    const double TargetLat=-41.75,TargetLon=99.2,TargetAlt=594;
    static void Assert(bool value,string message) { if(!value)throw new Exception(message); }
    static void Near(double actual,double expected,double tolerance,string message)
    { Assert(double.IsFinite(actual)&&Math.Abs(actual-expected)<=tolerance,message+": actual="+actual+", expected="+expected); }
    static double Wrap(double angle)=>((angle+180)%360+360)%360-180;
    static double Arc(double lat1,double lon1,double lat2,double lon2,double radius)
    {
        double r=Math.PI/180,dlat=(lat2-lat1)*r,dlon=(lon2-lon1)*r;
        double h=Math.Pow(Math.Sin(dlat/2),2)+Math.Cos(lat1*r)*Math.Cos(lat2*r)*Math.Pow(Math.Sin(dlon/2),2);
        return 2*radius*Math.Asin(Math.Sqrt(h));
    }
    static Vector3d Position(double lat,double lon,double alt)
    {
        lat*=Math.PI/180;lon*=Math.PI/180;double radius=home.Radius+alt;
        return new Vector3d(radius*Math.Cos(lat)*Math.Cos(lon),radius*Math.Sin(lat),radius*Math.Cos(lat)*Math.Sin(lon));
    }
    static PQSCity2 City(string name,double lat,double lon,double offset,double rotation)
    {
        var go=new GameObject(name);go.transform.SetParent(pqs.transform);
        return go.Add(new PQSCity2{sphere=pqs,celestialBody=home,lat=lat,lon=lon,alt=820,snapHeightOffset=offset,snapToSurface=true,rotation=rotation});
    }
    static LaunchSite Site(string name,string label,EditorFacility facility,string spawn)
    {
        return new LaunchSite(name,"Kerbin",label,new[]{new LaunchSite.SpawnPoint{name=name,spawnTransformURL=spawn}},name,facility)
        {BundleName="makinghistory_assets",prefabPath="Assets/Expansions/Missions/Scenery/"+name+".prefab",additionalprefabPaths=name=="Desert_Launch_Site"?new[]{"Assets/Expansions/Missions/Scenery/Desert_GroundObjects.prefab"}:Array.Empty<string>(),requiresPOIVisit=true,nodeType=SiteType.LaunchSite,poiName="stock-dlc-poi"};
    }
    static void Child(Transform root,string path,Vector3d position)
    {
        foreach(string part in path.Split('/'))
        {
            var next=root.Find(part);if(next==null){next=new GameObject(part).transform;next.SetParent(root);}root=next;
        }
        root.position=position;
    }
    static void Reset()
    {
        typeof(DesertLaunchSitesLoader).GetField("installed",PrivateStatic).SetValue(null,false);
        typeof(DesertLaunchSitesFix).GetField("lastWarning",PrivateStatic).SetValue(null,null);
        HarmonyLib.AccessTools.SuppressedMethod=null;HarmonyLib.Harmony.FailAtPatch=0;HarmonyLib.Harmony.PatchCalls=0;HarmonyLib.Harmony.UnpatchCalls=0;HarmonyLib.Harmony.Hooks.Clear();
        ((Dictionary<LaunchSite,string>)typeof(DesertLaunchSitesFix).GetField("SelectedSites",PrivateStatic).GetValue(null)).Clear();
        ((HashSet<LaunchSite>)typeof(DesertLaunchSitesFix).GetField("PreparedSites",PrivateStatic).GetValue(null)).Clear();
        Debug.Logs.Clear();LaunchSite.SetupCalls=0;LaunchSite.SetupFails=false;LaunchSite.SetupThrows=false;LaunchSite.CoordinateSamples=0;LaunchSite.CoordinateSampleUnavailable=false;LaunchSite.CoordinateSampleThrows=false;
        home=new CelestialBody{name="Mars",isHomeWorld=true};pqs=new GameObject("MarsPQS").Add(new PQS());home.pqsController=pqs;FlightGlobals.Home=home;
        air=City("Desert_Airfield",-6.52,-144.04,2.8,-125);air.transform.localScale=new Vector3d(1,1,.750000119);
        var model=new GameObject("Model").transform;model.SetParent(air.transform);model.localPosition=new Vector3d(0,-2.4,0);
        pad=City("Desert_Launch_Site",-6.56,-143.95,2.5,54);grounds=City("Desert_GroundObjects",-6.56,-143.95,0,54);
        flatten=air.gameObject.Add(new PQSMod_FlattenArea{bodyName="Kerbin",lat=-6.56,lon=-144.04,alt=820,flattenTo=820,innerRadius=2000,outerRadius=4500,order=99999,removeScatter=true,useLatLon=true,smoothStart=0,smoothEnd=0});
        airport=Site("Desert_Airfield","#autoLOC_8002114",EditorFacility.SPH,"Model/End27/SpawnPoint");
        launchpad=Site("Desert_Launch_Site","#autoLOC_8002113",EditorFacility.VAB,"SpawnPoint");
        island=new LaunchSite("Island_Airfield","Kerbin","#autoLOC_8006102",Array.Empty<LaunchSite.SpawnPoint>(),"IslandAirfield",EditorFacility.SPH){BundleName=""};
        Child(air.transform,airport.spawnPoints[0].spawnTransformURL,Position(TargetLat,TargetLon,594.37149));
        Child(pad.transform,launchpad.spawnPoints[0].spawnTransformURL,Position(-41.75710887874045,99.22130297127467,596.5));
        PSystemSetup.Instance=new PSystemSetup{StockLaunchSites=new[]{airport,launchpad,island}};
        GameDatabase.Instance=new GameDatabase();HighLogic.CurrentGame=new Game{Mode=Game.Modes.SANDBOX};
        Expansions.ExpansionsLoader.Installed=true;Expansions.ExpansionsLoader.LastRequested=null;
        EditorDriver.editorFacility=EditorFacility.SPH;EditorDriver.ValidLaunchSites=new List<string>();
    }
    static void Config(params (string key,string value)[] values)
    { var node=new ConfigNode();foreach(var pair in values)node.AddValue(pair.key,pair.value);GameDatabase.Instance.Nodes=new[]{node}; }
    static bool Prefix(LaunchSite site,PQSCity2 city)
    {bool result=true;bool allow=DesertLaunchSitesFix.BeforeSiteSetup(site,city,new[]{pqs},ref result);Assert(allow||!result,"blocked setup did not return false result");return allow;}
    static void Prepare()
    {
        DesertLaunchSitesFix.BeforeStockSetup(PSystemSetup.Instance);Prefix(airport,air);Prefix(launchpad,pad);
        DesertLaunchSitesFix.AfterAdditionalPrefabs(true,launchpad,pqs.gameObject);
    }
    static void BindSites()
    {
        Prepare();Assert(airport.Setup(air,new[]{pqs}),"native airport setup failed");Assert(launchpad.Setup(pad,new[]{pqs}),"native pad setup failed");
        PSystemSetup.Instance.LaunchSites.Add(airport);PSystemSetup.Instance.LaunchSites.Add(launchpad);
    }
    static void NativeUnmoved()
    { Near(air.lat,-6.52,0,"airfield moved");Near(pad.lat,-6.56,0,"pad moved");Near(grounds.lat,-6.56,0,"ground objects moved");Near(flatten.flattenTo,820,0,"flatten changed"); }
    static void Test(string name,Action test)
    { Reset();test();Passed.Add(name);Console.WriteLine("PASS "+name); }
    static void Main(string[] args)
    {
        Test("Instantly addon hooks stock setup before asset binding and editor after enumeration",()=>{
            var a=(KSPAddon)Attribute.GetCustomAttribute(typeof(DesertLaunchSitesLoader),typeof(KSPAddon));Assert(a.once&&a.startup==KSPAddon.Startup.Instantly,"wrong startup");
            new DesertLaunchSitesLoader().Awake();Assert(HarmonyLib.Harmony.Hooks.Count==4,"missing hooks");
            Assert(HarmonyLib.Harmony.Hooks.Single(h=>h.target.Name=="SetupLaunchSites").prefix.Name=="BeforeStockSetup","wrong setup hook");
            Assert(HarmonyLib.Harmony.Hooks.Single(h=>h.target.Name=="Setup").prefix.Name=="BeforeSiteSetup","wrong binding hook");
            Assert(HarmonyLib.Harmony.Hooks.Single(h=>h.target.Name=="SpawnAdditionalPrefabs").postfix.Name=="AfterAdditionalPrefabs","wrong extras hook");
            Assert(HarmonyLib.Harmony.Hooks.Single(h=>h.target.Name=="setupValidLaunchSites").postfix.Name=="AfterEditorList","wrong editor hook");
            new DesertLaunchSitesLoader().Awake();Assert(HarmonyLib.Harmony.PatchCalls==4,"duplicate hook installation");
        });
        Test("missing hook target prevents partial installation and permits retry",()=>{
            HarmonyLib.AccessTools.SuppressedMethod="SpawnAdditionalPrefabs";new DesertLaunchSitesLoader().Awake();Assert(HarmonyLib.Harmony.Hooks.Count==0,"partial hooks");
            HarmonyLib.AccessTools.SuppressedMethod=null;new DesertLaunchSitesLoader().Awake();Assert(HarmonyLib.Harmony.Hooks.Count==4,"retry failed");
        });
        Test("hook exception removes installed hooks and permits retry",()=>{
            HarmonyLib.Harmony.FailAtPatch=3;new DesertLaunchSitesLoader().Awake();Assert(HarmonyLib.Harmony.UnpatchCalls==1&&HarmonyLib.Harmony.Hooks.Count==0,"partial hook leak");
            HarmonyLib.Harmony.FailAtPatch=0;new DesertLaunchSitesLoader().Awake();Assert(HarmonyLib.Harmony.Hooks.Count==4,"retry failed");
        });
        Test("absent settings retain shipped latitude longitude and measured altitude",()=>{
            Assert(DesertLaunchSitesFix.ReadSettings(out var s),"default settings rejected");Near(s.Latitude,TargetLat,0,"latitude");Near(s.Longitude,TargetLon,0,"longitude");Near(s.GroundAltitude,594,0,"altitude");
            GameDatabase.Instance=null;Assert(DesertLaunchSitesFix.ReadSettings(out s),"missing database");
        });
        Test("valid settings parse with invariant culture",()=>{
            var culture=CultureInfo.CurrentCulture;try{CultureInfo.CurrentCulture=new CultureInfo("fr-FR");Config(("latitude","-20.25"),("longitude","179.95"),("groundAltitude","612.75"));Assert(DesertLaunchSitesFix.ReadSettings(out var s),"invariant parsing failed");Near(s.Latitude,-20.25,0,"latitude");Near(s.GroundAltitude,612.75,0,"altitude");}finally{CultureInfo.CurrentCulture=culture;}
        });
        Test("disabled and malformed enable settings prevent DLC changes",()=>{
            foreach(string flag in new[]{"false","not-bool","0"}){Config(("enabled",flag));Assert(!DesertLaunchSitesFix.ReadSettings(out _),"bad enabled accepted");Prepare();NativeUnmoved();Assert(airport.pqsName=="Kerbin"&&launchpad.pqsName=="Kerbin","DLC definition changed");}
        });
        Test("duplicate configuration nodes fail closed",()=>{
            GameDatabase.Instance.Nodes=new[]{new ConfigNode(),new ConfigNode()};Assert(!DesertLaunchSitesFix.ReadSettings(out _),"duplicates accepted");Prepare();NativeUnmoved();
        });
        Test("nonfinite out-of-range or culture-specific coordinates fail closed",()=>{
            foreach(var pair in new[]{("latitude","NaN"),("longitude","Infinity"),("groundAltitude","-1"),("groundAltitude","100001"),("latitude","89"),("latitude","-90"),("longitude","180.1"),("longitude","99,2"),("groundAltitude","garbage")})
            { Config(pair);Assert(!DesertLaunchSitesFix.ReadSettings(out _),"accepted "+pair); }
            Prepare();NativeUnmoved();
        });
        Test("non-Mars nonhome or absent body leaves DLC and editor list untouched",()=>{
            foreach(int mode in new[]{0,1,2,3,4}){if(mode==0)FlightGlobals.Home=null;else{FlightGlobals.Home=home;home.name=mode==1?"Kerbin":"Mars";home.isHomeWorld=mode!=2;home.Radius=mode==3?double.NaN:mode==4?0:3375800;}Prepare();NativeUnmoved();DesertLaunchSitesFix.AfterEditorList();Assert(EditorDriver.ValidLaunchSites.Count==0,"listed invalid body");}
        });
        Test("absent MakingHistory never relocates DLC assets",()=>{
            Expansions.ExpansionsLoader.Installed=false;Prepare();NativeUnmoved();Assert(airport.pqsName=="Kerbin"&&launchpad.pqsName=="Kerbin","unowned DLC changed");Assert(island.pqsName=="MarsPQS","base-game island binding lost");Assert(Expansions.ExpansionsLoader.LastRequested=="MakingHistory","wrong DLC entitlement");
        });
        Test("binding uses actual Mars PQS and leaves foreign definitions unchanged",()=>{
            var other=Site("Other","#other",EditorFacility.SPH,"SpawnPoint");PSystemSetup.Instance.StockLaunchSites=new[]{airport,launchpad,island,other};DesertLaunchSitesFix.BeforeStockSetup(PSystemSetup.Instance);
            Assert(airport.pqsName=="MarsPQS"&&launchpad.pqsName=="MarsPQS"&&island.pqsName=="MarsPQS","Mars names missing");Assert(other.pqsName=="Kerbin","foreign definition changed");Assert(airport.BundleName=="makinghistory_assets","bundle ownership overwritten");
        });
        Test("foreign bundle labels facility or existing body assignment cannot opt in",()=>{
            airport.BundleName="other";launchpad.launchSiteName="other";DesertLaunchSitesFix.BeforeStockSetup(PSystemSetup.Instance);Assert(airport.pqsName=="Kerbin"&&launchpad.pqsName=="Kerbin","foreign metadata opted in");
            airport.BundleName="makinghistory_assets";airport.editorFacility=EditorFacility.VAB;launchpad.launchSiteName="#autoLOC_8002113";launchpad.pqsName="OtherPQS";DesertLaunchSitesFix.BeforeStockSetup(PSystemSetup.Instance);Assert(airport.pqsName=="Kerbin"&&launchpad.pqsName=="OtherPQS","wrong facility/body rewritten");
        });
        Test("foreign prefab and missing native ground-object dependency are excluded",()=>{
            airport.prefabPath="Assets/Other/Desert_Airfield.prefab";launchpad.additionalprefabPaths=Array.Empty<string>();DesertLaunchSitesFix.BeforeStockSetup(PSystemSetup.Instance);Assert(airport.pqsName=="Kerbin"&&launchpad.pqsName=="Kerbin","foreign assets selected");NativeUnmoved();
        });
        Test("duplicate stock definitions are not selected or moved",()=>{
            PSystemSetup.Instance.StockLaunchSites=new[]{airport,airport,launchpad};DesertLaunchSitesFix.BeforeStockSetup(PSystemSetup.Instance);Assert(airport.pqsName=="Kerbin","ambiguous airport selected");Assert(launchpad.pqsName=="MarsPQS","unambiguous pad omitted");Assert(Prefix(airport,air),"unselected native site blocked");Near(air.lat,-6.52,0,"ambiguous airport moved");
        });
        Test("city migration preserves native model scales snapping and relative layout",()=>{
            Prepare();Near(air.lat,TargetLat,1e-10,"airport latitude");Near(air.lon,TargetLon,1e-10,"airport longitude");Near(air.rotation,-8.24,1e-9,"airport rotation");Near(pad.lat,-41.75710887874045,1e-10,"pad latitude");Near(pad.lon,99.22130297127467,1e-10,"pad longitude");Near(pad.rotation,170.82869702872534,1e-9,"pad rotation");
            Near(Arc(air.lat,air.lon,pad.lat,pad.lon,home.Radius),1025.7684882075735,1e-5,"separation changed with body radius");
            Near(Wrap(90+air.lon+air.rotation),Wrap(90-144.04-125),1e-9,"airport heading changed");Near(Wrap(90+pad.lon+pad.rotation),Wrap(90-143.95+54),1e-9,"pad heading changed");
            Near(air.snapHeightOffset,2.8,0,"airport native snap offset");Near(pad.snapHeightOffset,2.5,0,"pad native snap offset");Assert(air.snapToSurface&&pad.snapToSurface,"snapping disabled");Near(air.transform.localScale.z,.750000119,0,"runway shortened incorrectly");Near(air.transform.Find("Model").localPosition.y,-2.4,0,"model shifted");Near(air.alt,597,0,"airfield fallback altitude");Near(pad.alt,594,0,"pad fallback altitude");
        });
        Test("day-night switches follow new body and reset cached locations",()=>{
            var lights=air.transform.Find("Model").gameObject.Add(new DayNightGameObjectSwitch{body=new CelestialBody{name="Kerbin"},latitude=-6.52,longitude=-144.04,altitude=820});
            Prepare();Assert(lights.body==home&&!lights.IsSetUp,"lighting body or setup cache not reset");Near(lights.latitude,air.lat,0,"lighting latitude");Near(lights.longitude,air.lon,0,"lighting longitude");Near(lights.altitude,air.alt,0,"lighting altitude");
        });
        Test("disabled pending selection restores original PQS name",()=>{
            DesertLaunchSitesFix.BeforeStockSetup(PSystemSetup.Instance);Assert(airport.pqsName=="MarsPQS","selection precondition");Config(("enabled","false"));DesertLaunchSitesFix.BeforeStockSetup(PSystemSetup.Instance);Assert(airport.pqsName=="Kerbin"&&launchpad.pqsName=="Kerbin","disabled pending definitions not restored");NativeUnmoved();
        });
        Test("native FlattenArea migrates before PQS setup with original platform properties",()=>{
            Prepare();Assert(flatten.body==home&&flatten.bodyName=="Mars"&&flatten.useLatLon,"flatten bound to wrong body");Near(flatten.lat,-41.75710942591386,1e-10,"flatten latitude");Near(flatten.lon,99.2,1e-10,"flatten longitude");Near(flatten.flattenTo,594,0,"flatten target");Near(flatten.alt,594,0,"flatten altitude");Near(Arc(air.lat,air.lon,flatten.lat,flatten.lon,home.Radius),418.87902047864037,1e-5,"flatten offset metres");Assert(flatten.innerRadius==2000&&flatten.outerRadius==4500&&flatten.order==99999&&flatten.removeScatter&&flatten.smoothStart==0&&flatten.smoothEnd==0,"native platform properties changed");
        });
        Test("missing flatten component prevents partial city relocation",()=>{
            air.gameObject.Components.Remove(flatten);DesertLaunchSitesFix.BeforeStockSetup(PSystemSetup.Instance);Assert(!Prefix(airport,air),"native setup allowed without foundation");Near(air.lat,-6.52,0,"airport moved without its foundation");Assert(Debug.Logs.Any(x=>x.Contains("FlattenArea")),"missing foundation unreported");
        });
        Test("wrong parent sphere city identity and PQS binding cannot relocate",()=>{
            DesertLaunchSitesFix.BeforeStockSetup(PSystemSetup.Instance);var folder=new GameObject("Folder").transform;folder.SetParent(pqs.transform);air.transform.SetParent(folder);Prefix(airport,air);Near(air.lat,-6.52,0,"nested foreign city moved");air.transform.SetParent(pqs.transform);
            air.sphere=new GameObject("Other").Add(new PQS());Prefix(airport,air);Near(air.lat,-6.52,0,"foreign sphere city moved");air.sphere=pqs;air.name="OtherCity";Prefix(airport,air);Near(air.lat,-6.52,0,"foreign name moved");air.name="Desert_Airfield";airport.pqsName="Other";Prefix(airport,air);Near(air.lat,-6.52,0,"foreign pqs binding moved");
        });
        Test("selected sites reject missing or foreign sphere arrays before native setup",()=>{
            DesertLaunchSitesFix.BeforeStockSetup(PSystemSetup.Instance);bool result=true;Assert(!DesertLaunchSitesFix.BeforeSiteSetup(airport,air,null,ref result)&&!result,"null sphere list accepted");result=true;Assert(!DesertLaunchSitesFix.BeforeSiteSetup(airport,air,new[]{new GameObject("OtherPQS").Add(new PQS())},ref result)&&!result,"foreign sphere list accepted");Near(air.lat,-6.52,0,"invalid list moved city");Assert(Prefix(airport,air),"valid retry blocked");Near(air.lat,TargetLat,1e-10,"valid retry not relocated");
        });
        Test("unselected third-party LaunchSite setup proceeds without intervention",()=>{
            var other=Site("ThirdParty", "custom",EditorFacility.SPH,"SpawnPoint");bool result=true;Assert(DesertLaunchSitesFix.BeforeSiteSetup(other,air,null,ref result)&&result,"unrelated setup intercepted");Near(air.lat,-6.52,0,"unrelated city changed");
        });
        Test("GroundObjects migrate with launch pad after native additional-prefab load",()=>{
            Prepare();Near(grounds.lat,pad.lat,1e-10,"extra latitude");Near(grounds.lon,pad.lon,1e-10,"extra longitude");Near(grounds.rotation,pad.rotation,1e-10,"extra rotation");Near(grounds.snapHeightOffset,0,0,"extra snap offset changed");
            var extra=City("UnrelatedGroundObjects",-1,-2,0,7);DesertLaunchSitesFix.AfterAdditionalPrefabs(true,launchpad,pqs.gameObject);Near(extra.lat,-1,0,"unrelated extra moved");
        });
        Test("duplicate GroundObjects roots fail closed without moving either model",()=>{
            DesertLaunchSitesFix.BeforeStockSetup(PSystemSetup.Instance);Assert(Prefix(launchpad,pad),"pad preparation failed");var duplicate=City("Desert_GroundObjects",-7,-145,0,54);DesertLaunchSitesFix.AfterAdditionalPrefabs(true,launchpad,pqs.gameObject);Near(grounds.lat,-6.56,0,"first ambiguous model moved");Near(duplicate.lat,-7,0,"second ambiguous model moved");Assert(Debug.Logs.Any(x=>x.Contains("multiple Desert_GroundObjects")),"duplicate extras not reported");
        });
        Test("failed additional load wrong launch site or foreign parent cannot move extras",()=>{
            DesertLaunchSitesFix.AfterAdditionalPrefabs(false,launchpad,pqs.gameObject);Near(grounds.lat,-6.56,0,"failed load moved extras");DesertLaunchSitesFix.AfterAdditionalPrefabs(true,airport,pqs.gameObject);Near(grounds.lat,-6.56,0,"airfield extras moved");DesertLaunchSitesFix.AfterAdditionalPrefabs(true,launchpad,new GameObject("Foreign"));Near(grounds.lat,-6.56,0,"foreign parent moved extras");
        });
        Test("relocation is idempotent after scene or stock setup refresh",()=>{
            Prepare();double lat=pad.lat,lon=pad.lon,rot=pad.rotation;for(int i=0;i<10;i++)Prepare();Near(pad.lat,lat,0,"latitude drift");Near(pad.lon,lon,0,"longitude drift");Near(pad.rotation,rot,0,"rotation drift");Assert(pqs.GetComponentsInChildren<PQSCity2>(true).Length==3,"duplicate cities created");
        });
        Test("alternate location and dateline preserve metres and true heading",()=>{
            Config(("latitude","-20.25"),("longitude","179.999"),("groundAltitude","612.75"));Prepare();Near(air.lat,-20.25,1e-10,"custom latitude");Near(air.lon,179.999,1e-10,"custom longitude");Assert(pad.lon<0,"dateline not wrapped");Near(Arc(air.lat,air.lon,pad.lat,pad.lon,home.Radius),1025.7684882075735,1e-5,"custom separation");Near(Wrap(90+pad.lon+pad.rotation),Wrap(90-143.95+54),1e-9,"dateline heading");Near(flatten.flattenTo,612.75,0,"custom platform altitude");
        });
        Test("ordinary modes offer only the matching editor facility without changing DLC ownership",()=>{
            BindSites();foreach(var mode in new[]{Game.Modes.SANDBOX,Game.Modes.CAREER,Game.Modes.SCIENCE_SANDBOX})
            {HighLogic.CurrentGame.Mode=mode;foreach(var facility in new[]{EditorFacility.SPH,EditorFacility.VAB}){EditorDriver.editorFacility=facility;EditorDriver.ValidLaunchSites.Clear();DesertLaunchSitesFix.AfterEditorList();Assert(EditorDriver.ValidLaunchSites.SequenceEqual(new[]{facility==EditorFacility.SPH?airport.name:launchpad.name}),"wrong editor list "+mode+" "+facility);}}
            Assert(airport.BundleName=="makinghistory_assets"&&launchpad.BundleName=="makinghistory_assets"&&airport.requiresPOIVisit&&launchpad.requiresPOIVisit,"global DLC/POI metadata changed");
        });
        Test("editor refresh de-duplicates site names and preserves existing list",()=>{
            BindSites();EditorDriver.ValidLaunchSites.Add("Runway");PSystemSetup.Instance.LaunchSites.Add(airport);for(int i=0;i<10;i++)DesertLaunchSitesFix.AfterEditorList();Assert(EditorDriver.ValidLaunchSites.SequenceEqual(new[]{"Runway",airport.name}),"duplicates or list replacement");Assert(PSystemSetup.Instance.LaunchSites.Count==3,"active site registry changed");
        });
        Test("mission and mission-builder modes do not receive availability override",()=>{
            BindSites();foreach(var mode in new[]{Game.Modes.MISSION,Game.Modes.MISSION_BUILDER}){HighLogic.CurrentGame.Mode=mode;EditorDriver.ValidLaunchSites.Clear();EditorDriver.ValidLaunchSites.Add("MissionSite");DesertLaunchSitesFix.AfterEditorList();Assert(EditorDriver.ValidLaunchSites.SequenceEqual(new[]{"MissionSite"}),"mission list modified");}HighLogic.CurrentGame=null;DesertLaunchSitesFix.AfterEditorList();Assert(EditorDriver.ValidLaunchSites.SequenceEqual(new[]{"MissionSite"}),"null game modified");
        });
        Test("no DLC or disabled config cannot enable already native-bound sites",()=>{
            BindSites();Expansions.ExpansionsLoader.Installed=false;DesertLaunchSitesFix.AfterEditorList();Assert(EditorDriver.ValidLaunchSites.Count==0,"absent DLC enabled");Expansions.ExpansionsLoader.Installed=true;Config(("enabled","false"));DesertLaunchSitesFix.AfterEditorList();Assert(EditorDriver.ValidLaunchSites.Count==0,"disabled sites enabled");
        });
        Test("unbound wrong-body or mismatched transform sites are never offered",()=>{
            Prepare();PSystemSetup.Instance.LaunchSites.Add(airport);DesertLaunchSitesFix.AfterEditorList();Assert(EditorDriver.ValidLaunchSites.Count==0,"unsetup site listed");Assert(airport.Setup(air,new[]{pqs}),"setup precondition");airport.launchSiteTransform=pad.transform;DesertLaunchSitesFix.AfterEditorList();Assert(EditorDriver.ValidLaunchSites.Count==0,"wrong transform listed");airport.launchSiteTransform=air.transform;FlightGlobals.Home=new CelestialBody{name="Mars",isHomeWorld=true,pqsController=pqs};DesertLaunchSitesFix.AfterEditorList();Assert(EditorDriver.ValidLaunchSites.Count==0,"cached old body listed for replacement home");
        });
        Test("native city orientation must complete before editor availability",()=>{
            BindSites();air.PositioningCompleted=false;DesertLaunchSitesFix.AfterEditorList();Assert(EditorDriver.ValidLaunchSites.Count==0,"not-positioned city listed");air.PositioningCompleted=true;DesertLaunchSitesFix.AfterEditorList();Assert(EditorDriver.ValidLaunchSites.SequenceEqual(new[]{airport.name}),"ready city not retried");
        });
        Test("coordinate readiness gates availability and retries on next enumeration",()=>{
            BindSites();LaunchSite.CoordinateSampleUnavailable=true;DesertLaunchSitesFix.AfterEditorList();Assert(EditorDriver.ValidLaunchSites.Count==0,"unready coordinates offered");LaunchSite.CoordinateSampleUnavailable=false;DesertLaunchSitesFix.AfterEditorList();Assert(EditorDriver.ValidLaunchSites.SequenceEqual(new[]{airport.name}),"retry did not offer airport");Near(airport.spawnPoints[0].latitude,TargetLat,1e-8,"waypoint latitude");Near(airport.spawnPoints[0].longitude,TargetLon,1e-8,"waypoint longitude");Near(airport.spawnPoints[0].altitude,594.37149,1e-5,"waypoint altitude");
        });
        Test("nonfinite spawn coordinates and exceptions do not leak into editor list",()=>{
            BindSites();air.transform.Find(airport.spawnPoints[0].spawnTransformURL).position=new Vector3d(double.NaN,0,0);DesertLaunchSitesFix.AfterEditorList();Assert(EditorDriver.ValidLaunchSites.Count==0,"NaN coordinate offered");LaunchSite.CoordinateSampleThrows=true;DesertLaunchSitesFix.AfterEditorList();Assert(EditorDriver.ValidLaunchSites.Count==0,"exception published site");
        });
        Test("invalid spawn metadata cannot become selectable",()=>{
            BindSites();airport.spawnPoints=Array.Empty<LaunchSite.SpawnPoint>();DesertLaunchSitesFix.AfterEditorList();Assert(EditorDriver.ValidLaunchSites.Count==0,"empty spawn offered");airport.spawnPoints=new LaunchSite.SpawnPoint[1];DesertLaunchSitesFix.AfterEditorList();Assert(EditorDriver.ValidLaunchSites.Count==0,"null spawn offered");
        });
        string sourcePath=System.IO.Path.GetFullPath(System.IO.Path.Combine(AppContext.BaseDirectory,"../../../../Source/DesertLaunchSitesFix.cs"));
        string sourceSHA=Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.IO.File.ReadAllBytes(sourcePath))).ToLowerInvariant();
        var report=new{passed=Passed.Count,tests=Passed,actualSource=sourcePath,sourceSHA,nativeRuntimeTest=false,limitations="Host stand-ins cover hooks, guards, metadata and registration/list state. Unity prefab creation, terrain setup, Harmony detours, scene lifetime and actual spawn collisions still require game testing."};
        if(args.Length>0){System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(args[0])));System.IO.File.WriteAllText(args[0],JsonSerializer.Serialize(report,new JsonSerializerOptions{WriteIndented=true})+"\n");}
        Console.WriteLine("Passed "+Passed.Count+" DLC launch-site simulations; not an in-game launch test.");
    }
}
