using System.Collections.Immutable;
using System.Globalization;
using System.Reflection;
using System.Reflection.Emit;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.PortableExecutable;
using System.Security.Cryptography;
using System.Text.Json;

record Addon(string Type, int Startup, bool Once, string Blob);
record AttributeData(string Type, string Blob, string? StringValue);
record Ref(string Name, string Version);
record MethodBodyData(int MaxStack, bool InitLocals, string[] Locals, string[] Instructions, string[] ExceptionRegions);
record AssemblyData(string Path, string Sha256, string Name, string Version, string MetadataVersion,
    string Machine, string CorFlags, Addon[] Addons, Ref[] References, AttributeData[] Attributes,
    Dictionary<string,MethodBodyData?> Methods);

static class Audit
{
    static readonly Dictionary<ushort,OpCode> Ops = typeof(OpCodes).GetFields(BindingFlags.Public|BindingFlags.Static)
        .Where(f=>f.FieldType==typeof(OpCode)).Select(f=>(OpCode)f.GetValue(null)!).ToDictionary(o=>(ushort)o.Value);

    internal static string TypeName(MetadataReader md, EntityHandle h)
    {
        if(h.IsNil) return "<nil>";
        if(h.Kind==HandleKind.TypeDefinition)
        {
            var t=md.GetTypeDefinition((TypeDefinitionHandle)h);var n=md.GetString(t.Name);var parent=t.GetDeclaringType();
            return parent.IsNil ? md.GetString(t.Namespace)+"."+n : TypeName(md,parent)+"+"+n;
        }
        if(h.Kind==HandleKind.TypeReference)
        {
            var t=md.GetTypeReference((TypeReferenceHandle)h);var n=md.GetString(t.Name);
            return t.ResolutionScope.Kind==HandleKind.TypeReference ? TypeName(md,t.ResolutionScope)+"+"+n : md.GetString(t.Namespace)+"."+n;
        }
        if(h.Kind==HandleKind.TypeSpecification)
            return md.GetTypeSpecification((TypeSpecificationHandle)h).DecodeSignature(new SignatureProvider(),md);
        throw new Exception("Unsupported type token "+h.Kind);
    }

    static string Sig(MethodSignature<string> s) => $"[header={s.Header.RawValue};generic={s.GenericParameterCount};required={s.RequiredParameterCount}]({string.Join(",",s.ParameterTypes)})->{s.ReturnType}";

    static string EntityName(MetadataReader md, EntityHandle h)
    {
        var p=new SignatureProvider();
        switch(h.Kind)
        {
            case HandleKind.TypeDefinition: case HandleKind.TypeReference: case HandleKind.TypeSpecification: return TypeName(md,h);
            case HandleKind.MethodDefinition:
                var m=md.GetMethodDefinition((MethodDefinitionHandle)h);
                return TypeName(md,m.GetDeclaringType())+"::"+md.GetString(m.Name)+Sig(m.DecodeSignature(p,md));
            case HandleKind.FieldDefinition:
                var f=md.GetFieldDefinition((FieldDefinitionHandle)h);
                return TypeName(md,f.GetDeclaringType())+"::"+md.GetString(f.Name)+":"+f.DecodeSignature(p,md);
            case HandleKind.MemberReference:
                var r=md.GetMemberReference((MemberReferenceHandle)h);
                return EntityName(md,r.Parent)+"::"+md.GetString(r.Name)+(r.GetKind()==MemberReferenceKind.Method ? Sig(r.DecodeMethodSignature(p,md)) : ":"+r.DecodeFieldSignature(p,md));
            case HandleKind.MethodSpecification:
                var ms=md.GetMethodSpecification((MethodSpecificationHandle)h);
                return EntityName(md,ms.Method)+"<"+string.Join(",",ms.DecodeSignature(p,md))+">";
            case HandleKind.ModuleReference:return "module:"+md.GetString(md.GetModuleReference((ModuleReferenceHandle)h).Name);
            case HandleKind.StandaloneSignature:return "signature:"+Convert.ToHexString(md.GetBlobBytes(md.GetStandaloneSignature((StandaloneSignatureHandle)h).Signature));
            default:throw new Exception("Unsupported IL token "+h.Kind);
        }
    }

