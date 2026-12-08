using ASSBodyFix;
using UnityEngine;
using System.Collections;
using System.Globalization;
using System.Reflection;
using System.Text.Json;

static class Program
{
    static int Assertions;
    static List<string> Passed=new();
    static readonly string[] Names={"GlacierLake_Launch_Site","Cove_Launch_Site","MahiMahi_Launch_Site","Crater_Launch_Site"};
    static readonly string[] Tags={"#autoLOC_6006120","#autoLOC_6006119","#autoLOC_6006118","#autoLOC_6006117"};
    static readonly string[] DressingNames={"GlacierLake_SetDressing_AngledFoundations","Cove Set Dressing","MahiMahi Set Dressing","Crater Set Dressing - Angled Foundations"};
    static readonly double[] Lat={-84.59932,18.173547,10.632265,-15.456112};
    static readonly double[] Lon={-21.00020,-54.510851,160.240735,175.645409};
    static readonly double[] Alt={4399.322,65.055,105.591,63.792};
    static PSystemSetup System;
    static CelestialBody Home;
    static void Assert(bool condition,string message){Assertions++;if(!condition)throw new Exception(message);}
    static void Near(double actual,double expected,string message,double eps=1e-5)=>Assert(Math.Abs(actual-expected)<eps,message+": "+actual+" != "+expected);
    static void Group(string name,Action body){Reset();body();Passed.Add(name);}
    static GameObject Child(GameObject parent,string name,Vector3 position=default)
    {var go=new GameObject(name);go.transform.SetParent(parent.transform,false);go.transform.localPosition=position;return go;}
    static GameObject MainPrefab(int i)
    {
        var go=new GameObject(Names[i]);
        go.Add(new PQSCity2{objectName=Names[i],lat=20,lon=30,alt=40,rotation=50});
        go.Add(new Expansions.Missions.Scenery.Scripts.PositionMobileLaunchPad());
        Child(Child(go,"MobileLaunchPad"),"SpawnPoint",new Vector3(-.04f,1.56f,-4));
        return go;
    }
    static GameObject DressingPrefab(int i)
    {
        var go=new GameObject(DressingNames[i]);
        go.Add(new PQSCity2{objectName=Names[i],lat=20,lon=30,alt=40,rotation=50,OrientateOnPostSetup=false});
        go.Add(new DayNightGameObjectSwitch());
        var objects=Child(go,"Objects",new Vector3(50,10,-20));
        var building=Child(objects,"NissenHut",new Vector3(12,-50,-30));
        var hut=Child(building,"Hut",new Vector3(-20,0,0));
        for(int p=0;p<2;p++)
        {
            var foot=Child(hut,"FoundationSteelBeam"+p,new Vector3(p*10,p*6,0));
            foot.Add(new MeshCollider{sharedMesh=new Mesh{name=p==0?"Foundation Column":"Foundation Corner",bounds=new Bounds(new Vector3(-.5f,-1,-.5f),new Vector3(.5f,1,.5f))}});
        }
        Child(hut,"flare").Add(new MeshCollider{sharedMesh=new Mesh{name="Light Flare",bounds=new Bounds(new Vector3(-500,-1000,-500),new Vector3(500,1000,500))}});
        return go;
    }
    static LaunchSite Definition(int i)=>new LaunchSite{
        name=Names[i],pqsName="Kerbin",launchSiteName=Tags[i],launchSiteTransformURL=Names[i],
        prefabPath="Assets/Scenery/PQS/Stock Launch Sites/"+Names[i]+".prefab",
        additionalprefabPaths=new[]{"Assets/Scenery/PQS/Stock Launch Sites/Launch Sites Set Dressings/Set Dressing Prefabs/"+DressingNames[i]},
        BundleName="stock",editorFacility=EditorFacility.VAB,pqsCity2=MainPrefab(i).GetComponent<PQSCity2>(),
        spawnPoints=new[]{new LaunchSite.SpawnPoint{name=Names[i],spawnTransformURL="MobileLaunchPad/SpawnPoint"}},poiName="POIKerbin"+Names[i]
    };
    static ConfigNode Configuration()
    {
        var root=new ConfigNode{Name="ASS_BODYFIX_STOCK_SITES",Values={{"enabled","true"}}};
        for(int i=0;i<4;i++)root.Nodes.Add(new ConfigNode{Name="SITE",Values={{"name",Names[i]},{"latitude",Lat[i].ToString("R",CultureInfo.InvariantCulture)},
            {"longitude",Lon[i].ToString("R",CultureInfo.InvariantCulture)},{"heading","90"},{"groundAltitude",Alt[i].ToString("R",CultureInfo.InvariantCulture)}}});
        return root;
    }
    static void Reset()
    {
        foreach(string key in new[]{"Owned","Dressings"})((IDictionary)typeof(StockLaunchSitesFix).GetField(key,BindingFlags.Static|BindingFlags.NonPublic).GetValue(null)).Clear();
        ((HashSet<string>)typeof(StockLaunchSitesFix).GetField("Warnings",BindingFlags.Static|BindingFlags.NonPublic).GetValue(null)).Clear();
        Debug.Logs.Clear();AssetBase.Prefabs.Clear();GameObject.FailActivationName=null;Kopernicus.Injector.StockSystemPrefab=null;PQSCity2.RunOrientationPrefix=true;
        Home=new CelestialBody{name="Mars",isHomeWorld=true};
        Home.pqsController=new GameObject("Mars").Add(new PQS{Body=Home});FlightGlobals.Home=Home;
        System=new PSystemSetup{StockLaunchSites=Enumerable.Range(0,4).Select(Definition).ToArray()};
        for(int i=0;i<4;i++)AssetBase.Prefabs[DressingNames[i]]=DressingPrefab(i);
        GameDatabase.Instance.Roots=new[]{Configuration()};
    }
    static PQSCity2 Complete(int i,bool extras=true,bool orientMain=true)
    {
        var site=System.StockLaunchSites[i];
        Assert(site.pqsName=="Mars","prepared body name");
        bool result=site.Setup(site.pqsCity2,new[]{Home.pqsController});
        StockLaunchSitesFix.AfterSiteSetup(site,result);Assert(result,"native bind simulator");System.LaunchSites.Add(site);
        if(extras&&StockLaunchSitesFix.BeforeAdditionalPrefabs(result,site,Home.pqsController.gameObject))
        {
            var go=UnityEngine.Object.Instantiate(AssetBase.GetPrefab(DressingNames[i]),Home.pqsController.transform);
            go.name=DressingNames[i];go.GetComponent<PQSCity2>().sphere=Home.pqsController;
            StockLaunchSitesFix.AfterAdditionalPrefabs(result,site,Home.pqsController.gameObject);
        }
        if(orientMain)site.pqsCity2.Orientate();
        return Home.pqsController.transform.Find(DressingNames[i])?.gameObject.GetComponent<PQSCity2>();
    }
    static void Place(PQSCity2 city,double altitude)
    {
        city.transform.localPosition=new Vector3(0,(float)(Home.Radius+altitude),0);
        city.transform.localRotation=Quaternion.identity;city.PositioningCompleted=true;
        StockLaunchSitesFix.AfterOrientate(city);
    }
    static float GroundedY(PQSCity2 city)=>city.transform.Find("Objects/NissenHut").localPosition.y;
    static void Main()
    {
        Group("Strict opt-in, Mars homeworld and disabled guards",()=>{
            GameDatabase.Instance.Roots=Array.Empty<ConfigNode>();StockLaunchSitesFix.BeforeStockSetup(System);Assert(Home.pqsController.transform.childCount==0,"no cfg untouched");
            GameDatabase.Instance.Roots=new[]{Configuration()};GameDatabase.Instance.Roots[0].Values["enabled"]="false";StockLaunchSitesFix.BeforeStockSetup(System);Assert(Home.pqsController.transform.childCount==0,"disabled untouched");
            GameDatabase.Instance.Roots=new[]{Configuration()};Home.name="Kerbin";StockLaunchSitesFix.BeforeStockSetup(System);Assert(Home.pqsController.transform.childCount==0,"other home untouched");
            Home.name="Mars";Home.isHomeWorld=false;StockLaunchSitesFix.BeforeStockSetup(System);Assert(Home.pqsController.transform.childCount==0,"nonhome Mars untouched");
        });
        Group("Configuration parsing, culture, ranges and duplicate rejection",()=>{
            var previous=CultureInfo.CurrentCulture;try{CultureInfo.CurrentCulture=new CultureInfo("fr-FR");Assert(StockLaunchSitesFix.ReadSettings(out var settings),"invariant parser");Near(settings[Names[0]].Latitude,Lat[0],"coordinate precision");}finally{CultureInfo.CurrentCulture=previous;}
            foreach((string key,string value) in new[]{("latitude","NaN"),("latitude","90"),("longitude","181"),("heading","360"),("heading","-1"),("groundAltitude","-1"),("groundAltitude","Infinity"),("name","LaunchPad")})
            {var c=Configuration();c.Nodes[0].Values[key]=value;GameDatabase.Instance.Roots=new[]{c};Assert(!StockLaunchSitesFix.ReadSettings(out _),"reject "+key+"="+value);}
            var duplicates=Configuration();duplicates.Nodes[1].Values["name"]=Names[0];GameDatabase.Instance.Roots=new[]{duplicates};Assert(!StockLaunchSitesFix.ReadSettings(out _),"duplicate sites rejected");
            GameDatabase.Instance.Roots=new[]{Configuration(),Configuration()};Assert(!StockLaunchSitesFix.ReadSettings(out _),"duplicate roots rejected");
        });
        Group("Four native prefab clones, precise Mars binding and source immutability",()=>{
            var sources=System.StockLaunchSites.Select(s=>s.pqsCity2).ToArray();StockLaunchSitesFix.BeforeStockSetup(System);
            Assert(Home.pqsController.transform.childCount==4,"four physical roots");
            for(int i=0;i<4;i++)
            {
                var site=System.StockLaunchSites[i];Assert(site.pqsCity2!=sources[i],"clone source not relocated");Near(sources[i].lat,20,"source untouched");Assert(sources[i].transform.parent==null,"source unparented");
                Near(site.pqsCity2.lat,Lat[i],"lat");Near(site.pqsCity2.lon,Lon[i],"lon");Near(site.pqsCity2.alt,Alt[i],"alt");Assert(site.pqsCity2.ReadBody==Home,"body reference rewritten");Assert(site.requiresPOIVisit,"not unlocked before binding");
                var dressing=Complete(i);Assert(!site.requiresPOIVisit,"bound site unlocked");Assert(site.spawnPoints[0].GetSpawnPointTransform()==site.pqsCity2.transform.Find("MobileLaunchPad/SpawnPoint"),"native spawn hierarchy");
                Assert(dressing.OrientateOnPostSetup,"deferred scenery positioning including Glacier");Assert(!dressing.OrientateOnStart,"not placed prematurely");Near(dressing.lat,Lat[i],"scenery latitude");
                Assert(dressing.launchSite!=null&&dressing.launchSite.spawnPoints.Length==0&&!dressing.launchSite.IsSetup,"scenery has native initialized empty record");
                Assert(dressing.GetComponent<DayNightGameObjectSwitch>().body==Home,"light body");Assert(!dressing.GetComponent<DayNightGameObjectSwitch>().SetupComplete,"light reset");
            }
            StockLaunchSitesFix.BeforeEditorList();foreach(var s in System.StockLaunchSites)Assert(s.spawnPoints[0].latlonaltSet,"spawn coordinates refreshed");
        });
        Group("Repeated preparation and additional-prefab helper are idempotent",()=>{
            StockLaunchSitesFix.BeforeStockSetup(System);var mains=System.StockLaunchSites.Select(s=>s.pqsCity2).ToArray();
            StockLaunchSitesFix.BeforeStockSetup(System);Assert(Home.pqsController.transform.childCount==4,"no duplicate pads");
            for(int i=0;i<4;i++){Assert(mains[i]==System.StockLaunchSites[i].pqsCity2,"owned instance reused");Complete(i);Assert(!StockLaunchSitesFix.BeforeAdditionalPrefabs(true,System.StockLaunchSites[i],Home.pqsController.gameObject),"duplicate buildings suppressed");}
            Assert(Home.pqsController.transform.childCount==8,"four pads plus four scenery roots");
        });
        Group("First dressing orientation follows native main pad without sphere startup",()=>{
            StockLaunchSitesFix.BeforeStockSetup(System);
            var dressing=Complete(0,orientMain:false);
            Assert(!dressing.PositioningCompleted&&dressing.SetupCalls==0&&dressing.PostSetupCalls==0,"dressing not prematurely positioned in extras postfix");
            System.StockLaunchSites[0].pqsCity2.Orientate();
            Assert(dressing.PositioningCompleted,"main Orientate positioned its dressing without StartSphere");
            Assert(dressing.SetupCalls==1&&dressing.PostSetupCalls==1&&dressing.OrientateCalls==1,"one owned native setup sequence");
            Assert(GroundedY(dressing)>-20,"supports grounded in initial sequence");
            System.StockLaunchSites[0].pqsCity2.Orientate();StockLaunchSitesFix.BeforeEditorList();
            Assert(dressing.SetupCalls==1&&dressing.PostSetupCalls==1,"completed dressing not redundantly reset");
            foreach(var other in System.StockLaunchSites.Skip(1))Assert(!other.pqsCity2.PositioningCompleted,"other main pads not touched");
        });
        Group("Precise stock identity and foreign instance ownership",()=>{
            System.StockLaunchSites[0].BundleName="other_bundle";
            System.StockLaunchSites[1].prefabPath="other.prefab";
            System.StockLaunchSites[2].spawnPoints[0].spawnTransformURL="OtherSpawn";
            Child(Home.pqsController.gameObject,Names[3]);StockLaunchSitesFix.BeforeStockSetup(System);
            Assert(Home.pqsController.transform.childCount==1,"foreign records and existing root left alone");foreach(var site in System.StockLaunchSites)Assert(site.requiresPOIVisit&&site.pqsName=="Kerbin","metadata not changed");
        });
        Group("Missing resources and duplicate definitions fail without partial mutation",()=>{
            AssetBase.Prefabs.Remove(DressingNames[0]);System.StockLaunchSites[1].pqsCity2=null;
            var duplicate=System.StockLaunchSites[2];System.StockLaunchSites=System.StockLaunchSites.Concat(new[]{duplicate}).ToArray();
            StockLaunchSitesFix.BeforeStockSetup(System);Assert(Home.pqsController.transform.childCount==1,"only complete unique Crater site cloned");
            for(int i=0;i<3;i++)Assert(System.StockLaunchSites[i].pqsName=="Kerbin","rejected sites untouched");
        });
        Group("Kopernicus retained stock system fallback is exact and unique",()=>{
            var prefab=MainPrefab(0);var stockPqs=new GameObject("Kerbin").Add(new PQS());prefab.transform.SetParent(stockPqs.transform,false);
            Kopernicus.Injector.StockSystemPrefab=new PSystem{rootBody=new PSystemBody{celestialBody=new CelestialBody{name="Kerbin"},pqsVersion=stockPqs}};
            System.StockLaunchSites[0].pqsCity2=null;StockLaunchSitesFix.BeforeStockSetup(System);Assert(System.StockLaunchSites[0].pqsName=="Mars","fallback cloned native Kerbin City2");Assert(prefab.transform.parent==stockPqs.transform,"fallback source not moved");
        });
        Group("Activation failure rolls back definitions and ownership",()=>{
            var source=System.StockLaunchSites[0].pqsCity2;var kerbin=new CelestialBody{name="Kerbin"};
            typeof(PQSCity2).GetField("body",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(source,kerbin);
            Assert(System.StockLaunchSites[0].Body==kerbin,"pre-existing lazy body cache");
            GameObject.FailActivationName=Names[0];StockLaunchSitesFix.BeforeStockSetup(System);
            Assert(System.StockLaunchSites[0].pqsName=="Kerbin"&&System.StockLaunchSites[0].pqsCity2==source,"definition restored");Assert(System.StockLaunchSites[0].requiresPOIVisit,"discovery flag restored");Assert(Home.pqsController.transform.Find(Names[0])==null,"failed clone removed");
            Assert(System.StockLaunchSites[0].Body==kerbin,"previous lazy body cache restored");
            GameObject.FailActivationName=null;StockLaunchSitesFix.BeforeStockSetup(System);Assert(System.StockLaunchSites[0].pqsName=="Mars","clean retry succeeds");
        });
        Group("Pre-read native Kerbin body cache is rebound without mutating the source",()=>{
            var site=System.StockLaunchSites[0];var source=site.pqsCity2;var kerbin=new CelestialBody{name="Kerbin"};
            typeof(PQSCity2).GetField("body",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(source,kerbin);
            Assert(site.Body==kerbin,"native getter warmed Kerbin cache");
            StockLaunchSitesFix.BeforeStockSetup(System);Assert(site.Body==Home,"lazy cache explicitly switched to Mars");
            Assert(source.ReadBody==kerbin,"original prefab reference preserved");Complete(0);
            Assert(!site.requiresPOIVisit,"binding and unlock survive stale-cache case");
        });
        Group("Foundation support bottoms, nested transforms, flare exclusion and native bypass query",()=>{
            StockLaunchSitesFix.BeforeStockSetup(System);var city=Complete(0);Home.pqsController.Surface=(v,bypass)=>Home.Radius+(bypass?100:5);
            Place(city,100);Assert(Home.pqsController.LastOverride,"FlattenArea query bypass true");
            // Objects.y=10; group.y=-50; highest support center.y=6, min.y=-1.
            // Highest original foot is -35, so whole building rises ~34.65 m.
            Near(GroundedY(city),-15.35,"highest foot buried 0.35m",.01);
            Assert(GroundedY(city)<0,"flare bounds did not dominate foundation placement");
            float once=GroundedY(city);StockLaunchSitesFix.AfterOrientate(city);Near(GroundedY(city),once,"no per-frame accumulation");
            Place(city,101);Near(GroundedY(city),once-1,"reposition uses original building transform",.01);
        });
        Group("Foundation sampling fails atomically for unavailable terrain",()=>{
            StockLaunchSitesFix.BeforeStockSetup(System);var city=Complete(0,orientMain:false);Home.pqsController.Surface=(v,b)=>double.NaN;Place(city,100);Near(GroundedY(city),-50,"no partial geometry mutation");
            Home.pqsController.Surface=(v,b)=>Home.Radius-10;Place(city,100);Near(GroundedY(city),-50,"water reject");
            Home.pqsController.Surface=(v,b)=>Home.Radius+100;System.StockLaunchSites[0].pqsCity2.PositioningCompleted=true;
            StockLaunchSitesFix.BeforeEditorList();Assert(GroundedY(city)>-20,"editor entry retries and grounds building");
            Assert(city.SetupCalls==1&&city.PostSetupCalls==1,"retry invokes only this dressing's native setup");
        });
        Group("Unsupported dressing foundations are hidden without disabling rocket pad",()=>{
            var prefab=AssetBase.Prefabs[DressingNames[0]];
            foreach(var collider in prefab.GetComponentsInChildren<MeshCollider>(true))collider.sharedMesh.name="Unknown";
            StockLaunchSitesFix.BeforeStockSetup(System);var city=Complete(0);Assert(!city.gameObject.activeSelf,"unsupported scenery hidden");Assert(!System.StockLaunchSites[0].requiresPOIVisit,"main pad remains valid");
        });
        Group("Native heading conversion across longitudes",()=>{
            for(double lon=-180;lon<=180;lon+=3.75)for(double heading=0;heading<360;heading+=7.5)
            {double rotation=StockLaunchSitesFix.CityRotation(heading,lon);Assert(rotation>=-180&&rotation<180,"rotation range");double actual=((90+lon+rotation)%360+360)%360;Near(actual,heading,"true heading preserved");}
        });
        Group("Actual native OnPostSetup call chain reproduces null-inline-record failure before repair",()=>{
            StockLaunchSitesFix.BeforeStockSetup(System);var city=Complete(0);
            city.launchSite=new LaunchSite(); // Unity-style reconstructed inline record: nonnull record, null array.
            PQSCity2.RunOrientationPrefix=false;bool threw=false;
            try{city.OnPostSetup();}catch(NullReferenceException){threw=true;}finally{PQSCity2.RunOrientationPrefix=true;}
            Assert(threw,"native Orientate->LaunchSite.SetSpawnPointsLatLonAlt failed before postfix exactly as log path");
            city.OnPostSetup();
            Assert(city.launchSite!=null&&city.launchSite.spawnPoints!=null&&city.launchSite.spawnPoints.Length==0,"owned scenery normalized before native array traversal");
            Assert(Debug.Logs.Any(s=>s.Contains("uninitialized City2 launch record")&&s.Contains("ownedScenery=True")&&s.Contains("spawns=null")),"damaged object identity recorded");
            Assert(System.StockLaunchSites[0].spawnPoints.Length==1,"real pad spawn preserved");
        });
        Group("Repeated scene sphere post-setup preserves all real launch sites",()=>{
            StockLaunchSitesFix.BeforeStockSetup(System);var scenes=Enumerable.Range(0,4).Select(i=>Complete(i)).ToArray();
            for(int cycle=0;cycle<3;cycle++)
            {
                foreach(var city in scenes)city.launchSite=new LaunchSite();
                foreach(var city in Home.pqsController.gameObject.GetComponentsInChildren<PQSCity2>(true))city.OnPostSetup();
                foreach(var site in System.StockLaunchSites)
                {
                    Assert(site.spawnPoints.Length==1&&site.spawnPoints[0].GetSpawnPointTransform()!=null,"registered spawn still bound after scene cycle");
                    Assert(site.Body==Home&&site.IsSetup&&!site.requiresPOIVisit,"availability and body retained");
                    site.SetSpawnPointsLatLonAlt();
                }
                Assert(scenes.All(c=>c.launchSite.spawnPoints.Length==0&&!System.LaunchSites.Contains(c.launchSite)),"scenery remains unregistered");
            }
            scenes[0].launchSite=System.StockLaunchSites[0];scenes[0].OnPostSetup();
            Assert(System.StockLaunchSites[0].spawnPoints.Length==1,"shared registered reference not mutated");
            Assert(scenes[0].launchSite!=System.StockLaunchSites[0],"scenery gets independent record");
        });
        Group("Foreign City2 records retain native failure rather than global suppression",()=>{
            var foreign=new GameObject("OtherModSite").Add(new PQSCity2{objectName="OtherModSite",sphere=Home.pqsController,launchSite=new LaunchSite(),PositioningCompleted=true});
            bool threw=false;try{foreign.Orientate();}catch(NullReferenceException){threw=true;}
            Assert(threw&&foreign.launchSite.spawnPoints==null,"unowned site neither swallowed nor rewritten");
        });
        Group("Orientation finalizer identifies failures and returns the identical exception",()=>{
            StockLaunchSitesFix.BeforeStockSetup(System);var city=Complete(0);var error=new NullReferenceException("native spawn failure");
            Assert(ReferenceEquals(error,StockLaunchSitesFix.FinalizeOrientate(city,error)),"exception identity preserved");
            Assert(Debug.Logs.Any(s=>s.Contains("City2 native orientation failed")&&s.Contains("city="+DressingNames[0])&&s.Contains("role=ownedScenery")),"failing scenery identity logged");
            var main=System.StockLaunchSites[0].pqsCity2;
            Assert(ReferenceEquals(error,StockLaunchSitesFix.FinalizeOrientate(main,error)),"pad failure never suppressed");
            Assert(Debug.Logs.Any(s=>s.Contains("role=ownedPad")&&s.Contains("firstSpawn="+Names[0])&&s.Contains("spawnHost=")),"nested spawn context logged without invoking getter");
            var point=System.StockLaunchSites[0].spawnPoints[0];
            typeof(LaunchSite.SpawnPoint).GetField("host",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(point,null);
            bool hostFailed=false;try{main.Orientate();}catch(NullReferenceException ex){hostFailed=true;Assert(ReferenceEquals(ex,StockLaunchSitesFix.FinalizeOrientate(main,ex)),"nested host error retained");}
            Assert(hostFailed,"native-shaped nested SpawnPoint host failure is not masked by scenery repair");
            Assert(StockLaunchSitesFix.FinalizeOrientate(main,null)==null,"success unaffected");
        });
        var report=new {passed=true,groups=Passed,assertions=Assertions,scope="Host contract and numerical tests. Native Unity assets, physics and Harmony detours require an in-game restart/launch check."};
        Console.WriteLine(JsonSerializer.Serialize(report,new JsonSerializerOptions{WriteIndented=true}));
    }
}
