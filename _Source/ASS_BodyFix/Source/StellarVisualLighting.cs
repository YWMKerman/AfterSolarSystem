using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Rendering;

namespace ASSBodyFix
{
    // Separate ownership from StellarRadiation: failure to bind a visual API
    // must never remove the thermal centre-distance/luminosity patches.
    [KSPAddon(KSPAddon.Startup.MainMenu, true)]
    public sealed class StellarVisualLightingLoader : MonoBehaviour
    {
        private const string HarmonyId = "AfterSolarSystem.ASS_BodyFix.StellarVisualLighting";
        private static bool installed;

        public void Awake()
        {
            if (installed) return;
            Harmony harmony = null;
            try
            {
                ConfigNode[] nodes = GameDatabase.Instance == null ? null :
                    GameDatabase.Instance.GetConfigNodes("ASS_BODYFIX_STELLAR_RADIATION");
                if (!StellarVisualLighting.Configure(nodes) ||
                    StellarVisualLighting.ConfiguredStarCount == 0) return;
                harmony = new Harmony(HarmonyId);
                StellarVisualLighting.Install(harmony);
                installed = true;
                Debug.Log("[ASS_BodyFix] Automatic stellar visual lighting installed. " +
                    "Blackbody photopic illumination uses a configurable exposure response; " +
                    "physical heating, ambient light and materials are unchanged.");
            }
            catch (Exception ex)
            {
                if (harmony != null) harmony.UnpatchAll(HarmonyId);
                Debug.LogError("[ASS_BodyFix] Automatic stellar visual lighting rejected; " +
                    "only its visual hooks were removed. " + ex);
            }
        }
    }

    internal static class StellarVisualLighting
    {
        internal const double MaximumIntensity = 8.0;
        private const BindingFlags AllMembers = BindingFlags.Public | BindingFlags.NonPublic |
            BindingFlags.Instance | BindingFlags.Static;
        private static readonly Dictionary<string, Settings> Stars =
            new Dictionary<string, Settings>(StringComparer.Ordinal);
        private static readonly List<Binding> Bindings = new List<Binding>();

        internal static int ConfiguredStarCount { get { return Stars.Count; } }

        internal static bool Configure(ConfigNode[] nodes)
        {
            Stars.Clear();
            if (nodes == null || nodes.Length == 0) return true;
            if (nodes.Length != 1 || nodes[0] == null)
                throw new FormatException("Expected one ASS_BODYFIX_STELLAR_RADIATION node.");
            ConfigNode root = nodes[0];
            string enabledText = SingleValue(root, "enabled", false);
            bool enabled = true;
            if (enabledText != null && !Boolean.TryParse(enabledText, out enabled))
                throw new FormatException("Invalid stellar visual lighting enabled value.");

            var parsed = new Dictionary<string, Settings>(StringComparer.Ordinal);
            foreach (ConfigNode star in root.GetNodes("STAR"))
            {
                string name = SingleValue(star, "name", true).Trim();
                double temperature = Number(star, "effectiveTemperature", true, 0.0);
                double gain = Number(star, "autolightSunluminance", false, 0.0);
                double exponent = Number(star, "visualExposureExponent", false, 0.25);
                if (name.Length == 0 || temperature <= 0.0 || gain < 0.0 ||
                    exponent <= 0.0 || exponent > 1.0)
                    throw new FormatException("Invalid stellar visual name, temperature, gain or exposure.");
                if (gain > 0.0 && (temperature < StellarVisualMath.MinimumTemperature ||
                    temperature > StellarVisualMath.MaximumTemperature))
                    throw new FormatException("Automatic visual effectiveTemperature must be 1000..40000 K.");
                if (parsed.ContainsKey(name))
                    throw new FormatException("Duplicate stellar visual entry: " + name);
                parsed.Add(name, new Settings(temperature, gain, exponent));
            }
            // Do not partially opt in stars when any entry was malformed.
            if (enabled)
                foreach (var pair in parsed)
                    if (pair.Value.Gain > 0.0) Stars.Add(pair.Key, pair.Value);
            return enabled;
        }