    static string AttributeType(MetadataReader md,CustomAttribute a)
    {
        if(a.Constructor.Kind==HandleKind.MemberReference)
            return TypeName(md,md.GetMemberReference((MemberReferenceHandle)a.Constructor).Parent).TrimStart('.');
        return TypeName(md,md.GetMethodDefinition((MethodDefinitionHandle)a.Constructor).GetDeclaringType()).TrimStart('.');
    }

    static MethodBodyData ReadBody(MetadataReader md,MethodBodyBlock body)
    {
        byte[] il=body.GetILBytes()!;var lines=new List<string>();int i=0;
        while(i<il.Length)
        {
            int pos=i;ushort code=il[i++];if(code==0xfe)code=(ushort)(0xfe00|il[i++]);
            if(!Ops.TryGetValue(code,out var op))throw new Exception("Unknown opcode");
            string val="";int size=0;
            switch(op.OperandType)
            {
                case OperandType.InlineNone:break;
                case OperandType.ShortInlineI:size=1;val=((sbyte)il[i]).ToString(CultureInfo.InvariantCulture);break;
                case OperandType.ShortInlineVar:size=1;val=il[i].ToString(CultureInfo.InvariantCulture);break;
                case OperandType.InlineVar:size=2;val=BitConverter.ToUInt16(il,i).ToString(CultureInfo.InvariantCulture);break;
                case OperandType.InlineI:size=4;val=BitConverter.ToInt32(il,i).ToString(CultureInfo.InvariantCulture);break;
                case OperandType.InlineI8:size=8;val=BitConverter.ToInt64(il,i).ToString(CultureInfo.InvariantCulture);break;
                case OperandType.ShortInlineR:size=4;val=BitConverter.ToSingle(il,i).ToString("R",CultureInfo.InvariantCulture);break;
                case OperandType.InlineR:size=8;val=BitConverter.ToDouble(il,i).ToString("R",CultureInfo.InvariantCulture);break;
                case OperandType.ShortInlineBrTarget:size=1;val=(i+1+(sbyte)il[i]).ToString("x4");break;
                case OperandType.InlineBrTarget:size=4;val=(i+4+BitConverter.ToInt32(il,i)).ToString("x4");break;
                case OperandType.InlineSwitch:
                    int n=BitConverter.ToInt32(il,i);size=4+4*n;int targetBase=i+size;
                    val=string.Join(",",Enumerable.Range(0,n).Select(j=>(targetBase+BitConverter.ToInt32(il,i+4+4*j)).ToString("x4")));break;
                case OperandType.InlineString:
                    size=4;val=JsonSerializer.Serialize(md.GetUserString(MetadataTokens.UserStringHandle(BitConverter.ToInt32(il,i)&0xffffff)));break;
                default:size=4;val=EntityName(md,MetadataTokens.EntityHandle(BitConverter.ToInt32(il,i)));break;
            }
            i+=size;lines.Add(pos.ToString("x4")+" "+op.Name+" "+val);
        }
        string[] locals=body.LocalSignature.IsNil?Array.Empty<string>():md.GetStandaloneSignature(body.LocalSignature).DecodeLocalSignature(new SignatureProvider(),md).ToArray();
        string[] regions=body.ExceptionRegions.Select(e=>e.Kind+" try="+e.TryOffset+":"+e.TryLength+" handler="+e.HandlerOffset+":"+e.HandlerLength+" filter="+e.FilterOffset+" catch="+(e.CatchType.IsNil?"nil":EntityName(md,e.CatchType))).ToArray();
        return new(body.MaxStack,body.LocalVariablesInitialized,locals,lines.ToArray(),regions);
    }

