using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;

namespace ASSBodyFix
{
    // Stock CheckKill treats a missing terrain sample as a shallow solid floor.
    // Only the two no-terrain alternatives change. Real terrain, packed-vessel
    // atmospheric cleanup, part pressure limits and thermal damage stay native.
    [KSPAddon(KSPAddon.Startup.MainMenu, true)]
    public sealed class GasGiantDepth : MonoBehaviour
    {
        private const string Owner = "AfterSolarSystem.ASS_BodyFix.GasGiantDepth";
        private static bool installed;

        public void Awake()
        {
            if (installed) return;
            Harmony harmony = null;
            try
            {
                MethodInfo target = typeof(Vessel).GetMethod("CheckKill",
                    BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance |
                    BindingFlags.DeclaredOnly, null, Type.EmptyTypes, null);
                if (target == null || target.ReturnType != typeof(void) || target.GetMethodBody() == null)
                    throw new InvalidOperationException("Unsupported Vessel.CheckKill signature.");
                Transpile(PatchProcessor.GetOriginalInstructions(target));
                harmony = new Harmony(Owner);
                harmony.Patch(target, transpiler: new HarmonyMethod(typeof(GasGiantDepth), nameof(Transpile)));
                installed = true;
                Debug.Log("[ASS_BodyFix] Minimum altitude on Jupiter, Saturn, Uranus and Neptune: "
                    + MinimumAltitude.ToString("F3", System.Globalization.CultureInfo.InvariantCulture) + " m.");
            }
            catch (Exception ex)
            {
                if (harmony != null) harmony.UnpatchAll(Owner);
                Debug.LogError("[ASS_BodyFix] Gas giant depth patch failed. Stock terrain limits retained. " + ex);
            }
        }

        internal static double Floor(double native, Vessel vessel)
        {
            CelestialBody body = vessel?.orbitDriver?.orbit?.referenceBody;
            if (body == null || !body.atmosphere || body.ocean || body.pqsController != null) return native;
            bool giant = body.bodyName == "Jupiter" || body.bodyName == "Saturn"
                || body.bodyName == "Uranus" || body.bodyName == "Neptune";
            return giant ? MinimumAltitude : native;
        }

        internal static IEnumerable<CodeInstruction> Transpile(IEnumerable<CodeInstruction> instructions)
        {
            var code = new List<CodeInstruction>(instructions);
            int unloaded = UniqueLiteral(code, -0.1d);
            int loaded = UniqueLiteral(code, -250d);
            int compare = loaded + 4;
            // Both missing-terrain paths jump to the same comparison as the real
            // terrain path. Leave branch targets on the original instructions.
            if (loaded != unloaded + 2 || compare >= code.Count ||
                !BranchesTo(code[unloaded + 1], code[compare]) ||
                !BranchesTo(code[loaded + 1], code[compare]) ||
                code[loaded + 2].opcode != OpCodes.Ldarg_0 ||
                code[loaded + 3].opcode != OpCodes.Ldfld ||
                !Equals(code[loaded + 3].operand, typeof(Vessel).GetField("terrainAltitude")) ||
                (code[compare].opcode != OpCodes.Bge_Un && code[compare].opcode != OpCodes.Bge_Un_S))
                throw new InvalidOperationException("Unsupported Vessel.CheckKill terrain branch.");

            MethodInfo helper = typeof(GasGiantDepth).GetMethod(nameof(Floor), BindingFlags.NonPublic | BindingFlags.Static);
            foreach (int i in new[] { loaded, unloaded })
            {
                code.Insert(i + 1, new CodeInstruction(OpCodes.Ldarg_0));
                code.Insert(i + 2, new CodeInstruction(OpCodes.Call, helper));
            }
            return code;
        }

        private static bool BranchesTo(CodeInstruction jump, CodeInstruction destination)
        {
            return (jump.opcode == OpCodes.Br || jump.opcode == OpCodes.Br_S) &&
                jump.operand is Label && destination.labels.Contains((Label)jump.operand);
        }

        private static int UniqueLiteral(List<CodeInstruction> code, double value)
        {
            int index = code.FindIndex(c => c.opcode == OpCodes.Ldc_R8 && Equals(c.operand, value));
            if (index < 0 || code.FindLastIndex(c => c.opcode == OpCodes.Ldc_R8 && Equals(c.operand, value)) != index)
                throw new InvalidOperationException("Missing or ambiguous Vessel.CheckKill threshold.");
            return index;
        }

        // Signed altitude in metres from the 1 bar datum. CheckKill allows equality.
        private const double MinimumAltitude = -1638400.000d;
    }
}
