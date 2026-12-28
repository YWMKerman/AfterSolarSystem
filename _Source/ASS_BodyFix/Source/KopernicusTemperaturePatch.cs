using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using KSP.UI;
using UnityEngine;

namespace ASSBodyFix
{
    // Kopernicus rebuilds the atmospheric panel in CallbackAfterActivate.
    // Its replacement method takes the body as argument 1 (not a panel field).
    // Resolve the optional dependency at runtime; never ship or modify its DLL.
    internal static class KopernicusTemperaturePatch
    {
        private const string TypeName = "Kopernicus.RuntimeUtility.RuntimeUtility";

        internal static MethodInfo FindTarget(Type type)
        {
            if (type == null) return null;
            MethodInfo target = type.GetMethod("CreateAtmosphericCharacteristics",
                BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public,
                null, new[] { typeof(CelestialBody), typeof(GenericCascadingList) }, null);
            if (target == null || target.IsStatic) return null;
            // Reflection's default binder also accepts assignable parameters
            // such as object; the body argument must have the exact game type.
            ParameterInfo[] args = target.GetParameters();
            return args.Length == 2 && args[0].ParameterType == typeof(CelestialBody)
                && args[1].ParameterType == typeof(GenericCascadingList) ? target : null;
        }

        internal static void Install(Harmony harmony)
        {
            var visited = new HashSet<MethodInfo>();
            foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                try
                {
                    Type type = assembly.GetType(TypeName, false);
                    if (type == null) continue;
                    MethodInfo target = FindTarget(type);
                    if (target == null)
                    {
                        Debug.LogWarning("[ASS_BodyFix] Kopernicus atmosphere panel signature not recognized in "
                            + assembly.GetName().Name + "; leaving it unchanged.");
                        continue;
                    }
                    if (!visited.Add(target)) continue;
                    harmony.Patch(target, transpiler: new HarmonyMethod(typeof(KopernicusAtmosphericPanelPatch), nameof(Transpiler)));
                }
                catch (Exception exception)
                {
                    Debug.LogError("[ASS_BodyFix] Could not patch the Kopernicus atmosphere panel in "
                        + assembly.GetName().Name + ": " + exception);
                }
            }
        }

        public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var codes = new List<CodeInstruction>(instructions);
            FieldInfo valueField = AccessTools.Field(typeof(CelestialBody), "atmosphereTemperatureSeaLevel");
            MethodInfo formatter = AccessTools.Method(typeof(TemperaturePatch), nameof(TemperaturePatch.FormatTemperature));
            int labelIndex = -1, labelCount = 0;
            for (int i = 0; i < codes.Count; i++)
            {
                if (!IsString(codes[i], "#autoLOC_462459")) continue;
                labelIndex = i;
                labelCount++;
            }

            int insertAt = -1;
            bool readsTemperatureFromBodyArgument = false, hasKelvinUnit = false;
            if (labelCount == 1 && valueField != null && formatter != null)
            {
                for (int i = labelIndex + 1; i < codes.Count; i++)
                {
                    CodeInstruction code = codes[i];
                    if (code.opcode == OpCodes.Ldfld && Equals(code.operand, valueField)
                        && codes[i - 1].opcode == OpCodes.Ldarg_1)
                        readsTemperatureFromBodyArgument = true;
                    if (IsString(code, "#autoLOC_7001406")) hasKelvinUnit = true;
                    MethodInfo method = code.operand as MethodInfo;
                    if ((code.opcode == OpCodes.Call || code.opcode == OpCodes.Callvirt)
                        && method != null && method.DeclaringType == typeof(GenericCascadingList)
                        && method.Name == "CreateBody")
                    {
                        ParameterInfo[] args = method.GetParameters();
                        if (!method.IsStatic && args.Length == 2
                            && args[0].ParameterType == typeof(string) && args[1].ParameterType == typeof(string)
                            && readsTemperatureFromBodyArgument && hasKelvinUnit && code.blocks.Count == 0)
                            insertAt = i;
                        break;
                    }
                }
            }
            if (insertAt < 0)
            {
                Debug.LogWarning("[ASS_BodyFix] Expected Kopernicus temperature row not found; leaving method unchanged.");
                return codes;
            }

            // Stack: list, label, formatted Kelvin. Read argument 1 to replace
            // only the value, preserving Kopernicus's atmosphere visibility rule.
            var loadBody = new CodeInstruction(OpCodes.Ldarg_1);
            loadBody.labels.AddRange(codes[insertAt].labels);
            codes[insertAt].labels.Clear();
            codes[labelIndex].operand = "#autoLOC_7001058";
            codes.InsertRange(insertAt, new[] { loadBody, new CodeInstruction(OpCodes.Call, formatter) });
            Debug.Log("[ASS_BodyFix] Installed Kopernicus panel display: temperature in Celsius (v1.0.2).");
            return codes;
        }

        private static bool IsString(CodeInstruction code, string value)
        {
            return code.opcode == OpCodes.Ldstr && Equals(code.operand, value);
        }
    }
}