    internal static AssemblyData Read(string path)
    {
        using var f=File.OpenRead(path);using var pe=new PEReader(f);var md=pe.GetMetadataReader();var ad=md.GetAssemblyDefinition();
        var addons=new List<Addon>();var attrs=new List<AttributeData>();var methods=new Dictionary<string,MethodBodyData?>();
        foreach(var th in md.TypeDefinitions)
            foreach(var ah in md.GetTypeDefinition(th).GetCustomAttributes())
            {
                var a=md.GetCustomAttribute(ah);if(AttributeType(md,a)!="KSPAddon")continue;
                var b=md.GetBlobReader(a.Value);if(b.ReadUInt16()!=1)throw new Exception("Attribute prolog");
                addons.Add(new(TypeName(md,th),b.ReadInt32(),b.ReadBoolean(),Convert.ToHexString(md.GetBlobBytes(a.Value))));
            }
        foreach(var ah in ad.GetCustomAttributes())
        {
            var a=md.GetCustomAttribute(ah);var n=AttributeType(md,a);var b=md.GetBlobReader(a.Value);b.ReadUInt16();string? s=null;
            if(n is "System.Runtime.Versioning.TargetFrameworkAttribute" or "System.Reflection.AssemblyTitleAttribute" or "System.Reflection.AssemblyFileVersionAttribute" or "KSPAssembly")s=b.ReadSerializedString();
            attrs.Add(new(n,Convert.ToHexString(md.GetBlobBytes(a.Value)),s));
        }
        foreach(var mh in md.MethodDefinitions)
        {
            var m=md.GetMethodDefinition(mh);methods.Add(EntityName(md,mh),m.RelativeVirtualAddress==0?null:ReadBody(md,pe.GetMethodBody(m.RelativeVirtualAddress)));
        }
        var refs=md.AssemblyReferences.Select(h=>{var r=md.GetAssemblyReference(h);return new Ref(md.GetString(r.Name),r.Version.ToString());}).ToArray();
        return new(Path.GetFullPath(path),Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path))).ToLowerInvariant(),md.GetString(ad.Name),ad.Version.ToString(),md.MetadataVersion,pe.PEHeaders.CoffHeader.Machine.ToString(),pe.PEHeaders.CorHeader!.Flags.ToString(),addons.ToArray(),refs,attrs.ToArray(),methods);
    }

    static int Main(string[] args)
    {
        var before=Read(args[0]);var after=Read(args[1]);var opts=new JsonSerializerOptions{WriteIndented=true};
        if(args.Length>3&&after.Sha256!=args[3])throw new Exception("Final DLL hash differs from expected immutable artifact");
        string[] missing=before.Methods.Keys.Except(after.Methods.Keys).Order().ToArray();
        string[] changed=before.Methods.Where(kv=>after.Methods.TryGetValue(kv.Key,out var b)&&JsonSerializer.Serialize(kv.Value)!=JsonSerializer.Serialize(b)).Select(kv=>kv.Key).Order().ToArray();
        string[] added=after.Methods.Keys.Except(before.Methods.Keys).Order().ToArray();
        var addedReferences=after.References.Where(r=>!before.References.Contains(r)).ToArray();
        string? frameworkPath=args.Length>4?Path.GetFullPath(args[4]):null;
        bool installedFrameworkVerified=false;
        if(frameworkPath!=null)
        {
            using var f=File.OpenRead(frameworkPath);using var pe=new PEReader(f);var md=pe.GetMetadataReader();var a=md.GetAssemblyDefinition();
            installedFrameworkVerified=md.GetString(a.Name)=="System"&&a.Version.ToString()=="4.0.0.0";
        }
        var checks=new Dictionary<string,bool>{
            ["assembly_identity_preserved"]=after.Name==before.Name&&after.Name=="ASS_BodyFix",
            ["version_140"]=after.Version=="1.4.0.0",
            ["old_version_130"]=before.Version=="1.3.0.0",
            ["file_version_140"]=after.Attributes.Any(a=>a.Type=="System.Reflection.AssemblyFileVersionAttribute"&&a.StringValue=="1.4.0.0"),
            ["framework_472"]=after.Attributes.Any(a=>a.Type=="System.Runtime.Versioning.TargetFrameworkAttribute"&&a.StringValue==".NETFramework,Version=v4.7.2"),
            ["anycpu_ilonly"]=after.Machine=="I386"&&after.CorFlags=="ILOnly",
            ["all_existing_methods_unchanged"]=missing.Length==0&&changed.Length==0,
            ["all_old_addon_attributes_identical"]=before.Addons.All(a=>after.Addons.Any(n=>n.Type==a.Type&&n.Blob==a.Blob)),
            ["exactly_one_addon_added"]=after.Addons.Length==before.Addons.Length+1&&after.Addons.Length==8,
            ["visual_loader_startup"]=after.Addons.Any(a=>a.Type=="ASSBodyFix.StellarVisualLightingLoader"&&a.Startup==2&&a.Once),
            ["all_existing_references_preserved"]=before.References.All(r=>after.References.Contains(r)),
            ["only_system_framework_reference_added"]=addedReferences.Length==1&&addedReferences[0]==new Ref("System","4.0.0.0"),
            ["added_system_framework_supplied_by_game"]=installedFrameworkVerified,
            ["no_hard_kopernicus_or_mfi_dependency"]=!after.References.Any(r=>r.Name is "Kopernicus" or "ModularFlightIntegrator"),
            ["no_new_runtime_dependencies"]=!after.References.Any(r=>r.Name is "System.Runtime" or "System.Private.CoreLib"),
            ["added_methods_only_visual_types"]=added.All(m=>m.StartsWith("ASSBodyFix.StellarVisual",StringComparison.Ordinal))
        };
        var report=new {passed=checks.Values.All(v=>v),checks,oldSha256=before.Sha256,newSha256=after.Sha256,oldMethodCount=before.Methods.Count,newMethodCount=after.Methods.Count,changedExistingMethods=changed,missingExistingMethods=missing,addedMethods=added,addedReferences,frameworkPath,metadata=new {before=before with {Methods=new()},after=after with {Methods=new()}},comparison="Metadata-token-independent complete IL comparison including nested declaring types, method/field signatures, generic instantiations, string/numeric literals, relative branch/switch targets, local signatures, exception regions, InitLocals and MaxStack. The added System 4.0.0.0 framework reference is verified against the installed game's System.dll; it is not a new third-party dependency. No game or Unity native execution is performed."};
        Directory.CreateDirectory(args[2]);File.WriteAllText(Path.Combine(args[2],"assembly-regression.json"),JsonSerializer.Serialize(report,opts)+"\n");
        File.WriteAllText(Path.Combine(args[2],"before-methods.json"),JsonSerializer.Serialize(before.Methods,opts)+"\n");
        File.WriteAllText(Path.Combine(args[2],"after-methods.json"),JsonSerializer.Serialize(after.Methods,opts)+"\n");
        Console.WriteLine(JsonSerializer.Serialize(new {report.passed,report.checks,report.oldMethodCount,report.newMethodCount,report.changedExistingMethods,report.missingExistingMethods,report.newSha256},opts));
        return report.passed?0:1;
    }
}

