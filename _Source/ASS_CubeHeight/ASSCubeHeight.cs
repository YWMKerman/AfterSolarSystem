using System;
using Kopernicus.ConfigParser.Attributes;
using Kopernicus.ConfigParser.BuiltinTypeParsers;
using Kopernicus.ConfigParser.Enumerations;
using Kopernicus.Configuration.ModLoader;

namespace ASSCubeHeight
{
    [RequireConfigType(ConfigType.Node)]
    public sealed class ASSCubeHeight : ModLoader<PQSMod_ASSCubeHeight>
    {
        [ParserTarget("mapXn")] public string MapXn {get{return Mod.mapXn;}set{Mod.mapXn=value;}}
        [ParserTarget("mapXp")] public string MapXp {get{return Mod.mapXp;}set{Mod.mapXp=value;}}
        [ParserTarget("mapYn")] public string MapYn {get{return Mod.mapYn;}set{Mod.mapYn=value;}}
        [ParserTarget("mapYp")] public string MapYp {get{return Mod.mapYp;}set{Mod.mapYp=value;}}
        [ParserTarget("mapZn")] public string MapZn {get{return Mod.mapZn;}set{Mod.mapZn=value;}}
        [ParserTarget("mapZp")] public string MapZp {get{return Mod.mapZp;}set{Mod.mapZp=value;}}
        [ParserTarget("fallbackMap")] public string FallbackMap {get{return Mod.fallbackMap;}set{Mod.fallbackMap=value;}}
        [ParserTarget("offset")] public NumericParser<Double> Offset {get{return Mod.heightMapOffset;}set{Mod.heightMapOffset=value;}}
        [ParserTarget("deformity")] public NumericParser<Double> Deformity {get{return Mod.heightMapDeformity;}set{Mod.heightMapDeformity=value;}}
        [ParserTarget("scaleDeformityByRadius")] public NumericParser<Boolean> Scale {get{return Mod.scaleDeformityByRadius;}set{Mod.scaleDeformityByRadius=value;}}
    }
}
