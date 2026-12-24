using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using KSP.UI;
using UnityEngine;

namespace ASSBodyFix
{
    internal static class CompactValue
    {
        internal static bool IsValid(double value)
        {
            return value >= 0.0 && !double.IsNaN(value) && !double.IsInfinity(value);
        }

        internal static string Format(double value, string unit)
        {
            // Tiny positive pressures and asteroid gravities must not round to 0.
            string format = (value > 0.0 && value < 0.001) || value >= 1000000.0
                ? "0.###E+0" : "0.###";
            return "<color=#b8f4d1>" + KSPUtil.LocalizeNumber(value, format) + " " + unit + "</color>";
        }
    }

    internal static class PressurePatch
    {
        internal const double StandardAtmosphereKPa = 101.325;
        private const double StockFloatAtmosphereKPa = 101.324996948242;

        internal static string FormatPressure(string stockValue, CelestialBody body)
        {
            if (body == null) return stockValue;
            double pressure = body.atmospherePressureSeaLevel; // KSP stores this in kPa.
            if (!CompactValue.IsValid(pressure)) return stockValue;
            // KSP's nominal 1 atm is also stored as a float promoted to double.
            // Normalize only that representation, not a broad interval below 1 atm.
            if (Math.Abs(pressure - StockFloatAtmosphereKPa) < 1e-10)
                pressure = StandardAtmosphereKPa;
            if (pressure < 1.0) return CompactValue.Format(pressure * 1000.0, "Pa");
            if (pressure < StandardAtmosphereKPa) return CompactValue.Format(pressure, "kPa");
            // PhysicsGlobals.KpaToAtmospheres can depend on the homeworld's air
            // pressure. Here atm always means the physical standard atmosphere.
            return CompactValue.Format(pressure / StandardAtmosphereKPa, "atm");
        }

        public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            return PanelRowPatch.Apply(instructions, "#autoLOC_462456", "atmospherePressureSeaLevel", "#autoLOC_7001419",
                AccessTools.Method(typeof(PressurePatch), nameof(FormatPressure)), null, "pressure in Pa, kPa or atm");
        }
    }

    internal static class GravityPatch
    {
        internal static string FormatGravity(string stockValue, CelestialBody body)
        {
            if (body == null || !CompactValue.IsValid(body.GeeASL)) return stockValue;
            // Same conversion KSP uses when deriving gravitational parameters.
            double gravity = body.GeeASL * PhysicsGlobals.GravitationalAcceleration;
            return CompactValue.IsValid(gravity) ? CompactValue.Format(gravity, "m/s²") : stockValue;
        }

        public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            return PanelRowPatch.Apply(instructions, "#autoLOC_462429", "GeeASL", "#autoLOC_7001413",
                AccessTools.Method(typeof(GravityPatch), nameof(FormatGravity)), "#ASS_BodyFix_SeaLevelGravity", "sea-level gravity in m/s²");
        }
    }

    internal static class PhysicalPanelPatch
    {
        public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            return GravityPatch.Transpiler(RadiusPatch.Transpiler(instructions));
        }
    }

    internal static class AtmosphericPanelPatch
    {
        public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            return PressurePatch.Transpiler(TemperaturePatch.Transpiler(instructions));
        }
    }

    internal static class KopernicusAtmosphericPanelPatch
    {
        public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            return KopernicusPressurePatch.Transpiler(KopernicusTemperaturePatch.Transpiler(instructions));
        }
    }

    internal static class KopernicusPressurePatch
    {
        public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var codes = new List<CodeInstruction>(instructions);
            FieldInfo valueField = AccessTools.Field(typeof(CelestialBody), "atmospherePressureSeaLevel");
            MethodInfo formatter = AccessTools.Method(typeof(PressurePatch), nameof(PressurePatch.FormatPressure));
            int labelIndex = -1, labelCount = 0;
            for (int i = 0; i < codes.Count; i++)
            {
                if (!IsString(codes[i], "#autoLOC_462456")) continue;
                labelIndex = i;
                labelCount++;
            }

            int insertAt = -1;
            bool readsPressureFromBodyArgument = false, hasAtmosphereUnit = false;
            if (labelCount == 1 && valueField != null && formatter != null)
            {
                for (int i = labelIndex + 1; i < codes.Count; i++)
                {
                    CodeInstruction code = codes[i];
                    if (code.opcode == OpCodes.Ldfld && Equals(code.operand, valueField)
                        && codes[i - 1].opcode == OpCodes.Ldarg_1)
                        readsPressureFromBodyArgument = true;
                    if (IsString(code, "#autoLOC_7001419")) hasAtmosphereUnit = true;
                    MethodInfo method = code.operand as MethodInfo;
                    if ((code.opcode == OpCodes.Call || code.opcode == OpCodes.Callvirt)
                        && method != null && method.DeclaringType == typeof(GenericCascadingList)
                        && method.Name == "CreateBody")
                    {
                        ParameterInfo[] args = method.GetParameters();
                        if (!method.IsStatic && args.Length == 2
                            && args[0].ParameterType == typeof(string) && args[1].ParameterType == typeof(string)
                            && readsPressureFromBodyArgument && hasAtmosphereUnit && code.blocks.Count == 0)
                            insertAt = i;
                        break;
                    }
                }
            }
            if (insertAt < 0)
            {
                Debug.LogWarning("[ASS_BodyFix] Expected Kopernicus pressure row not found; leaving method unchanged.");
                return codes;
            }

            var loadBody = new CodeInstruction(OpCodes.Ldarg_1);
            loadBody.labels.AddRange(codes[insertAt].labels);
            codes[insertAt].labels.Clear();
            codes.InsertRange(insertAt, new[] { loadBody, new CodeInstruction(OpCodes.Call, formatter) });
            Debug.Log("[ASS_BodyFix] Installed Kopernicus panel display: pressure in Pa, kPa or atm (v1.0.2).");
            return codes;
        }

        private static bool IsString(CodeInstruction code, string value)
        {
            return code.opcode == OpCodes.Ldstr && Equals(code.operand, value);
        }
    }
}
