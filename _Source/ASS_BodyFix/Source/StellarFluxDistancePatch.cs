using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;

namespace ASSBodyFix
{
    // Change only the two assignments of the inverse-square distance. Raycasts,
    // sunlight gates, atmospheric absorption and per-star luminosities stay native.
    internal static class StellarFluxDistancePatch
    {
        private const string StarTypeName = "Kopernicus.Components.KopernicusStar";
        private const BindingFlags Declared = BindingFlags.Public | BindingFlags.NonPublic |
            BindingFlags.Static | BindingFlags.Instance | BindingFlags.DeclaredOnly;

        internal static void Install(Harmony harmony)
        {
            if (harmony == null) throw new ArgumentNullException(nameof(harmony));
            List<MethodInfo> targets = FindTargets();
            // Validate every original before applying any hook. A later Harmony
            // failure is also propagated so the owning loader can roll back its ID.
            foreach (MethodInfo target in targets)
                Rewrite(PatchProcessor.GetOriginalInstructions(target), target);
            foreach (MethodInfo target in targets)
                harmony.Patch(target, transpiler: new HarmonyMethod(
                    typeof(StellarFluxDistancePatch), nameof(Transpile)));
            Debug.Log("[ASS_BodyFix] Stellar centre-distance flux correction installed on " +
                targets.Count + " methods.");
        }

        internal static List<MethodInfo> FindTargets()
        {
            var result = new List<MethodInfo>();
            result.Add(UniqueMethod(typeof(FlightIntegrator), "CalculateSunBodyFlux"));
            // Some installations load both original and retooled Kopernicus
            // assemblies. TypeByName would find only one of these identities.
            foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies()
                .OrderBy(a => a.FullName, StringComparer.Ordinal))
            {
                Type star = assembly.GetType(StarTypeName, false);
                if (star == null) continue;
                result.Add(UniqueMethod(star, "Flux"));
                result.Add(UniqueMethod(star, "CalculateFluxAt"));
            }
            foreach (MethodInfo method in result) ValidateSignature(method);
            return result;
        }

        private static MethodInfo UniqueMethod(Type type, string name)
        {
            MethodInfo[] matches = type.GetMethods(Declared).Where(m => m.Name == name).ToArray();
            if (matches.Length != 1)
                throw new InvalidOperationException("Unsupported stellar flux API: " + type.FullName + "." + name);
            return matches[0];
        }

        private static void ValidateSignature(MethodInfo method)
        {
            if (method == null || method.IsAbstract || method.ContainsGenericParameters || method.GetMethodBody() == null)
                throw new InvalidOperationException("Stellar flux method has no supported IL body.");
            ParameterInfo[] p = method.GetParameters();
            if (method.DeclaringType == typeof(FlightIntegrator) && method.Name == "CalculateSunBodyFlux" &&
                !method.IsStatic && method.ReturnType == typeof(void) && p.Length == 0) return;
            if (method.DeclaringType.FullName == StarTypeName && method.ReturnType == typeof(double))
            {
                if (method.Name == "CalculateFluxAt" && !method.IsStatic && p.Length == 1 &&
                    p[0].ParameterType == typeof(Vessel)) return;
                if (method.Name == "Flux" && method.IsStatic && p.Length == 2 &&
                    p[0].ParameterType.FullName == "ModularFI.ModularFlightIntegrator" &&
                    typeof(FlightIntegrator).IsAssignableFrom(p[0].ParameterType) &&
                    p[1].ParameterType == method.DeclaringType) return;
            }
            throw new InvalidOperationException("Unsupported stellar flux signature: " + method);
        }

        internal static IEnumerable<CodeInstruction> Transpile(IEnumerable<CodeInstruction> instructions,
            MethodBase __originalMethod)
        {
            MethodInfo method = __originalMethod as MethodInfo;
            if (method == null) throw new InvalidOperationException("Unsupported stellar flux target.");
            return Rewrite(instructions, method);
        }

        // Shared with host tests; this never uses height above the photosphere.
        internal static double BoundDistance(double centreDistance, double radius)
        {
            if (double.IsNaN(centreDistance) || double.IsInfinity(centreDistance) || centreDistance < 0 ||
                double.IsNaN(radius) || double.IsInfinity(radius) || radius < 0)
                return double.MaxValue; // Finite safe distance; inverse-square flux becomes zero.
            return Math.Max(1.0, Math.Max(centreDistance, radius));
        }

