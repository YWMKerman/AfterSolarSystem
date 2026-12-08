using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using System.Runtime.Loader;
using System.Security.Cryptography;
using System.Text.Json;
using HarmonyLib;

var root=args[0];var work=Path.GetFullPath(args[1]);var managed=Path.Combine(root,"KSP.app/Contents/Resources/Data/Managed");
Assembly? Resolve(string name){var file=new AssemblyName(name).Name+".dll";var paths=new[]{Path.Combine(managed,file),Path.Combine(root,"GameData/Kopernicus/Plugins",file),Path.Combine(root,"GameData/ModularFlightIntegrator",file),Path.Combine(root,"GameData/000_Harmony",file)};var p=paths.FirstOrDefault(File.Exists);return p==null?null:Assembly.LoadFrom(p);}
AppDomain.CurrentDomain.AssemblyResolve+=(_,e)=>Resolve(e.Name);
var ksp=Assembly.LoadFrom(Path.Combine(managed,"Assembly-CSharp.dll"));
var kop=Assembly.LoadFrom(Path.Combine(root,"GameData/Kopernicus/Plugins/Kopernicus.dll"));
var context=new AssemblyLoadContext("retooled-test",false);context.Resolving+=(_,n)=>Resolve(n.FullName);
var retooled=context.LoadFromAssemblyPath(Path.Combine(root,"GameData/Kopernicus/Plugins/Kopernicus.zRetooled.dll"));
var patchPath=args.Length>2?Path.GetFullPath(args[2]):Path.Combine(work,"GameData/AfterSolarSystem/ASS_BodyFix.dll");
var patch=Assembly.LoadFrom(patchPath);
var type=patch.GetType("ASSBodyFix.StellarFluxDistancePatch",true)!;
var rewrite=type.GetMethod("Rewrite",BindingFlags.Static|BindingFlags.NonPublic)!;
var bounds=type.GetMethod("BoundDistance",BindingFlags.Static|BindingFlags.NonPublic)!;
var reports=new List<object>();
var discovered=(List<MethodInfo>)type.GetMethod("FindTargets",BindingFlags.NonPublic|BindingFlags.Static)!.Invoke(null,null)!;
if(discovered.Count!=5)throw new Exception("Target discovery did not include both Kopernicus identities: "+discovered.Count);
var targets=new List<MethodInfo>{ksp.GetType("FlightIntegrator",true)!.GetMethod("CalculateSunBodyFlux",BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic)!};
foreach(var a in new[]{kop,retooled})foreach(var n in new[]{"Flux","CalculateFluxAt"})targets.Add(a.GetType("Kopernicus.Components.KopernicusStar",true)!.GetMethod(n,BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Static|BindingFlags.Instance)!);
foreach(var method in targets){
 var signature=method.GetParameters().Select(p=>p.ParameterType).ToList();if(!method.IsStatic)signature.Insert(0,method.DeclaringType!);
 var dm=new DynamicMethod("validation_"+method.Name,method.ReturnType,signature.ToArray(),method.DeclaringType!,true);
 var gen=dm.GetILGenerator();foreach(var l in method.GetMethodBody()!.LocalVariables)gen.DeclareLocal(l.LocalType,l.IsPinned);
 var original=Decode(method,gen);var patched=(List<CodeInstruction>)rewrite.Invoke(null,new object[]{original,method})!;
 var oldBranches=original.Where(c=>c.opcode.FlowControl is FlowControl.Branch or FlowControl.Cond_Branch).ToList();
 var newBranches=patched.Where(c=>c.opcode.FlowControl is FlowControl.Branch or FlowControl.Cond_Branch).ToList();
 if(oldBranches.Count!=newBranches.Count||oldBranches.Zip(newBranches).Any(x=>x.First.opcode!=x.Second.opcode||!SameOperand(x.First.operand,x.Second.operand)))throw new Exception("Branch behavior modified");
 var calls=patched.Count(c=>c.operand is MethodInfo m&&m.DeclaringType==type&&m.Name=="CentreDistance");if(calls!=2)throw new Exception("Expected two distance helper calls");
 var oldCalls=original.Where(c=>c.operand is MethodInfo m&&m.Name is "Raycast" or "GetAtmoThermalStats").Select(c=>(MethodInfo)c.operand).ToArray();
 var newCalls=patched.Where(c=>c.operand is MethodInfo m&&m.Name is "Raycast" or "GetAtmoThermalStats").Select(c=>(MethodInfo)c.operand).ToArray();if(!oldCalls.SequenceEqual(newCalls))throw new Exception("Occlusion/atmosphere calls modified");
 VerifyStack(original,method);VerifyStack(patched,method);
 foreach(var c in patched){foreach(var l in c.labels)gen.MarkLabel(l);Emit(gen,c);}
 var delegateType=System.Linq.Expressions.Expression.GetDelegateType(signature.Concat(new[]{method.ReturnType}).ToArray());
 var del=dm.CreateDelegate(delegateType); string jitStatus="prepared";try{RuntimeHelpers.PrepareDelegate(del);}catch(System.Security.SecurityException ex){jitStatus="host Unity ECall limitation: "+ex.Message;}
 // Mutate real input contracts, not synthetic idealized bodies: ambiguity and changed formula must be rejected.
 var ambiguous=original.Select(c=>new CodeInstruction(c)).ToList();ambiguous.Add(new CodeInstruction(OpCodes.Ldfld,ksp.GetType("CelestialBody",true)!.GetField("Radius")!));
 MustReject(ambiguous,method,"duplicate radius");
 var changed=original.Select(c=>new CodeInstruction(c)).ToList();var pi=changed.Single(c=>c.opcode==OpCodes.Ldc_R8&&Math.Abs((double)c.operand-4*Math.PI)<1e-12);pi.operand=6.0;MustReject(changed,method,"changed normalization");
 reports.Add(new{assembly=method.DeclaringType!.Assembly.Location,method=method.ToString(),originalInstructions=original.Count,patchedInstructions=patched.Count,helperCalls=calls,branchesPreserved=true,stackVerified=true,dynamicMethodJitStatus=jitStatus,unsupportedContractsRejected=2});
 Console.WriteLine("PASS real IL / stack / delegate emission "+method.DeclaringType.Assembly.GetName().Name+" "+method.Name);
}
foreach(var pair in new[]{(0d,1d,1d),(10d,100d,100d),(100d,100d,100d),(200d,100d,200d),(0d,0d,1d),(double.NaN,100d,double.MaxValue),(100d,double.PositiveInfinity,double.MaxValue),(-1d,100d,double.MaxValue)}){var got=(double)bounds.Invoke(null,new object[]{pair.Item1,pair.Item2})!;if(got!=pair.Item3)throw new Exception("distance boundary mismatch");}
double Flux(double distance,double radius,double luminosity){var d=(double)bounds.Invoke(null,new object[]{distance,radius})!;return luminosity/(4*Math.PI*d*d);}
var radius=1046402370d;var stellarL=7.899232854873548e26;
var surface=Flux(radius,radius,stellarL);
if(!double.IsFinite(surface)||surface<=0||Flux(0,radius,stellarL)!=surface||Flux(radius-1,radius,stellarL)!=surface)throw new Exception("Photospheric bounds are not finite and continuous");
if(Math.Abs(Flux(4*radius,radius,stellarL)/Flux(2*radius,radius,stellarL)-0.25)>1e-14)throw new Exception("Centre inverse square invariant");
if(Flux(double.NaN,radius,stellarL)!=0)throw new Exception("Invalid geometry did not fail to zero flux");
var report=new{status="passed",binary=patchPath,binarySha256=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(patchPath))).ToLowerInvariant(),discoveredTargets=discovered.Count,sourceSha256=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(Path.Combine(work,"Source/StellarFluxDistancePatch.cs")))).ToLowerInvariant(),targets=reports,boundaryCases=8,physicalFluxInvariants=5,limitations="Real installed method bodies were decoded, transformed using production Rewrite, stack-checked and emitted as DynamicMethods; JIT preparation hits native Unity ECall security restrictions under .NET 8; they were not invoked in Unity. Old bundled Harmony cannot initialize runtime detours under .NET 8; KSP uses Mono."};
File.WriteAllText(Path.Combine(work,"StellarTests/real-il-results.json"),JsonSerializer.Serialize(report,new JsonSerializerOptions{WriteIndented=true})+"\n");
void MustReject(List<CodeInstruction> codes,MethodInfo method,string scenario){try{rewrite.Invoke(null,new object[]{codes,method});}catch(TargetInvocationException ex)when(ex.InnerException is InvalidOperationException){return;}throw new Exception("Accepted unsupported IL "+scenario);}
static bool SameOperand(object a,object b)=>a is Label[] aa&&b is Label[] bb?aa.SequenceEqual(bb):Equals(a,b);
static List<CodeInstruction> Decode(MethodInfo method,ILGenerator gen){var bytes=method.GetMethodBody()!.GetILAsByteArray()!;var ops=typeof(OpCodes).GetFields(BindingFlags.Public|BindingFlags.Static).Where(f=>f.FieldType==typeof(OpCode)).Select(f=>(OpCode)f.GetValue(null)!).ToDictionary(o=>(ushort)o.Value);var result=new List<(int offset,CodeInstruction c)>();var labels=new Dictionary<int,Label>();Label Mark(int target){if(!labels.TryGetValue(target,out var l))labels[target]=l=gen.DefineLabel();return l;}
 int i=0;while(i<bytes.Length){int start=i;ushort b=bytes[i++];if(b==0xfe)b=(ushort)(0xfe00|bytes[i++]);var op=ops[b];object? value=null;switch(op.OperandType){case OperandType.InlineNone:break;case OperandType.ShortInlineI:value=(sbyte)bytes[i++];break;case OperandType.InlineI:value=BitConverter.ToInt32(bytes,i);i+=4;break;case OperandType.InlineI8:value=BitConverter.ToInt64(bytes,i);i+=8;break;case OperandType.ShortInlineR:value=BitConverter.ToSingle(bytes,i);i+=4;break;case OperandType.InlineR:value=BitConverter.ToDouble(bytes,i);i+=8;break;case OperandType.ShortInlineVar:value=(int)bytes[i++];break;case OperandType.InlineVar:value=(int)BitConverter.ToUInt16(bytes,i);i+=2;break;case OperandType.ShortInlineBrTarget:var offset=(sbyte)bytes[i++];value=Mark(i+offset);break;case OperandType.InlineBrTarget:var delta=BitConverter.ToInt32(bytes,i);i+=4;value=Mark(i+delta);break;case OperandType.InlineSwitch:var n=BitConverter.ToInt32(bytes,i);i+=4;var end=i+4*n;var ls=new Label[n];for(int k=0;k<n;k++){ls[k]=Mark(end+BitConverter.ToInt32(bytes,i));i+=4;}value=ls;break;default:var token=BitConverter.ToInt32(bytes,i);i+=4;value=op.OperandType==OperandType.InlineString?method.Module.ResolveString(token):method.Module.ResolveMember(token,method.DeclaringType?.GetGenericArguments(),method.GetGenericArguments());break;}result.Add((start,new CodeInstruction(op,value)));}
 foreach(var r in result)if(labels.TryGetValue(r.offset,out var l))r.c.labels.Add(l);return result.Select(r=>r.c).ToList();}