        private static string SingleValue(ConfigNode node, string key, bool required)
        {
            string[] values = node.GetValues(key);
            if (values.Length > 1 || (required && values.Length != 1))
                throw new FormatException("Expected one stellar visual " + key + " value.");
            return values.Length == 0 ? null : values[0];
        }

        private static double Number(ConfigNode node, string key, bool required, double fallback)
        {
            string text = SingleValue(node, key, required);
            if (text == null) return fallback;
            double value;
            if (!Double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value) ||
                !StellarVisualMath.Finite(value))
                throw new FormatException("Invalid stellar visual " + key + " value.");
            return value;
        }

        internal static void Install(Harmony harmony)
        {
            Bindings.Clear();
            if (Stars.Count == 0) return;
            // A Retooled installation can contain several types with the same
            // qualified name. Resolve their shifters from their own assembly.
            foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                Type star = assembly.GetType("Kopernicus.Components.KopernicusStar", false);
                if (star == null) continue;
                Type shifter = assembly.GetType("Kopernicus.Components.LightShifter", false);
                if (shifter == null)
                    throw new MissingMemberException("Incomplete Kopernicus visual lighting API.");
                Bindings.Add(new Binding(star, shifter));
            }
            if (Bindings.Count == 0)
                throw new MissingMemberException("Kopernicus visual lighting API was not found.");
            foreach (Binding binding in Bindings)
                harmony.Patch(binding.LateUpdate, prefix: new HarmonyMethod(
                    typeof(StellarVisualLighting), nameof(BeforeLateUpdate)));
        }

        // Native LateUpdate subsequently applies local horizon attenuation,
        // scene/IVA enablement and flare occlusion. Never overwrite it afterwards.
        public static void BeforeLateUpdate(object __instance, MethodBase __originalMethod)
        {
            foreach (Binding binding in Bindings)
                if (binding.StarType == __originalMethod.DeclaringType)
                {
                    binding.SafeSync(__instance);
                    return;
                }
        }

        private sealed class Settings
        {
            internal readonly double Temperature, Gain, Exponent;
            internal Settings(double temperature, double gain, double exponent)
            {
                Temperature = temperature;
                Gain = gain;
                Exponent = exponent;
            }
        }

        private sealed class Record
        {
            internal object Shifter;
            internal CelestialBody Body;
            internal Settings Settings;
            internal double Radius, Scale, Au;
            internal bool LinearIntensity;
            internal int Scene;
            internal CurveSet Curves;
        }

        private sealed class Binding
        {
            internal readonly Type StarType;
            internal readonly MethodInfo LateUpdate;
            private readonly FieldInfo shifter, au, localCurve, scaledCurve, ivaCurve, flareCurve;
            private readonly FieldInfo localColor, scaledColor, ivaColor, flareColor;
            // Ephemeron ownership: discarded scene stars do not keep their old
            // shifters, bodies or generated curves alive through this cache.
            private readonly ConditionalWeakTable<object, Record> records =
                new ConditionalWeakTable<object, Record>();
            private bool warned;

            internal Binding(Type starType, Type shifterType)
            {
                StarType = starType;
                if (!typeof(Sun).IsAssignableFrom(starType))
                    throw new MissingMemberException("KopernicusStar no longer derives from Sun.");
                shifter = RequiredField(starType, "shifter", shifterType);
                au = RequiredField(shifterType, "au", typeof(double));
                localCurve = RequiredField(shifterType, "intensityCurve", typeof(FloatCurve));
                scaledCurve = RequiredField(shifterType, "scaledIntensityCurve", typeof(FloatCurve));
                ivaCurve = RequiredField(shifterType, "ivaIntensityCurve", typeof(FloatCurve));
                flareCurve = RequiredField(shifterType, "brightnessCurve", typeof(FloatCurve));
                localColor = RequiredField(shifterType, "sunlightColor", typeof(Color));
                scaledColor = RequiredField(shifterType, "scaledSunlightColor", typeof(Color));
                ivaColor = RequiredField(shifterType, "ivaSunColor", typeof(Color));
                flareColor = RequiredField(shifterType, "sunLensFlareColor", typeof(Color));
                foreach (MethodInfo method in starType.GetMethods(AllMembers))
                    if (method.Name == "LateUpdate")
                    {
                        if (LateUpdate != null) throw new AmbiguousMatchException("KopernicusStar.LateUpdate");
                        LateUpdate = method;
                    }
                if (LateUpdate == null || LateUpdate.IsStatic || LateUpdate.ReturnType != typeof(void) ||
                    LateUpdate.GetParameters().Length != 0)
                    throw new MissingMethodException(starType.FullName, "LateUpdate");
            }

            private static FieldInfo RequiredField(Type type, string name, Type fieldType)
            {
                FieldInfo field = type.GetField(name, AllMembers);
                if (field == null || field.IsStatic || field.FieldType != fieldType)
                    throw new MissingFieldException(type.FullName, name);
                return field;
            }

            internal void SafeSync(object instance)
            {
                try { Sync(instance); }
                catch (Exception ex)
                {
                    if (warned) return;
                    warned = true;
                    Debug.LogWarning("[ASS_BodyFix] Stellar visual update skipped; retaining the last " +
                        "usable visual configuration. " + ex);
                }
            }

            private void Sync(object instance)
            {
                Sun star = instance as Sun;
                if (star == null || star.sun == null) return;
                Settings settings;
                if (!Stars.TryGetValue(star.sun.bodyName, out settings)) return;
                object light = shifter.GetValue(instance);
                if (light == null) return;
                double scale = ScaledSpace.ScaleFactor;
                double starAu = (double)au.GetValue(light);
                double radius = star.sun.Radius;
                bool linearIntensity = GraphicsSettings.lightsUseLinearIntensity;
                int scene = (int)HighLogic.LoadedScene;
                Record record;
                if (!records.TryGetValue(instance, out record) ||
                    !System.Object.ReferenceEquals(record.Shifter, light) ||
                    !System.Object.ReferenceEquals(record.Body, star.sun) ||
                    !System.Object.ReferenceEquals(record.Settings, settings) ||
                    record.Radius != radius || record.Scale != scale || record.Au != starAu ||
                    record.LinearIntensity != linearIntensity || record.Scene != scene)
                {
                    CurveSet curves = CreateCurves(radius, settings.Temperature, settings.Gain,
                        settings.Exponent, scale, starAu, linearIntensity);
                    record = new Record
                    {
                        Shifter = light, Body = star.sun, Settings = settings,
                        Radius = radius, Scale = scale, Au = starAu,
                        LinearIntensity = linearIntensity, Scene = scene, Curves = curves
                    };
                    Apply(light, curves);
                    records.Remove(instance);
                    records.Add(instance, record);
                    Debug.Log(String.Format(CultureInfo.InvariantCulture,
                        "[ASS_BodyFix] Stellar visual {0}: R={1:G9} m, Teff={2:G9} K, " +
                        "relative visible L={3:G9}, gain={4:G6}, exposure={5:G6}, " +
                        "RGB(sRGB)=({6:F6},{7:F6},{8:F6}), scale={9:G9}, linearIntensity={10}.",
                        star.sun.bodyName, radius, settings.Temperature,
                        curves.Calibration.RelativeVisibleLuminosity, settings.Gain,
                        settings.Exponent, curves.Color.r, curves.Color.g, curves.Color.b,
                        scale, linearIntensity));
                }
                else if (!System.Object.ReferenceEquals(localCurve.GetValue(light), record.Curves.Local) ||
                    !System.Object.ReferenceEquals(scaledCurve.GetValue(light), record.Curves.Scaled) ||
                    !System.Object.ReferenceEquals(ivaCurve.GetValue(light), record.Curves.Iva) ||
                    !System.Object.ReferenceEquals(flareCurve.GetValue(light), record.Curves.Flare) ||
                    !SameColor((Color)localColor.GetValue(light), record.Curves.Color) ||
                    !SameColor((Color)scaledColor.GetValue(light), record.Curves.Color) ||
                    !SameColor((Color)ivaColor.GetValue(light), record.Curves.Color) ||
                    !SameColor((Color)flareColor.GetValue(light), record.Curves.Color))
                    Apply(light, record.Curves); // Reuse curves after a native reload.
            }

            private static bool SameColor(Color a, Color b)
            {
                return a.r == b.r && a.g == b.g && a.b == b.b && a.a == b.a;
            }

            private void Apply(object light, CurveSet curves)
            {
                localCurve.SetValue(light, curves.Local);
                scaledCurve.SetValue(light, curves.Scaled);
                ivaCurve.SetValue(light, curves.Iva);
                flareCurve.SetValue(light, curves.Flare);
                localColor.SetValue(light, curves.Color);
                scaledColor.SetValue(light, curves.Color);
                ivaColor.SetValue(light, curves.Color);
                flareColor.SetValue(light, curves.Color);
            }
        }

        internal sealed class CurveSet
        {
            internal StellarVisualCalibration Calibration;
            internal FloatCurve Local, Scaled, Iva, Flare;
            internal Color Color;
            internal double CompensatedGain, FarDistance;
        }

        internal static CurveSet CreateCurves(double radius, double temperature, double gain,
            double exponent, double scale, double au, bool linearIntensity)
        {
            StellarVisualCalibration calibration;
            if (!StellarVisualMath.PositiveFinite(gain) || !StellarVisualMath.PositiveFinite(scale) ||
                !StellarVisualMath.PositiveFinite(au) || exponent <= 0.0 || exponent > 1.0 ||
                !StellarVisualMath.TryCreate(radius, temperature, exponent, out calibration))
                throw new ArgumentException("Invalid automatic stellar visual calibration.");

            // Light.color receives sRGB. Match Unity's existing multiplication
            // domain, without changing global GraphicsSettings. Gamma-weighted
            // luminance is a legacy display approximation, not physical CIE Y.
            double colorLuminance = linearIntensity ? calibration.LinearLuminance :
                calibration.SrgbLuminance;
            double compensatedGain = gain / colorLuminance;
            if (!StellarVisualMath.PositiveFinite(compensatedGain))
                throw new ArgumentException("Unrepresentable stellar visual gain.");

            // All three illumination curves share the same physical distances.
            // The last float-domain endpoint is a zero boundary at effectively
            // infinite distance. It is many orders beyond any KSP orbit; no
            // finite float curve can represent the mathematical infinite domain.
            double farDistance = Single.MaxValue * 0.25 * Math.Min(1.0, scale);
            if (!(farDistance > radius * 1024.0) || (float)(radius / scale) <= 0.0 ||
                (float)(au / farDistance) <= 0.0 ||
                !StellarVisualMath.Finite((float)(au / radius)))
                throw new ArgumentException("Stellar visual curve axes exceed the float domain.");
            const int samples = 768;
            double logRadius = Math.Log(radius);
            double logFar = Math.Log(farDistance);
            double logStep = (logFar - logRadius) / samples;
            var knots = new SortedSet<double>();
            for (int i = 0; i <= samples; ++i)
                knots.Add(i == 0 ? radius : i == samples ? farDistance :
                    Math.Exp(logRadius + logStep * i));

            // Resolve the two derivative corners locally instead of making
            // thousands of uniformly dense logarithmic keys everywhere.
            double surfaceIntensity = calibration.DisplayIntensity(radius, compensatedGain, MaximumIntensity);
            if (surfaceIntensity < MaximumIntensity)
                AddCornerKnots(knots, logRadius, logStep, logRadius, logFar);
            double logCapDistance = logRadius +
                0.5 * Math.Log(calibration.RelativeIlluminance(radius)) +
                (Math.Log(compensatedGain) - Math.Log(MaximumIntensity)) / (2.0 * exponent);
            if (StellarVisualMath.Finite(logCapDistance) && logCapDistance > logRadius && logCapDistance < logFar)
                AddCornerKnots(knots, logCapDistance, logStep, logRadius, logFar);

            var distances = new List<double>(knots.Count + 1) { 0.0 };
            double previous = 0.0;
            foreach (double d in knots)
            {
                // Very close cap/baseline anchors can round to the same float;
                // a relative gap exceeds float ULPs in both distance units.
                if (previous > 0.0 && d <= previous * (1.0 + 1e-6)) continue;
                distances.Add(d);
                previous = d;
            }
            double[] distance = distances.ToArray();
            var value = new double[distance.Length];
            for (int i = 0; i < distance.Length; ++i)
                value[i] = i == distance.Length - 1 ? 0.0 :
                    calibration.DisplayIntensity(distance[i], compensatedGain, MaximumIntensity);

            var flareX = new double[distance.Length];
            var flareY = new double[distance.Length];
            flareX[0] = 0.0;
            flareY[0] = 0.0;
            for (int i = 1; i < flareX.Length; ++i)
            {
                double d = distance[distance.Length - i];
                flareX[i] = au / d;
                flareY[i] = value[distance.Length - i];
            }
            return new CurveSet
            {
                Calibration = calibration, CompensatedGain = compensatedGain,
                FarDistance = farDistance,
                Color = new Color((float)calibration.SrgbRed, (float)calibration.SrgbGreen,
                    (float)calibration.SrgbBlue, 1.0f),
                Local = MonotoneCurve(distance, value, 1.0),
                Scaled = MonotoneCurve(distance, value, scale),
                Iva = MonotoneCurve(distance, value, 1.0),
                Flare = MonotoneCurve(flareX, flareY, 1.0)
            };
        }

        private static void AddCornerKnots(SortedSet<double> knots, double centre, double step,
            double minimum, double maximum)
        {
            for (int i = -32; i <= 32; ++i)
            {
                double logarithm = centre + step * i / 32.0;
                if (logarithm > minimum && logarithm < maximum)
                    knots.Add(Math.Exp(logarithm));
            }
        }

        private static FloatCurve MonotoneCurve(double[] positions, double[] values, double divisor)
        {
            int count = positions.Length;
            var x = new double[count];
            var y = new double[count];
            var h = new double[count - 1];
            var delta = new double[count - 1];
            var slope = new double[count];
            for (int i = 0; i < count; ++i)
            {
                // Compute derivatives on the actual float-rounded key positions
                // and values that Unity receives, not their double originals.
                x[i] = (float)(positions[i] / divisor);
                y[i] = (float)values[i];
                if (!StellarVisualMath.Finite(x[i]) || !StellarVisualMath.Finite(y[i]) ||
                    (i > 0 && x[i] <= x[i - 1]))
                    throw new ArgumentException("Stellar visual curve has invalid or duplicate keys.");
                if (i == 0) continue;
                h[i - 1] = x[i] - x[i - 1];
                delta[i - 1] = (y[i] - y[i - 1]) / h[i - 1];
            }
            // PCHIP weighted harmonic slopes are shape-preserving even at the
            // intensity cap. Flat endpoints also make ClampForever continuous.
            slope[0] = slope[count - 1] = 0.0;
            for (int i = 1; i < count - 1; ++i)
            {
                if (delta[i - 1] == 0.0 || delta[i] == 0.0 ||
                    Math.Sign(delta[i - 1]) != Math.Sign(delta[i])) continue;
                double w1 = 2.0 * h[i] + h[i - 1];
                double w2 = h[i] + 2.0 * h[i - 1];
                slope[i] = (w1 + w2) / (w1 / delta[i - 1] + w2 / delta[i]);
            }
            var curve = new FloatCurve();
            curve.Curve.preWrapMode = WrapMode.ClampForever;
            curve.Curve.postWrapMode = WrapMode.ClampForever;
            for (int i = 0; i < count; ++i)
            {
                float tangent = (float)slope[i];
                if (!StellarVisualMath.Finite(tangent))
                    throw new ArgumentException("Stellar visual tangent exceeds the float domain.");
                curve.Add((float)x[i], (float)y[i], tangent, tangent);
            }
            return curve;
        }
    }
}