        internal static double CentreDistance(CelestialBody star, Transform observer)
        {
            if (star == null || observer == null || star.scaledBody == null) return double.MaxValue;
            Vector3d position = ScaledSpace.LocalToScaledSpace((Vector3d)observer.position);
            Vector3d delta = (Vector3d)star.scaledBody.transform.position - position;
            return BoundDistance(delta.magnitude * ScaledSpace.ScaleFactor, star.Radius);
        }

        internal static List<CodeInstruction> Rewrite(IEnumerable<CodeInstruction> instructions, MethodInfo method)
        {
            ValidateSignature(method);
            var code = instructions.Select(Clone).ToList();
            bool stock = method.DeclaringType == typeof(FlightIntegrator);
            bool panel = method.Name == "CalculateFluxAt";
            FieldInfo radius = typeof(CelestialBody).GetField("Radius");
            FieldInfo sun = stock ? typeof(FlightIntegrator).GetField("sunBody", Declared) :
                typeof(Sun).GetField("sun", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            FieldInfo distance = stock ? typeof(FlightIntegrator).GetField("realDistanceToSun", Declared) : null;
            FieldInfo observer = stock ? typeof(FlightIntegrator).GetField("integratorTransform", Declared) : null;
            FieldInfo hit = stock ? typeof(FlightIntegrator).GetField("sunBodyFluxHit", Declared) : null;
            if (radius == null || radius.FieldType != typeof(double) || sun == null || sun.FieldType != typeof(CelestialBody) ||
                (stock && (distance == null || distance.FieldType != typeof(double) || observer == null ||
                observer.FieldType != typeof(Transform) || hit == null || hit.FieldType != typeof(RaycastHit))))
                throw Unsupported(method, "field layout");

            var significant = new List<int>();
            for (int i = 0; i < code.Count; i++)
            {
                if (code[i].opcode == OpCodes.Nop) continue;
                // The distributed stock assembly has harmless dup/pop pairs.
                if (i + 1 < code.Count && code[i].opcode == OpCodes.Dup && code[i + 1].opcode == OpCodes.Pop &&
                    code[i].labels.Count == 0 && code[i + 1].labels.Count == 0 &&
                    code[i].blocks.Count == 0 && code[i + 1].blocks.Count == 0) { i++; continue; }
                significant.Add(i);
            }
            var logical = significant.Select(i => code[i]).ToList();
            int radiusAt = SingleIndex(logical, c => c.opcode == OpCodes.Ldfld && Equals(c.operand, radius), method, "radius read");
            int starCount = stock ? 1 : 2;
            int fallbackStart = radiusAt - starCount - 4;
            if (fallbackStart < 0 || radiusAt + 2 >= logical.Count) throw Unsupported(method, "fallback bounds");
            int centreLocal = LocalIndex(logical[fallbackStart], true, false);
            if (centreLocal < 0 || !LocalIs(method, centreLocal, typeof(double)) ||
                !IsCall(logical[fallbackStart + 1], typeof(ScaledSpace), "get_ScaleFactor") ||
                logical[fallbackStart + 2].opcode != OpCodes.Conv_R8 || logical[fallbackStart + 3].opcode != OpCodes.Mul ||
                logical[radiusAt + 1].opcode != OpCodes.Sub)
                throw Unsupported(method, "centre-distance fallback expression");
            if (stock)
            {
                if (logical[radiusAt - 1].opcode != OpCodes.Ldsfld || !Equals(logical[radiusAt - 1].operand, sun) ||
                    logical[radiusAt + 2].opcode != OpCodes.Stfld || !Equals(logical[radiusAt + 2].operand, distance) ||
                    fallbackStart == 0 || !IsArgument(logical[fallbackStart - 1], 0))
                    throw Unsupported(method, "stock distance store");
            }
            else if (!IsArgument(logical[radiusAt - 2], panel ? 0 : 1) ||
                logical[radiusAt - 1].opcode != OpCodes.Ldfld || !Equals(logical[radiusAt - 1].operand, sun))
                throw Unsupported(method, "per-star radius source");

            int distanceLocal = stock ? -1 : LocalIndex(logical[radiusAt + 2], false, false);
            if (!stock && (distanceLocal < 0 || !LocalIs(method, distanceLocal, typeof(double))))
                throw Unsupported(method, "distance local");
            int rayAt = SingleIndex(logical, c => IsCall(c, typeof(RaycastHit), "get_distance"), method, "ray distance");
            int rayStart = rayAt - (stock ? 4 : 2);
            int rayStore = rayAt + 3;
            if (rayStart < 0 || rayStore >= logical.Count ||
                !IsCall(logical[rayStart], typeof(ScaledSpace), "get_ScaleFactor"))
                throw Unsupported(method, "ray expression bounds");
            if (stock)
            {
                if (rayStart == 0 || !IsArgument(logical[rayStart - 1], 0) ||
                    logical[rayStart + 1].opcode != OpCodes.Conv_R8 || !IsArgument(logical[rayStart + 2], 0) ||
                    logical[rayStart + 3].opcode != OpCodes.Ldflda || !Equals(logical[rayStart + 3].operand, hit) ||
                    logical[rayAt + 1].opcode != OpCodes.Conv_R8 || logical[rayAt + 2].opcode != OpCodes.Mul ||
                    logical[rayStore].opcode != OpCodes.Stfld || !Equals(logical[rayStore].operand, distance))
                    throw Unsupported(method, "stock ray distance expression");
            }
            else
            {
                int hitLocal = LocalIndex(logical[rayStart + 1], true, true);
                if (hitLocal < 0 || !LocalIs(method, hitLocal, typeof(RaycastHit)) ||
                    logical[rayAt + 1].opcode != OpCodes.Mul || logical[rayAt + 2].opcode != OpCodes.Conv_R8 ||
                    LocalIndex(logical[rayStore], false, false) != distanceLocal)
                    throw Unsupported(method, "Kopernicus ray distance expression");
            }

            ValidateUses(logical, method, stock, panel, distance, distanceLocal, radiusAt + 2, rayStore);
            var replacements = new List<int[]> {
                new[] { significant[fallbackStart], significant[radiusAt + 2] },
                new[] { significant[rayStart], significant[rayStore] }
            };
            foreach (int[] range in replacements.OrderByDescending(r => r[0]))
            {
                for (int i = range[0]; i < range[1]; i++)
                    if (code[i].blocks.Count != 0 || (i != range[0] && code[i].labels.Count != 0))
                        throw Unsupported(method, "branch/exception inside distance expression");
                var replacement = new List<CodeInstruction>();
                if (stock) replacement.Add(new CodeInstruction(OpCodes.Ldsfld, sun));
                else
                {
                    replacement.Add(new CodeInstruction(panel ? OpCodes.Ldarg_0 : OpCodes.Ldarg_1));
                    replacement.Add(new CodeInstruction(OpCodes.Ldfld, sun));
                }
                replacement.Add(new CodeInstruction(panel ? OpCodes.Ldarg_1 : OpCodes.Ldarg_0));
                replacement.Add(stock ? new CodeInstruction(OpCodes.Ldfld, observer) :
                    new CodeInstruction(OpCodes.Callvirt, typeof(Component).GetProperty("transform").GetGetMethod()));
                replacement.Add(new CodeInstruction(OpCodes.Call, typeof(StellarFluxDistancePatch).GetMethod(
                    nameof(CentreDistance), BindingFlags.NonPublic | BindingFlags.Static)));
                replacement[0].labels.AddRange(code[range[0]].labels);
                code.RemoveRange(range[0], range[1] - range[0]);
                code.InsertRange(range[0], replacement);
            }
            return code;
        }

        private static void ValidateUses(List<CodeInstruction> code, MethodInfo method, bool stock, bool panel,
            FieldInfo distance, int local, int fallbackStore, int rayStore)
        {
            // Require the native inverse-square calculation and exactly the
            // expected writes; reject changed algorithms rather than half-patching.
            SingleIndex(code, c => IsCall(c, typeof(PhysicsGlobals), "get_SolarLuminosity"), method, "luminosity read");
            SingleIndex(code, c => IsCall(c, typeof(Physics), "Raycast"), method, "occlusion raycast");
            int fourPi = SingleIndex(code, c => c.opcode == OpCodes.Ldc_R8 && c.operand is double &&
                Math.Abs((double)c.operand - 4.0 * Math.PI) < 1e-12, method, "inverse-square constant");
            int step = stock ? 2 : 1;
            if (fourPi + 2 * step + 3 >= code.Count) throw Unsupported(method, "inverse-square bounds");
            int p = fourPi + 1;
            for (int n = 0; n < 2; n++)
            {
                if (stock)
                {
                    if (!IsArgument(code[p++], 0) || code[p].opcode != OpCodes.Ldfld || !Equals(code[p++].operand, distance))
                        throw Unsupported(method, "inverse-square field operands");
                }
                else if (LocalIndex(code[p++], true, false) != local)
                    throw Unsupported(method, "inverse-square local operands");
                if (code[p++].opcode != OpCodes.Mul) throw Unsupported(method, "inverse-square multiplication");
            }
            if (code[p].opcode != OpCodes.Div) throw Unsupported(method, "inverse-square division");
            int stores = 0;
            for (int i = 0; i < code.Count; i++)
            {
                bool isStore = stock ? code[i].opcode == OpCodes.Stfld && Equals(code[i].operand, distance) :
                    LocalIndex(code[i], false, false) == local;
                if (!isStore) continue;
                stores++;
                if (i == fallbackStore || i == rayStore) continue;
                if (stock || i == 0 || code[i - 1].opcode != OpCodes.Ldc_R8 || !Equals(code[i - 1].operand, 0.0))
                    throw Unsupported(method, "additional distance assignment");
            }
            if (stores != (stock ? 2 : 3)) throw Unsupported(method, "distance assignment count");
            int reads = code.Count(c => stock ? c.opcode == OpCodes.Ldfld && Equals(c.operand, distance) :
                LocalIndex(c, true, false) == local);
            if (reads != (panel ? 3 : 2)) throw Unsupported(method, "additional distance consumer");
        }

        private static int SingleIndex(List<CodeInstruction> code, Func<CodeInstruction, bool> predicate,
            MethodInfo method, string description)
        {
            int found = -1;
            for (int i = 0; i < code.Count; i++)
            {
                if (!predicate(code[i])) continue;
                if (found >= 0) throw Unsupported(method, "multiple " + description);
                found = i;
            }
            if (found < 0) throw Unsupported(method, "missing " + description);
            return found;
        }

        private static bool IsCall(CodeInstruction code, Type type, string name)
        {
            MethodInfo method = code.operand as MethodInfo;
            return (code.opcode == OpCodes.Call || code.opcode == OpCodes.Callvirt) && method != null &&
                method.DeclaringType == type && method.Name == name;
        }

        private static bool IsArgument(CodeInstruction code, int index)
        {
            if (index == 0 && code.opcode == OpCodes.Ldarg_0) return true;
            if (index == 1 && code.opcode == OpCodes.Ldarg_1) return true;
            if (code.opcode != OpCodes.Ldarg && code.opcode != OpCodes.Ldarg_S) return false;
            return Convert.ToInt32(code.operand) == index;
        }

        private static int LocalIndex(CodeInstruction code, bool load, bool address)
        {
            if (address)
            {
                if (code.opcode != OpCodes.Ldloca && code.opcode != OpCodes.Ldloca_S) return -1;
            }
            else if (load)
            {
                if (code.opcode == OpCodes.Ldloc_0) return 0;
                if (code.opcode == OpCodes.Ldloc_1) return 1;
                if (code.opcode == OpCodes.Ldloc_2) return 2;
                if (code.opcode == OpCodes.Ldloc_3) return 3;
                if (code.opcode != OpCodes.Ldloc && code.opcode != OpCodes.Ldloc_S) return -1;
            }
            else
            {
                if (code.opcode == OpCodes.Stloc_0) return 0;
                if (code.opcode == OpCodes.Stloc_1) return 1;
                if (code.opcode == OpCodes.Stloc_2) return 2;
                if (code.opcode == OpCodes.Stloc_3) return 3;
                if (code.opcode != OpCodes.Stloc && code.opcode != OpCodes.Stloc_S) return -1;
            }
            LocalVariableInfo variable = code.operand as LocalVariableInfo;
            if (variable != null) return variable.LocalIndex;
            return Convert.ToInt32(code.operand);
        }

        private static bool LocalIs(MethodInfo method, int index, Type type)
        {
            IList<LocalVariableInfo> locals = method.GetMethodBody().LocalVariables;
            return index >= 0 && index < locals.Count && locals[index].LocalType == type;
        }

        private static CodeInstruction Clone(CodeInstruction code)
        {
            var copy = new CodeInstruction(code.opcode, code.operand);
            copy.labels.AddRange(code.labels);
            copy.blocks.AddRange(code.blocks);
            return copy;
        }

        private static InvalidOperationException Unsupported(MethodInfo method, string reason)
        {
            return new InvalidOperationException("Unsupported stellar flux IL in " + method.DeclaringType.Assembly.GetName().Name +
                ":" + method.DeclaringType.FullName + "." + method.Name + " (" + reason + ").");
        }
    }
}
