using System.Reflection;
using System.Runtime.Loader;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Security.Cryptography;
using System.Text.Json;

var root=Path.GetFullPath(args[0]);
var output=Path.GetFullPath(args[1]);
var managed=Path.Combine(root,"KSP.app/Contents/Resources/Data/Managed");
var gd=Path.Combine(root,"GameData");
var paths=Directory.GetFiles(managed,"*.dll").Concat(Directory.GetFiles(gd,"*.dll",SearchOption.AllDirectories)).ToArray();
var lookup=new Dictionary<string,string>();
foreach(var path in paths)try{lookup.TryAdd(AssemblyName.GetAssemblyName(path).Name!,path);}catch{}
if(args.Length>3)lookup["Kopernicus"]=Path.GetFullPath(args[3]);
AssemblyLoadContext.Default.Resolving+=(c,n)=>lookup.TryGetValue(n.Name!,out var p)?c.LoadFromAssemblyPath(p):null;
Assembly Load(string name)=>AssemblyLoadContext.Default.LoadFromAssemblyPath(lookup[name]);
var kop=Load("Kopernicus");var game=Load("Assembly-CSharp");var core=Load("UnityEngine.CoreModule");
var rows=new List<object>();var fails=new List<string>();
const BindingFlags all=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance|BindingFlags.Static|BindingFlags.FlattenHierarchy;
Type K(string name)=>kop.GetType("Kopernicus.Components."+name,true)!;
Type G(string name)=>game.GetType(name,true)!;
Type U(string name)=>core.GetType("UnityEngine."+name,true)!;
void Field(Type t,string n,string expected,bool isStatic=false){
 var f=t.GetField(n,all);var ok=f!=null&&f.FieldType.FullName==expected&&f.IsStatic==isStatic;
 rows.Add(new{kind="field",type=t.FullName,name=n,field_type=f?.FieldType.FullName,declaring_type=f?.DeclaringType?.FullName,is_static=f?.IsStatic,is_public=f?.IsPublic,passed=ok});
 if(!ok)fails.Add(t.FullName+"::"+n);
}
void Property(Type t,string n,string expected,bool isStatic,bool requireSet=false){
 var p=t.GetProperty(n,all);var getter=p?.GetGetMethod(true);var setter=p?.GetSetMethod(true);
 var ok=p!=null&&p.PropertyType.FullName==expected&&getter!=null&&getter.IsStatic==isStatic&&(!requireSet||setter!=null);
 rows.Add(new{kind="property",type=t.FullName,name=n,property_type=p?.PropertyType.FullName,getter_public=getter?.IsPublic,setter_public=setter?.IsPublic,is_static=getter?.IsStatic,passed=ok});
 if(!ok)fails.Add(t.FullName+"::"+n);
}
void Method(Type t,string n,Type[] parameters,string result){
 var m=t.GetMethod(n,all,null,parameters,null);var ok=m!=null&&m.ReturnType.FullName==result;
 rows.Add(new{kind="method",type=t.FullName,name=n,signature=m?.ToString(),is_public=m?.IsPublic,is_virtual=m?.IsVirtual,passed=ok});
 if(!ok)fails.Add(t.FullName+"::"+n);
}
Field(K("KopernicusStar"),"shifter","Kopernicus.Components.LightShifter");
Field(K("KopernicusStar"),"light","UnityEngine.Light");
Field(K("KopernicusStar"),"lensFlare","Kopernicus.Components.KopernicusSunFlare");
Field(K("KopernicusStar"),"iva","IVASun");
Field(K("KopernicusStar"),"sun","CelestialBody");
Field(K("KopernicusStar"),"target","UnityEngine.Transform");
Method(K("KopernicusStar"),"LateUpdate",Type.EmptyTypes,"System.Void");
Method(K("KopernicusStar"),"Start",Type.EmptyTypes,"System.Void");
foreach(var n in new[]{"intensityCurve","scaledIntensityCurve","ivaIntensityCurve","brightnessCurve"})Field(K("LightShifter"),n,"FloatCurve");
foreach(var n in new[]{"sunlightColor","scaledSunlightColor","ivaSunColor","sunLensFlareColor","ambientLightColor"})Field(K("LightShifter"),n,"UnityEngine.Color");
Field(K("LightShifter"),"au","System.Double");
Field(K("LightShifter"),"solarLuminosity","System.Double");
Field(G("CelestialBody"),"Radius","System.Double");
Field(G("CelestialBody"),"bodyName","System.String");
Property(G("ScaledSpace"),"ScaleFactor","System.Single",true);
Property(G("ScaledSpace"),"InverseScaleFactor","System.Single",true);
Property(G("FloatCurve"),"Curve","UnityEngine.AnimationCurve",false,true);
Method(G("FloatCurve"),"Add",new[]{typeof(float),typeof(float),typeof(float),typeof(float)},"System.Void");
Method(G("FloatCurve"),"Evaluate",new[]{typeof(float)},"System.Single");
Property(U("AnimationCurve"),"preWrapMode","UnityEngine.WrapMode",false,true);
Property(U("AnimationCurve"),"postWrapMode","UnityEngine.WrapMode",false,true);
Property(U("QualitySettings"),"activeColorSpace","UnityEngine.ColorSpace",true);
Property(U("Rendering.GraphicsSettings"),"lightsUseLinearIntensity","System.Boolean",true,true);
Property(U("Light"),"color","UnityEngine.Color",false,true);
Property(U("Light"),"intensity","System.Single",false,true);
Field(G("SunFlare"),"AU","System.Double");
Field(G("SunFlare"),"brightnessCurve","UnityEngine.AnimationCurve");
Field(G("SunFlare"),"brightnessMultiplier","System.Single");
var wrap=U("WrapMode");
rows.Add(new{kind="enum",type=wrap.FullName,name="ClampForever",value=Convert.ToInt32(Enum.Parse(wrap,"ClampForever")),passed=Convert.ToInt32(Enum.Parse(wrap,"ClampForever"))==8});

