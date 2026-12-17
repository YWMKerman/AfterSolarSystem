using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.Versioning;
using HarmonyLib;
using KSP.Localization;
using KSP.UI;
using KSP.UI.Screens;
using UnityEngine;

[assembly: AssemblyTitle("ASS_BodyFix")]
[assembly: AssemblyDescription("Celestial-body display, cameras, KSC terrain recovery, launch sites, EVE map clouds, stellar radiation and automatic stellar lighting, configurable visual ellipsoids and gas giant descent.")]
[assembly: AssemblyVersion("1.7.2.0")]
[assembly: AssemblyFileVersion("1.7.4.0")]
[assembly: KSPAssembly("ASS_BodyFix", 1, 7)]
[assembly: TargetFramework(".NETFramework,Version=v4.7.2")]

namespace ASSBodyFix
{
    [KSPAddon(KSPAddon.Startup.MainMenu, true)]
    public sealed class Loader : MonoBehaviour
    {
        private static bool initialized;

        public void Awake()
        {
            if (initialized) return;
            initialized = true;
            var harmony = new Harmony("AfterSolarSystem.ASS_BodyFix.ParameterPanel");
            Install(harmony, "CreatePhysicalCharacteristics", typeof(PhysicalPanelPatch));
            Install(harmony, "CreateAtmosphericCharacteristics", typeof(AtmosphericPanelPatch));
            KopernicusTemperaturePatch.Install(harmony);
        }

        private static void Install(Harmony harmony, string method, Type patch)
        {
            try
            {
                MethodInfo target = AccessTools.Method(typeof(KbApp_PlanetParameters), method);
                if (target == null)
                {
                    Debug.LogWarning("[ASS_BodyFix] Stock panel method not found: " + method);
                    return;
                }
                harmony.Patch(target, transpiler: new HarmonyMethod(patch, "Transpiler"));
            }
            catch (Exception exception)
            {
                Debug.LogError("[ASS_BodyFix] Could not patch " + method + ": " + exception);
            }
        }
    }

    internal static class RadiusPatch
    {
        internal const double MeterThreshold = 1500.0;

        // Only replaces text in the stock parameter panel; never mutates body data.
        internal static string FormatRadius(string stockValue, CelestialBody body)
        {
            if (body == null) return stockValue;
            double radius = body.Radius;
            if (double.IsNaN(radius) || radius < 0.0 || radius >= MeterThreshold)
                return stockValue;
            string format = radius > 0.0 && radius < 0.001 ? "G6" : "0.###";
            return " <color=#b8f4d1>" + KSPUtil.LocalizeNumber(radius, format)
                + " " + Localizer.Format("#autoLOC_7001411") + "</color>";
        }

        public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            return PanelRowPatch.Apply(instructions, "#autoLOC_462417", "Radius", "#autoLOC_7001405",
                AccessTools.Method(typeof(RadiusPatch), nameof(FormatRadius)), null, "radius in meters below 1500 m");
        }
    }

    internal static class TemperaturePatch
    {
        internal static string FormatTemperature(string stockValue, CelestialBody body)
        {
            if (body == null) return stockValue;
            double kelvin = body.atmosphereTemperatureSeaLevel;
            if (double.IsNaN(kelvin) || double.IsInfinity(kelvin) || kelvin < 0.0)
                return stockValue;
            // Preserve the configured reference temperature; this is not a new
            // global mean or a live thermometer measurement at the vessel.
            double celsius = kelvin - 273.15;
            return "<color=#b8f4d1>" + KSPUtil.LocalizeNumber(celsius, "0.##") + " °C</color>";
        }

        public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            return PanelRowPatch.Apply(instructions, "#autoLOC_462459", "atmosphereTemperatureSeaLevel", "#autoLOC_7001406",
                AccessTools.Method(typeof(TemperaturePatch), nameof(FormatTemperature)), "#autoLOC_7001058", "temperature in Celsius");
        }
    }

    internal static class PanelRowPatch
    {
        internal static IEnumerable<CodeInstruction> Apply(IEnumerable<CodeInstruction> instructions,
            string label, string valueFieldName, string unit, MethodInfo formatter, string replacementLabel, string description)
        {
            var codes = new List<CodeInstruction>(instructions);
            FieldInfo bodyField = AccessTools.Field(typeof(KbApp_PlanetParameters), "currentBody");
            FieldInfo valueField = AccessTools.Field(typeof(CelestialBody), valueFieldName);
            int labelIndex = -1, labelCount = 0;
            for (int i = 0; i < codes.Count; i++)
            {
                if (!IsString(codes[i], label)) continue;
                labelIndex = i;
                labelCount++;
            }

            int insertAt = -1;
            bool readsBody = false, readsValue = false, hasUnit = false;
            if (labelCount == 1 && bodyField != null && valueField != null && formatter != null)
            {
                for (int i = labelIndex + 1; i < codes.Count; i++)
                {
                    CodeInstruction code = codes[i];
                    if (code.opcode == OpCodes.Ldfld && Equals(code.operand, bodyField)) readsBody = true;
                    if (code.opcode == OpCodes.Ldfld && Equals(code.operand, valueField)) readsValue = true;
                    if (IsString(code, unit)) hasUnit = true;
                    MethodInfo method = code.operand as MethodInfo;
                    if ((code.opcode == OpCodes.Call || code.opcode == OpCodes.Callvirt)
                        && method != null && method.DeclaringType == typeof(GenericCascadingList)
                        && method.Name == "CreateBody")
                    {
                        ParameterInfo[] args = method.GetParameters();
                        if (!method.IsStatic && args.Length == 2
                            && args[0].ParameterType == typeof(string) && args[1].ParameterType == typeof(string)
                            && readsBody && readsValue && hasUnit && code.blocks.Count == 0)
                            insertAt = i;
                        break;
                    }
                }
            }
            if (insertAt < 0)
            {
                Debug.LogWarning("[ASS_BodyFix] Expected stock row not found (" + description + "); leaving method unchanged.");
                return codes;
            }

            // Stack at CreateBody: list, label, value. Insert body and replace only
            // the value. Branches into CreateBody must first run our formatter.
            var loadThis = new CodeInstruction(OpCodes.Ldarg_0);
            loadThis.labels.AddRange(codes[insertAt].labels);
            codes[insertAt].labels.Clear();
            if (replacementLabel != null) codes[labelIndex].operand = replacementLabel;
            codes.InsertRange(insertAt, new[]
            {
                loadThis,
                new CodeInstruction(OpCodes.Ldfld, bodyField),
                new CodeInstruction(OpCodes.Call, formatter)
            });
            Debug.Log("[ASS_BodyFix] Installed stock panel display: " + description + ".");
            return codes;
        }

        private static bool IsString(CodeInstruction code, string value)
        {
            return code.opcode == OpCodes.Ldstr && Equals(code.operand, value);
        }
    }
}
