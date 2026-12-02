using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using ASSBodyFix;
using HarmonyLib;
using KSP.UI;
using KSP.UI.Screens;

internal static class UnitRegression
{
    private static int checks;
    private static void Check(bool condition,string message) { checks++; if(!condition) throw new Exception(message); }
    private static string Color(string value) { return "<color=#b8f4d1>"+value+"</color>"; }
    private static FieldInfo Field(Type type,string name) { return type.GetField(name); }
    private static MethodInfo Method(Type type,string name) { return type.GetMethod(name); }
    private static void Emit(ILGenerator il,CodeInstruction c)
    {
        foreach(var label in c.labels) il.MarkLabel(label);
        if(c.operand==null) il.Emit(c.opcode);
        else if(c.operand is MethodInfo) il.Emit(c.opcode,(MethodInfo)c.operand);
        else if(c.operand is FieldInfo) il.Emit(c.opcode,(FieldInfo)c.operand);
        else if(c.operand is Label) il.Emit(c.opcode,(Label)c.operand);
        else if(c.operand is string) il.Emit(c.opcode,(string)c.operand);
        else if(c.operand is double) il.Emit(c.opcode,(double)c.operand);
        else throw new Exception("Unsupported fixture operand");
    }
    private static void LoadBody(List<CodeInstruction> codes,bool kop)
    {
        if(kop) codes.Add(new CodeInstruction(OpCodes.Ldarg_1));
        else
        {
            codes.Add(new CodeInstruction(OpCodes.Ldarg_0));
            codes.Add(new CodeInstruction(OpCodes.Ldfld,Field(typeof(KbApp_PlanetParameters),"currentBody")));
        }
    }
    private static void LoadList(List<CodeInstruction> codes,bool kop)
    {
        if(kop) codes.Add(new CodeInstruction(OpCodes.Ldarg_2));
        else
        {
            codes.Add(new CodeInstruction(OpCodes.Ldarg_0));
            codes.Add(new CodeInstruction(OpCodes.Ldfld,Field(typeof(KbApp_PlanetParameters),"cascadingList")));
        }
    }
    private static void Row(List<CodeInstruction> codes,bool kop,ILGenerator il,string label,string field,string unit,double divisor)
    {
        var concat=typeof(string).GetMethod("Concat",new[]{typeof(string),typeof(string)});
        LoadList(codes,kop);
        codes.Add(new CodeInstruction(OpCodes.Ldstr,label));
        codes.Add(new CodeInstruction(OpCodes.Call,Method(typeof(KSP.Localization.Localizer),"Format")));
        LoadBody(codes,kop);
        codes.Add(new CodeInstruction(OpCodes.Ldfld,Field(typeof(CelestialBody),field)));
        if(divisor!=1.0)
        {
            codes.Add(new CodeInstruction(OpCodes.Ldc_R8,divisor));
            codes.Add(new CodeInstruction(OpCodes.Div));
        }
        codes.Add(new CodeInstruction(OpCodes.Ldstr,"0.#####"));
        codes.Add(new CodeInstruction(OpCodes.Call,Method(typeof(KSPUtil),"LocalizeNumber")));
        codes.Add(new CodeInstruction(OpCodes.Ldstr," "));
        codes.Add(new CodeInstruction(OpCodes.Call,concat));
        codes.Add(new CodeInstruction(OpCodes.Ldstr,unit));
        codes.Add(new CodeInstruction(OpCodes.Call,Method(typeof(KSP.Localization.Localizer),"Format")));
        codes.Add(new CodeInstruction(OpCodes.Call,concat));
        Label incoming=il.DefineLabel();
        codes.Add(new CodeInstruction(OpCodes.Br,incoming));
        codes.Add(new CodeInstruction(OpCodes.Callvirt,Method(typeof(GenericCascadingList),"CreateBody")){labels=new List<Label>{incoming}});
        codes.Add(new CodeInstruction(OpCodes.Pop));
    }
    private static List<CodeInstruction> AtmosphereFixture(bool kop,ILGenerator il)
    {
        var codes=new List<CodeInstruction>();
        Label done=il.DefineLabel();
        LoadBody(codes,kop);
        codes.Add(new CodeInstruction(OpCodes.Ldfld,Field(typeof(CelestialBody),"atmosphere")));
        codes.Add(new CodeInstruction(OpCodes.Brfalse,done));
        if(kop)
        {
            LoadBody(codes,true);
            codes.Add(new CodeInstruction(OpCodes.Ldfld,Field(typeof(CelestialBody),"atmospherePressureSeaLevel")));
            codes.Add(new CodeInstruction(OpCodes.Ldc_R8,0.0));
            codes.Add(new CodeInstruction(OpCodes.Cgt));
            codes.Add(new CodeInstruction(OpCodes.Brfalse,done));
        }
        Row(codes,kop,il,"#autoLOC_462456","atmospherePressureSeaLevel","#autoLOC_7001419",101.324996948242);
        Row(codes,kop,il,"#autoLOC_462459","atmosphereTemperatureSeaLevel","#autoLOC_7001406",1.0);
        codes.Add(new CodeInstruction(OpCodes.Ret){labels=new List<Label>{done}});
        return codes;
    }
    public static int Run()
    {
        checks=0;
        var pressures=new Dictionary<double,string>
        {
            {0,"0 Pa"},{0.000000000001,"1E-9 Pa"},{0.000001,"0.001 Pa"},
            {0.00502,"5.02 Pa"},{0.999,"999 Pa"},{1,"1 kPa"},{5.02,"5.02 kPa"},
            {101.324,"101.324 kPa"},{101.324996948242,"1 atm"},{101.325,"1 atm"},
            {202.65,"2 atm"},{101325000,"1E+6 atm"}
        };
        foreach(var pair in pressures)
        {
            var b=new CelestialBody {atmospherePressureSeaLevel=pair.Key};
            Check(PressurePatch.FormatPressure("STOCK",b)==Color(pair.Value),"Pressure conversion "+pair.Key);
            Check(b.atmospherePressureSeaLevel==pair.Key,"Pressure source unchanged");
        }
        var gravities=new Dictionary<double,string>
        {
            {0,"0 m/s²"},{1,"9.807 m/s²"},{0.38323,"3.758 m/s²"},
            {0.00005,"4.903E-4 m/s²"},{0.000000001,"9.807E-9 m/s²"},{1000000,"9.807E+6 m/s²"}
        };
        foreach(var pair in gravities)
        {
            var b=new CelestialBody {GeeASL=pair.Key};
            Check(GravityPatch.FormatGravity("STOCK",b)==Color(pair.Value),"SI gravity "+pair.Key);
            Check(b.GeeASL==pair.Key,"Gravity source unchanged");
        }
        foreach(double bad in new[]{-1.0,double.NaN,double.NegativeInfinity,double.PositiveInfinity})
        {
            Check(PressurePatch.FormatPressure("exact pressure",new CelestialBody{atmospherePressureSeaLevel=bad})=="exact pressure","Invalid pressure retained");
            Check(GravityPatch.FormatGravity("exact gravity",new CelestialBody{GeeASL=bad})=="exact gravity","Invalid gravity retained");
        }
        Check(PressurePatch.FormatPressure("NULL",null)=="NULL","Null pressure retained");
        Check(GravityPatch.FormatGravity("NULL",null)=="NULL","Null gravity retained");
        PhysicsGlobals.GravitationalAcceleration=10.0;
        Check(GravityPatch.FormatGravity("STOCK",new CelestialBody{GeeASL=0.1})==Color("1 m/s²"),"Gravity uses game acceleration constant");
        PhysicsGlobals.GravitationalAcceleration=9.80665;
        KSPUtil.Culture=CultureInfo.GetCultureInfo("de-DE");
        Check(PressurePatch.FormatPressure("STOCK",new CelestialBody{atmospherePressureSeaLevel=5.02})==Color("5,02 kPa"),"Pressure local numeric formatting");
        Check(GravityPatch.FormatGravity("STOCK",new CelestialBody{GeeASL=0.00005})==Color("4,903E-4 m/s²"),"Gravity local scientific formatting");
        KSPUtil.Culture=CultureInfo.InvariantCulture;

        var stockDm=new DynamicMethod("CombinedStockAtmosphere",typeof(void),new[]{typeof(KbApp_PlanetParameters)},typeof(UnitRegression).Module,true);
        var stockIl=stockDm.GetILGenerator();
        var stockOriginal=AtmosphereFixture(false,stockIl);
        var stockPatched=AtmosphericPanelPatch.Transpiler(stockOriginal).ToList();
        Check(stockPatched.Count==stockOriginal.Count+6,"Stock wrapper installs both pressure and temperature");
        foreach(var c in stockPatched) Emit(stockIl,c);
        var stock=(Action<KbApp_PlanetParameters>)stockDm.CreateDelegate(typeof(Action<KbApp_PlanetParameters>));
        var kopDm=new DynamicMethod("CombinedKopAtmosphere",typeof(void),new[]{typeof(object),typeof(CelestialBody),typeof(GenericCascadingList)},typeof(UnitRegression).Module,true);
        var kopIl=kopDm.GetILGenerator();
        var kopOriginal=AtmosphereFixture(true,kopIl);
        var kopPatched=KopernicusAtmosphericPanelPatch.Transpiler(kopOriginal).ToList();
        Check(kopPatched.Count==kopOriginal.Count+4,"Kop wrapper installs both pressure and temperature");
        foreach(var c in kopPatched) Emit(kopIl,c);
        var kop=(Action<object,CelestialBody,GenericCascadingList>)kopDm.CreateDelegate(typeof(Action<object,CelestialBody,GenericCascadingList>));
        foreach(string language in new[]{"en-us","zh-cn"})
        {
            KSP.Localization.Localizer.Language=language;
            foreach(var pair in pressures.Where(p=>p.Key>0 && p.Key<1000000))
            {
                var body=new CelestialBody{atmosphere=true,atmospherePressureSeaLevel=pair.Key,atmosphereTemperatureSeaLevel=304.44};
                var panel=new KbApp_PlanetParameters{currentBody=body};
                stock(panel);
                Check(panel.cascadingList.Values.SequenceEqual(new[]{Color(pair.Value),Color("31.29 °C")}),"Stock combined values "+pair.Key+language);
                panel.cascadingList.Clear();
                kop(new object(),body,panel.cascadingList);
                Check(panel.cascadingList.Values.SequenceEqual(new[]{Color(pair.Value),Color("31.29 °C")}),"Kop rebuild retains both converted values "+pair.Key+language);
                Check(panel.cascadingList.Labels.SequenceEqual(new[]{KSP.Localization.Localizer.Format("#autoLOC_462456"),KSP.Localization.Localizer.Format("#autoLOC_7001058")}),"Only temperature label changes in atmosphere panel");
            }
        }
        KSP.Localization.Localizer.Language="en-us";
        foreach(var body in new[]{new CelestialBody{atmosphere=false,atmospherePressureSeaLevel=5.02},new CelestialBody{atmosphere=true,atmospherePressureSeaLevel=0}})
        {
            var panel=new KbApp_PlanetParameters{currentBody=body}; stock(panel);
            Check(panel.cascadingList.Values.Count==(body.atmosphere?2:0),"Stock atmosphere-only visibility rule retained");
            panel.cascadingList.Clear(); kop(new object(),body,panel.cascadingList);
            Check(panel.cascadingList.Values.Count==0,"Kop requires positive pressure and atmosphere");
        }

        var physicalDm=new DynamicMethod("CombinedPhysicalRows",typeof(void),new[]{typeof(KbApp_PlanetParameters)},typeof(UnitRegression).Module,true);
        var physicalIl=physicalDm.GetILGenerator();
        var physicalCodes=new List<CodeInstruction>();
        Row(physicalCodes,false,physicalIl,"#autoLOC_462417","Radius","#autoLOC_7001405",1000);
        Row(physicalCodes,false,physicalIl,"#autoLOC_462429","GeeASL","#autoLOC_7001413",1);
        physicalCodes.Add(new CodeInstruction(OpCodes.Ret));
        var physicalPatched=PhysicalPanelPatch.Transpiler(physicalCodes).ToList();
        Check(physicalPatched.Count==physicalCodes.Count+6,"Physical wrapper installs radius and gravity");
        foreach(var c in physicalPatched) Emit(physicalIl,c);
        var physical=(Action<KbApp_PlanetParameters>)physicalDm.CreateDelegate(typeof(Action<KbApp_PlanetParameters>));
        foreach(string language in new[]{"en-us","zh-cn"})
        {
            KSP.Localization.Localizer.Language=language;
            var panel=new KbApp_PlanetParameters{currentBody=new CelestialBody{Radius=278.719,GeeASL=0.00005}};
            physical(panel);
            Check(panel.cascadingList.Values[0]==" <color=#b8f4d1>278.719 "+(language=="zh-cn"?"米":"m")+"</color>","Radius remains correctly localized with gravity patch");
            Check(panel.cascadingList.Values[1]==Color("4.903E-4 m/s²"),"Dynamic SI gravity never rounds asteroid to zero");
            Check(panel.cascadingList.Labels[1]==(language=="zh-cn"?"海平面重力":"Sea-level gravity"),"Localized custom short gravity label");
        }
        KSP.Localization.Localizer.Language="en-us";
        foreach(string defect in new[]{"label","unit","argument","duplicate","exception"})
        {
            var probeIl=new DynamicMethod("PressureProbe",typeof(void),Type.EmptyTypes).GetILGenerator();
            var codes=AtmosphereFixture(true,probeIl);
            int label=codes.FindIndex(c=>Equals(c.operand,"#autoLOC_462456"));
            int value=codes.FindIndex(label,c=>c.opcode==OpCodes.Ldfld && Equals(c.operand,Field(typeof(CelestialBody),"atmospherePressureSeaLevel")));
            int call=codes.FindIndex(label,c=>c.operand is MethodInfo && ((MethodInfo)c.operand).Name=="CreateBody");
            Label incoming=codes[call].labels[0];
            if(defect=="label") codes[label].operand="wrong label";
            if(defect=="unit") codes[codes.FindIndex(c=>Equals(c.operand,"#autoLOC_7001419"))].operand="wrong unit";
            if(defect=="argument") codes[value-1].opcode=OpCodes.Ldarg_0;
            if(defect=="duplicate") codes.Add(new CodeInstruction(OpCodes.Ldstr,"#autoLOC_462456"));
            if(defect=="exception") codes[call].blocks.Add(new ExceptionBlock(ExceptionBlockType.BeginExceptionBlock));
            var result=KopernicusPressurePatch.Transpiler(codes).ToList();
            Check(result.Count==codes.Count && result[call].labels.Contains(incoming),"Unrecognized Kop pressure pattern remains unchanged: "+defect);
        }
        return checks;
    }
}