// Read loader attribute metadata without executing parser or Unity code.
var loader=kop.GetType("Kopernicus.Configuration.LightShifterLoader",true)!;
foreach(var n in new[]{"SunlightColor","ScaledSunlightColor","IvaSunColor","SunLensFlareColor"}){
 var p=loader.GetProperty(n,all)!;
 var tags=p.GetCustomAttributesData().Select(a=>new {type=a.AttributeType.FullName,args=a.ConstructorArguments.Select(x=>x.Value?.ToString()).ToArray()}).ToArray();
 rows.Add(new{kind="parser_target",property=n,attributes=tags,passed=true});
}
if(args.Length>2){
 var ass=AssemblyLoadContext.Default.LoadFromAssemblyPath(Path.GetFullPath(args[2]));
 var binding=ass.GetType("ASSBodyFix.StellarVisualLighting",true)!.GetNestedType("Binding",BindingFlags.NonPublic)!;
 var ctor=binding.GetConstructor(all,null,new[]{typeof(Type),typeof(Type)},null)!;
 foreach(var name in new[]{"Kopernicus"}){
  var a=Load(name);var star=a.GetType("Kopernicus.Components.KopernicusStar",false);
  if(star==null)continue;
  try {ctor.Invoke(new object[]{star,a.GetType("Kopernicus.Components.LightShifter",true)!});rows.Add(new{kind="production_binding",assembly=name,passed=true});}
  catch(Exception ex){fails.Add("Production Binding: "+name+": "+ex);}
 }
}

// Metadata-only scan: callers compiled against the relevant AU fields. Do not
// execute game or Unity native code outside the running game.
string TypeName(MetadataReader md,EntityHandle h){
 if(h.Kind==HandleKind.TypeReference){var x=md.GetTypeReference((TypeReferenceHandle)h);return md.GetString(x.Namespace)+"."+md.GetString(x.Name);}
 if(h.Kind==HandleKind.TypeDefinition){var x=md.GetTypeDefinition((TypeDefinitionHandle)h);return md.GetString(x.Namespace)+"."+md.GetString(x.Name);}
 return h.Kind.ToString();
}
var auRefs=new List<object>();var scanErrors=new List<string>();int count=0;
foreach(var p in paths){
 try{
  using var s=File.OpenRead(p);using var pe=new PEReader(s);if(!pe.HasMetadata)continue;var md=pe.GetMetadataReader();count++;
  foreach(var h in md.MemberReferences){
   var mr=md.GetMemberReference(h);var n=md.GetString(mr.Name);if(n!="au"&&n!="AU")continue;
   var t=TypeName(md,mr.Parent);if(t!="Kopernicus.Components.LightShifter"&&t!=".SunFlare")continue;
   auRefs.Add(new{assembly=Path.GetRelativePath(root,p),member=t+"::"+n});
  }
 }catch(BadImageFormatException){}catch(Exception ex){scanErrors.Add(Path.GetRelativePath(root,p)+": "+ex.GetType().Name);}
}
var hashes=new Dictionary<string,string>();
foreach(var p in new[]{lookup["Kopernicus"],lookup["Assembly-CSharp"],lookup["UnityEngine.CoreModule"]})hashes[Path.GetRelativePath(root,p)]=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(p))).ToLowerInvariant();
if(args.Length>2)hashes["production_ASS_BodyFix.dll"]=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(Path.GetFullPath(args[2])))).ToLowerInvariant();
var report=new{status=fails.Count==0?"passed":"failed",scope="Reflection metadata binding only; no Unity native calls, no game state mutation.",failures=fails,checks=rows,managed_assemblies_scanned=count,external_AU_member_references=auRefs,scan_errors=scanErrors,input_sha256=hashes};
Directory.CreateDirectory(Path.GetDirectoryName(output)!);File.WriteAllText(output,JsonSerializer.Serialize(report,new JsonSerializerOptions{WriteIndented=true})+"\n");
Console.WriteLine(JsonSerializer.Serialize(new{status=report.status,checks=rows.Count,failures=fails,au_references=auRefs,managed_assemblies_scanned=count}));
if(fails.Count>0)Environment.ExitCode=1;
