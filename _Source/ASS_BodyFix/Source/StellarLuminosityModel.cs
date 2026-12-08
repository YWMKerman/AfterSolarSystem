using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace ASSBodyFix
{
    // Kopernicus stores luminosity as irradiance at the home system's orbital
    // reference distance. Only explicitly configured effective temperatures
    // opt stars into the Stefan-Boltzmann model; atmosphere curves are unrelated.
    internal static class StellarLuminosityModel
    {
        internal const double StefanBoltzmann = 5.670374419e-8;
        private const BindingFlags AllFields = BindingFlags.Public | BindingFlags.NonPublic |
            BindingFlags.Instance | BindingFlags.Static;
        private static readonly Dictionary<string, double> Temperatures =
            new Dictionary<string, double>(StringComparer.Ordinal);
        private static readonly List<Binding> Bindings = new List<Binding>();

        internal static int ConfiguredStarCount { get { return Temperatures.Count; } }

        internal static bool Configure(ConfigNode[] nodes)
        {
            Temperatures.Clear();
            if (nodes == null || nodes.Length == 0) return true;
            if (nodes.Length != 1 || nodes[0] == null)
                throw new FormatException("Expected one ASS_BODYFIX_STELLAR_RADIATION node.");
            ConfigNode root = nodes[0];
            string enabledText = SingleValue(root, "enabled", false);
            bool enabled = true;
            if (enabledText != null && !bool.TryParse(enabledText, out enabled))
                throw new FormatException("Invalid stellar radiation enabled value.");
            // Parse transactionally so callers cannot accidentally retain a
            // partially accepted star list after a malformed configuration.
            var parsed = new Dictionary<string, double>(StringComparer.Ordinal);
            foreach (ConfigNode star in root.GetNodes("STAR"))
            {
                string name = SingleValue(star, "name", true).Trim();
                string text = SingleValue(star, "effectiveTemperature", true);
                double temperature;
                if (name.Length == 0 || !double.TryParse(text, NumberStyles.Float,
                    CultureInfo.InvariantCulture, out temperature) || !PositiveFinite(temperature))
                    throw new FormatException("Invalid stellar name or effectiveTemperature.");
                if (parsed.ContainsKey(name))
                    throw new FormatException("Duplicate stellar temperature entry: " + name);
                parsed.Add(name, temperature);
            }
            if (enabled)
                foreach (var entry in parsed) Temperatures.Add(entry.Key, entry.Value);
            return enabled;
        }

        private static string SingleValue(ConfigNode node, string key, bool required)
        {
            string[] values = node.GetValues(key);
            if (values.Length > 1 || (required && values.Length != 1))
                throw new FormatException("Expected one stellar radiation " + key + " value.");
            return values.Length == 0 ? null : values[0];
        }

        internal static bool TryCalculateLuminosity(double radius, double effectiveTemperature, out double watts)
        {
            watts = 0;
            if (!PositiveFinite(radius) || !PositiveFinite(effectiveTemperature)) return false;
            double t2 = effectiveTemperature * effectiveTemperature;
            double result = 4.0 * Math.PI * radius * radius * StefanBoltzmann * t2 * t2;
            if (!PositiveFinite(result)) return false;
            watts = result;
            return true;
        }

        internal static bool TryCalculateHomeFlux(double radius, double effectiveTemperature,
            double homeSemiMajorAxis, out double flux)
        {
            flux = 0;
            double watts;
            if (!PositiveFinite(homeSemiMajorAxis) ||
                !TryCalculateLuminosity(radius, effectiveTemperature, out watts)) return false;
            double area = 4.0 * Math.PI * homeSemiMajorAxis * homeSemiMajorAxis;
            if (!PositiveFinite(area)) return false;
            double result = watts / area;
            if (!PositiveFinite(result)) return false;
            flux = result;
            return true;
        }

        private static bool PositiveFinite(double value)
        {
            return value > 0 && !double.IsNaN(value) && !double.IsInfinity(value);
        }

        internal static void Install(Harmony harmony)
        {
            if (Temperatures.Count == 0) return;
            Bindings.Clear();
            // Retooled KSP installations can load more than one assembly that
            // defines these names. Bind each actual type, never TypeByName alone.
            foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                Type star = assembly.GetType("Kopernicus.Components.KopernicusStar", false);
                if (star == null) continue;
                Type shifter = assembly.GetType("Kopernicus.Components.LightShifter", false);
                Type runtime = assembly.GetType("Kopernicus.RuntimeUtility.RuntimeUtility", false);
                if (shifter == null || runtime == null)
                    throw new MissingMemberException("Incomplete Kopernicus stellar luminosity API.");
                Bindings.Add(new Binding(star, shifter, runtime));
            }
            foreach (Binding binding in Bindings)
            {
                harmony.Patch(binding.SunBodyFlux, prefix: new HarmonyMethod(
                    typeof(StellarLuminosityModel), nameof(BeforeSunBodyFlux)));
                harmony.Patch(binding.ApplyPhysics, prefix: new HarmonyMethod(
                    typeof(StellarLuminosityModel), nameof(BeforeApplyPhysics)));
                harmony.Patch(binding.Start, postfix: new HarmonyMethod(
                    typeof(StellarLuminosityModel), nameof(AfterStarStart)));
                harmony.Patch(binding.CalculateHomeSma, postfix: new HarmonyMethod(
                    typeof(StellarLuminosityModel), nameof(AfterHomeSma)));
            }
            if (Bindings.Count == 0)
                Debug.LogWarning("[ASS_BodyFix] Kopernicus unavailable; automatic stellar luminosity skipped.");
            else
                Debug.Log("[ASS_BodyFix] Automatic stellar luminosity enabled for " +
                    Temperatures.Count + " explicitly configured star(s).");
        }

        public static void BeforeSunBodyFlux(MethodBase __originalMethod)
        {
            Binding binding = FindBinding(__originalMethod.DeclaringType);
            if (binding != null) binding.SafeSyncAll();
        }

        public static void BeforeApplyPhysics(object __instance, MethodBase __originalMethod)
        {
            Binding binding = FindBinding(__originalMethod.DeclaringType);
            if (binding != null) binding.SafeSyncShifter(__instance);
        }

        public static void AfterStarStart(object __instance, MethodBase __originalMethod)
        {
            Binding binding = FindBinding(__originalMethod.DeclaringType);
            if (binding != null) binding.SafeSyncStar(__instance);
        }

        public static void AfterHomeSma(MethodBase __originalMethod)
        {
            Binding binding = FindBinding(__originalMethod.DeclaringType);
            if (binding != null) binding.SafeSyncAll();
        }

        private static Binding FindBinding(Type declaringType)
        {
            foreach (Binding binding in Bindings)
                if (declaringType == binding.StarType || declaringType == binding.ShifterType ||
                    declaringType == binding.RuntimeType) return binding;
            return null;
        }

        private sealed class Record
        {
            internal CelestialBody Body;
            internal double Temperature;
            internal double LastRadius;
            internal double LastHomeSma;
        }

        private sealed class Binding
        {
            internal readonly Type StarType, ShifterType, RuntimeType;
            internal readonly MethodInfo SunBodyFlux, ApplyPhysics, Start, CalculateHomeSma;
            private readonly FieldInfo stars, homeSma, shifter, luminosity, areaMultiplier, brightestCache;
            private readonly Dictionary<object, Record> records = new Dictionary<object, Record>();
            private bool warned;

            internal Binding(Type starType, Type shifterType, Type runtimeType)
            {
                StarType = starType;
                ShifterType = shifterType;
                RuntimeType = runtimeType;
                if (!typeof(Sun).IsAssignableFrom(starType))
                    throw new MissingMemberException("KopernicusStar no longer derives from Sun.");
                stars = RequiredField(starType, "Stars", true, null);
                homeSma = RequiredField(starType, "HomeBodySMA", true, typeof(double));
                shifter = RequiredField(starType, "shifter", false, shifterType);
                luminosity = RequiredField(shifterType, "solarLuminosity", false, typeof(double));
                areaMultiplier = RequiredField(shifterType, "SolarIntensityAtHomeMultiplier", true, typeof(double));
                brightestCache = starType.GetField("BrightestStarToCelestialDictionary", AllFields);
                if (brightestCache != null && (!brightestCache.IsStatic ||
                    !typeof(IDictionary).IsAssignableFrom(brightestCache.FieldType)))
                    throw new MissingMemberException("Kopernicus brightest-star cache changed.");
                if (!typeof(IEnumerable).IsAssignableFrom(stars.FieldType))
                    throw new MissingMemberException("Kopernicus Stars collection changed.");
                ApplyPhysics = RequiredMethod(shifterType, "ApplyPhysics", false, 0);
                Start = RequiredMethod(starType, "Start", false, 0);
                SunBodyFlux = RequiredMethod(starType, "SunBodyFlux", true, 1);
                if (SunBodyFlux.GetParameters()[0].ParameterType.FullName != "ModularFI.ModularFlightIntegrator")
                    throw new MissingMethodException("Kopernicus SunBodyFlux parameter changed.");
                CalculateHomeSma = RequiredMethod(runtimeType, "CalculateHomeBodySMA", true, 0);
            }

            private static FieldInfo RequiredField(Type type, string name, bool isStatic, Type fieldType)
            {
                FieldInfo field = type.GetField(name, AllFields);
                if (field == null || field.IsStatic != isStatic || (fieldType != null && field.FieldType != fieldType))
                    throw new MissingFieldException(type.FullName, name);
                return field;
            }

            private static MethodInfo RequiredMethod(Type type, string name, bool isStatic, int arguments)
            {
                MethodInfo found = null;
                foreach (MethodInfo method in type.GetMethods(AllFields))
                {
                    if (method.Name != name) continue;
                    if (found != null) throw new AmbiguousMatchException(type.FullName + "." + name);
                    found = method;
                }
                if (found == null || found.IsStatic != isStatic || found.ReturnType != typeof(void) ||
                    found.GetParameters().Length != arguments)
                    throw new MissingMethodException(type.FullName, name);
                return found;
            }

            internal void SafeSyncAll()
            {
                try { SyncAll(); }
                catch (Exception ex) { Warn(ex); }
            }

            internal void SafeSyncShifter(object instance)
            {
                try
                {
                    double sma;
                    if (!TryReferenceDistance(out sma)) return;
                    Record record;
                    if (!records.TryGetValue(instance, out record))
                    {
                        SyncAll();
                        if (!records.TryGetValue(instance, out record)) return;
                    }
                    Sync(instance, record, sma);
                }
                catch (Exception ex) { Warn(ex); }
            }

            internal void SafeSyncStar(object instance)
            {
                try
                {
                    Register(instance);
                    double sma;
                    if (!TryReferenceDistance(out sma)) return;
                    object light = shifter.GetValue(instance);
                    Record record;
                    if (light != null && records.TryGetValue(light, out record)) Sync(light, record, sma);
                }
                catch (Exception ex) { Warn(ex); }
            }

            private void SyncAll()
            {
                double sma;
                if (!TryReferenceDistance(out sma)) return;
                IEnumerable collection = stars.GetValue(null) as IEnumerable;
                if (collection == null) return;
                foreach (object star in collection)
                {
                    object light = Register(star);
                    Record record;
                    if (light != null && records.TryGetValue(light, out record)) Sync(light, record, sma);
                }
            }

            private object Register(object instance)
            {
                Sun star = instance as Sun;
                if (star == null || star.sun == null) return null;
                double temperature;
                if (!Temperatures.TryGetValue(star.sun.bodyName, out temperature)) return null;
                object light = shifter.GetValue(instance);
                if (light == null) return null;
                Record record;
                if (!records.TryGetValue(light, out record) || record.Body != star.sun)
                {
                    record = new Record { Body = star.sun, Temperature = temperature };
                    records[light] = record;
                }
                return light;
            }

            private bool TryReferenceDistance(out double sma)
            {
                sma = (double)homeSma.GetValue(null);
                if (!PositiveFinite(sma)) return false; // Not initialized: retry on next native call.
                double area = 4.0 * Math.PI * sma * sma;
                if (!PositiveFinite(area)) return false;
                // ApplyPhysics otherwise caches a previous reference distance.
                // Refresh only its geometric normalization, preserving all star
                // radiation/insolation and visual properties.
                if ((double)areaMultiplier.GetValue(null) != area) areaMultiplier.SetValue(null, area);
                return true;
            }

            private void Sync(object light, Record record, double sma)
            {
                if (record.Body == null) return;
                double radius = record.Body.Radius;
                double flux;
                if (!TryCalculateHomeFlux(radius, record.Temperature, sma, out flux)) return;
                if ((double)luminosity.GetValue(light) != flux)
                {
                    luminosity.SetValue(light, flux);
                    // GetBrightest(body) caches the winning star. A new physical
                    // luminosity can change that choice in multi-star systems.
                    IDictionary cache = brightestCache == null ? null : brightestCache.GetValue(null) as IDictionary;
                    if (cache != null) cache.Clear();
                }
                if (record.LastRadius != radius || record.LastHomeSma != sma)
                {
                    double watts;
                    TryCalculateLuminosity(radius, record.Temperature, out watts);
                    Debug.Log(string.Format(CultureInfo.InvariantCulture,
                        "[ASS_BodyFix] Stellar luminosity {0}: R={1:G10} m, Teff={2:G10} K, L={3:G10} W, homeFlux={4:G10} W/m^2.",
                        record.Body.bodyName, radius, record.Temperature, watts, flux));
                    record.LastRadius = radius;
                    record.LastHomeSma = sma;
                }
            }

            private void Warn(Exception ex)
            {
                if (warned) return;
                warned = true;
                Debug.LogWarning("[ASS_BodyFix] Stellar luminosity synchronization failed; retaining last values: " + ex);
            }
        }
    }
}
