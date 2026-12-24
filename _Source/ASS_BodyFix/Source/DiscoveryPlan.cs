using System;
using System.Globalization;

namespace ASSBodyFix
{
    // All intervals use the 365-day calendar, independently of the UI's time formatter.
    internal sealed class DiscoveryPlan
    {
        internal const double Day = 86400.0, Year = 365.0 * Day, AU = 149597870700.0;
        private const double Rad = Math.PI / 180.0;
        private readonly double minYears, maxYears, tilt, node, total;
        private readonly Band[] bands;
        internal readonly double Lifetime;

        private static double Number(string s)
        {
            double x = double.Parse(s, NumberStyles.Float, CultureInfo.InvariantCulture);
            if (double.IsNaN(x) || double.IsInfinity(x)) throw new FormatException("Non-finite number");
            return x;
        }

        private struct Interval
        {
            internal readonly double Low, High;

            internal Interval(string s)
            {
                string[] pair = (s ?? "").Split(',');
                if (pair.Length != 2) throw new FormatException("Expected a range: " + s);
                Low = Number(pair[0]);
                High = Number(pair[1]);
                if (High < Low) throw new FormatException("Reversed range: " + s);
            }

            internal double Draw(Random random)
            {
                return Low + (High - Low) * random.NextDouble();
            }
        }

        private sealed class Band
        {
            internal readonly string Name;
            internal readonly bool Comet;
            internal readonly double Weight;
            internal readonly Interval A, E, I;

            internal Band(ConfigNode n)
            {
                Name = n.GetValue("name");
                Comet = bool.Parse(n.GetValue("comet") ?? "false");
                Weight = Number(n.GetValue("weight"));
                A = new Interval(n.GetValue("a"));
                E = new Interval(n.GetValue("e"));
                I = new Interval(n.GetValue("i"));
                if (string.IsNullOrEmpty(Name) || Weight <= 0 || A.Low <= 0 ||
                    E.Low < 0 || E.High >= 1 || I.Low < 0 || I.High > 180)
                    throw new FormatException("Invalid discovery band " + Name);
            }

            internal double Inclination(Random random)
            {
                if (Comet)
                {
                    // Isotropic orbital poles within the configured cone, including retrograde.
                    double lo = Math.Cos(I.Low * Rad), hi = Math.Cos(I.High * Rad);
                    return Math.Acos(lo + (hi - lo) * random.NextDouble());
                }
                if (Name.StartsWith("MainBelt", StringComparison.Ordinal))
                {
                    // Second order statistic of four uniforms = Beta(2,3), mean 8 deg on [0,20].
                    double[] draws = { I.Draw(random), I.Draw(random), I.Draw(random), I.Draw(random) };
                    Array.Sort(draws);
                    return draws[1] * Rad;
                }
                return I.Draw(random) * Rad;
            }
        }

        internal DiscoveryPlan(ConfigNode config)
        {
            minYears = Number(config.GetValue("minYears"));
            maxYears = Number(config.GetValue("maxYears"));
            Lifetime = Number(config.GetValue("untrackedDays")) * Day;
            tilt = Number(config.GetValue("planeInclination")) * Rad;
            node = Number(config.GetValue("planeNode")) * Rad;
            bands = Array.ConvertAll(config.GetNodes("BAND"), n => new Band(n));
            foreach (Band band in bands) total += band.Weight;
            if (minYears <= 0 || maxYears < minYears || Lifetime <= 0 || bands.Length == 0)
                throw new FormatException("Invalid discovery schedule");
        }

        internal double NextUT(double now, Random random)
        {
            return now + (minYears + (maxYears - minYears) * random.NextDouble()) * Year;
        }

        internal struct Elements
        {
            internal string BandName;
            internal bool Comet;
            internal double A, E, Inclination, Node, Argument, MeanAnomaly;
        }

        internal Elements Draw(Random random)
        {
            double ticket = random.NextDouble() * total;
            int index = 0;
            while (index < bands.Length - 1 && ticket >= bands[index].Weight)
                ticket -= bands[index++].Weight;
            Band band = bands[index];

            // Rotate the orbit normal from the ASS ecliptic into KSP's reference frame.
            // The apsidal angle remains uniform in the resulting plane.
            double i = band.Inclination(random), lan = 2 * Math.PI * random.NextDouble();
            double x = Math.Sin(i) * Math.Sin(lan), y = -Math.Sin(i) * Math.Cos(lan), z = Math.Cos(i);
            double yy = y * Math.Cos(tilt) - z * Math.Sin(tilt);
            double zz = y * Math.Sin(tilt) + z * Math.Cos(tilt);
            return new Elements
            {
                BandName = band.Name, Comet = band.Comet,
                A = band.A.Draw(random) * AU, E = band.E.Draw(random),
                Inclination = Math.Atan2(Math.Sqrt(x * x + yy * yy), zz) / Rad,
                Node = ((node + Math.Atan2(x, -yy)) / Rad + 360.0) % 360.0,
                Argument = 360.0 * random.NextDouble(),
                MeanAnomaly = (band.Comet ? -2 + random.NextDouble() : 360 * random.NextDouble()) * Rad
            };
        }
    }
}
