using System;
using System.Collections.Generic;
using System.Globalization;

namespace ASSBodyFix
{
    internal sealed class EllipsoidSettings
    {
        internal readonly string Name;
        internal readonly double Equatorial, Polar;
        internal EllipsoidSettings(string name, double equatorial, double polar)
        {
            if (String.IsNullOrWhiteSpace(name)) throw new FormatException("Ellipsoid body name is empty.");
            EllipsoidGeometry.ValidateAxes(equatorial, polar);
            Name = name; Equatorial = equatorial; Polar = polar;
        }

        // GameDatabase keeps the post-ModuleManager ConfigNodes. Kopernicus
        // consumes its known fields without needing to parse this private node.
        internal static Dictionary<string, EllipsoidSettings> Read(ConfigNode[] roots)
        {
            var result = new Dictionary<string, EllipsoidSettings>(StringComparer.Ordinal);
            if (roots == null) return result;
            foreach (ConfigNode root in roots)
            {
                if (root == null) continue;
                foreach (ConfigNode body in root.GetNodes("Body"))
                {
                    ConfigNode[] scaledNodes = body.GetNodes("ScaledVersion");
                    ConfigNode found = null;
                    foreach (ConfigNode scaled in scaledNodes)
                        foreach (ConfigNode node in scaled.GetNodes("ASS_Ellipsoid"))
                        {
                            if (found != null) throw new FormatException("Duplicate ASS_Ellipsoid node.");
                            found = node;
                        }
                    if (found == null) continue;
                    string name = Single(body, "name").Trim();
                    if (result.ContainsKey(name)) throw new FormatException("Duplicate ellipsoid body: " + name);
                    var settings = new EllipsoidSettings(name, Number(found, "equatorialRadius"), Number(found, "polarRadius"));
                    result.Add(name, settings);
                }
            }
            return result;
        }

        private static string Single(ConfigNode node, string key)
        {
            string[] values = node.GetValues(key);
            if (values.Length != 1) throw new FormatException("Expected exactly one ellipsoid " + key + ".");
            return values[0];
        }

        private static double Number(ConfigNode node, string key)
        {
            double value;
            if (!Double.TryParse(Single(node, key), NumberStyles.Float, CultureInfo.InvariantCulture, out value)
                || !EllipsoidGeometry.Finite(value)) throw new FormatException("Invalid ellipsoid " + key + ".");
            return value;
        }
    }

}