static void Emit(ILGenerator il,CodeInstruction c){var o=c.operand;if(o==null)il.Emit(c.opcode);else if(o is MethodInfo m)il.Emit(c.opcode,m);else if(o is ConstructorInfo ci)il.Emit(c.opcode,ci);else if(o is FieldInfo f)il.Emit(c.opcode,f);else if(o is Type t)il.Emit(c.opcode,t);else if(o is string s)il.Emit(c.opcode,s);else if(o is Label l)il.Emit(c.opcode,l);else if(o is Label[] la)il.Emit(c.opcode,la);else if(o is double d)il.Emit(c.opcode,d);else if(o is float fl)il.Emit(c.opcode,fl);else if(o is long lng)il.Emit(c.opcode,lng);else if(o is sbyte sb)il.Emit(c.opcode,sb);else if(o is int n){if(c.opcode.OperandType==OperandType.ShortInlineVar)il.Emit(c.opcode,(byte)n);else if(c.opcode.OperandType==OperandType.InlineVar)il.Emit(c.opcode,(short)n);else il.Emit(c.opcode,n);}else throw new Exception("Cannot emit "+o);}
static void VerifyStack(List<CodeInstruction> codes,MethodInfo method){var labels=new Dictionary<Label,int>();for(int j=0;j<codes.Count;j++)foreach(var l in codes[j].labels)labels[l]=j;var seen=new Dictionary<int,int>();var queue=new Queue<(int i,int depth)>();queue.Enqueue((0,0));while(queue.Count>0){var(i,depth)=queue.Dequeue();if(seen.TryGetValue(i,out var prev)){if(prev!=depth)throw new Exception("Stack merge mismatch at "+i);continue;}seen[i]=depth;var c=codes[i];int pop=Count(c.opcode.StackBehaviourPop),push=Count(c.opcode.StackBehaviourPush);if(c.opcode==OpCodes.Call||c.opcode==OpCodes.Callvirt||c.opcode==OpCodes.Newobj){var m=(MethodBase)c.operand;pop=m.GetParameters().Length+(!m.IsStatic&&c.opcode!=OpCodes.Newobj?1:0);push=c.opcode==OpCodes.Newobj||m is MethodInfo mi&&mi.ReturnType!=typeof(void)?1:0;}else if(c.opcode==OpCodes.Ret){pop=method.ReturnType==typeof(void)?0:1;push=0;}if(depth<pop)throw new Exception("Stack underflow at "+i+" "+c);var next=depth-pop+push;if(c.opcode==OpCodes.Ret){if(next!=0)throw new Exception("Nonempty return stack");continue;}if(c.opcode.FlowControl==FlowControl.Throw)continue;if(c.opcode.FlowControl is FlowControl.Branch or FlowControl.Cond_Branch){if(c.operand is Label l)queue.Enqueue((labels[l],next));else foreach(var l2 in (Label[])c.operand)queue.Enqueue((labels[l2],next));if(c.opcode.FlowControl==FlowControl.Branch)continue;}if(i+1<codes.Count)queue.Enqueue((i+1,next));}}
static int Count(StackBehaviour b)=>b switch{StackBehaviour.Pop0 or StackBehaviour.Push0=>0,StackBehaviour.Pop1 or StackBehaviour.Popi or StackBehaviour.Popref or StackBehaviour.Push1 or StackBehaviour.Pushi or StackBehaviour.Pushi8 or StackBehaviour.Pushr4 or StackBehaviour.Pushr8 or StackBehaviour.Pushref=>1,StackBehaviour.Pop1_pop1 or StackBehaviour.Popi_pop1 or StackBehaviour.Popi_popi or StackBehaviour.Popi_popi8 or StackBehaviour.Popi_popr4 or StackBehaviour.Popi_popr8 or StackBehaviour.Popref_pop1 or StackBehaviour.Popref_popi or StackBehaviour.Push1_push1=>2,StackBehaviour.Popi_popi_popi or StackBehaviour.Popref_popi_popi or StackBehaviour.Popref_popi_popi8 or StackBehaviour.Popref_popi_popr4 or StackBehaviour.Popref_popi_popr8 or StackBehaviour.Popref_popi_popref or StackBehaviour.Popref_popi_pop1=>3,StackBehaviour.Varpop or StackBehaviour.Varpush=>0,_=>throw new Exception("Unknown stack behavior "+b)};