sealed class SignatureProvider:ISignatureTypeProvider<string,MetadataReader>
{
    public string GetArrayType(string e,ArrayShape s)=>e+"[rank="+s.Rank+";sizes="+string.Join(",",s.Sizes)+";lower="+string.Join(",",s.LowerBounds)+"]";
    public string GetByReferenceType(string e)=>e+"&";
    public string GetFunctionPointerType(MethodSignature<string> s)=>"fnptr("+string.Join(",",s.ParameterTypes)+")->"+s.ReturnType;
    public string GetGenericInstantiation(string t,ImmutableArray<string> a)=>t+"<"+string.Join(",",a)+">";
    public string GetGenericMethodParameter(MetadataReader c,int i)=>"!!"+i;
    public string GetGenericTypeParameter(MetadataReader c,int i)=>"!"+i;
    public string GetModifiedType(string m,string u,bool r)=>u+(r?" modreq(":" modopt(")+m+")";
    public string GetPinnedType(string e)=>e+" pinned";
    public string GetPointerType(string e)=>e+"*";
    public string GetPrimitiveType(PrimitiveTypeCode c)=>c.ToString();
    public string GetSZArrayType(string e)=>e+"[]";
    public string GetTypeFromDefinition(MetadataReader r,TypeDefinitionHandle h,byte k)=>Audit.TypeName(r,h);
    public string GetTypeFromReference(MetadataReader r,TypeReferenceHandle h,byte k)=>Audit.TypeName(r,h);
    public string GetTypeFromSpecification(MetadataReader r,MetadataReader c,TypeSpecificationHandle h,byte k)=>r.GetTypeSpecification(h).DecodeSignature(this,r);
}
