using System;

namespace ASSBodyFix
{
    // Independent implementation of Planck integration against the analytic
    // CIE 1931 approximation in Wyman, Sloan & Shirley (2013), equation 4,
    // table 1: https://jcgt.org/published/0002/02/01/paper.pdf
    // No CIE tabular dataset or third-party source code is embedded here.
    // Blackbody/CIE fitting and RGB gamut clipping are approximations; q is
    // physical relative photopic illumination, while q^Exponent is exposure.
    internal static class StellarVisualMath
    {
        internal const double ReferenceRadius = 695700000.0;
        internal const double ReferenceTemperature = 5772.0;
        internal const double AstronomicalUnit = 149597870700.0;
        internal const double MinimumTemperature = 1000.0;
        internal const double MaximumTemperature = 40000.0;

        private const double PlanckConstant = 6.62607015e-34;
        private const double SpeedOfLight = 299792458.0;
        private const double BoltzmannConstant = 1.380649e-23;
        private static readonly double ReferenceY = Integrate(ReferenceTemperature).Y;

        internal static bool TryCreate(double radius, double temperature,
            double exposureExponent, out StellarVisualCalibration calibration)
        {
            calibration = null;
            if (!PositiveFinite(radius) || !PositiveFinite(exposureExponent) ||
                !Finite(temperature) || temperature < MinimumTemperature ||
                temperature > MaximumTemperature)
                return false;

            Spectrum xyz = Integrate(temperature);
            double surfaceVisibleRatio = xyz.Y / ReferenceY;
            double logLuminosity = 2.0 * (Math.Log(radius) - Math.Log(ReferenceRadius)) +
                Math.Log(surfaceVisibleRatio);
            double visibleLuminosity = Math.Exp(logLuminosity);
            if (!PositiveFinite(visibleLuminosity) || !PositiveFinite(surfaceVisibleRatio))
                return false;

            // XYZ with Y=1 -> linear sRGB (D65 primaries). Retain the blackbody
            // chromaticity: do not white-balance each stellar temperature.
            double x = xyz.X / xyz.Y;
            double z = xyz.Z / xyz.Y;
            double r = Math.Max(0.0, 3.2406255 * x - 1.5372080 - 0.4986286 * z);
            double g = Math.Max(0.0, -0.9689307 * x + 1.8757561 + 0.0415175 * z);
            double b = Math.Max(0.0, 0.0557101 * x - 0.2040211 + 1.0569959 * z);
            double maximum = Math.Max(r, Math.Max(g, b));
            if (!PositiveFinite(maximum)) return false;

            calibration = new StellarVisualCalibration(radius, temperature, exposureExponent,
                visibleLuminosity, surfaceVisibleRatio, r / maximum, g / maximum, b / maximum);
            return true;
        }

        internal static bool Finite(double value)
        {
            return !Double.IsNaN(value) && !Double.IsInfinity(value);
        }

        internal static bool PositiveFinite(double value)
        {
            return value > 0.0 && Finite(value);
        }

        internal static double ToSrgb(double linear)
        {
            return linear <= 0.0031308 ? 12.92 * linear :
                1.055 * Math.Pow(linear, 1.0 / 2.4) - 0.055;
        }

        internal static double WeightedLuminance(double red, double green, double blue)
        {
            return 0.2126 * red + 0.7152 * green + 0.0722 * blue;
        }

        private struct Spectrum
        {
            internal double X, Y, Z;
        }

        private static double Lobe(double wavelength, double amplitude,
            double centre, double leftScale, double rightScale)
        {
            double offset = wavelength - centre;
            double argument = offset * (offset < 0.0 ? leftScale : rightScale);
            return amplitude * Math.Exp(-0.5 * argument * argument);
        }

        private static Spectrum Integrate(double temperature)
        {
            Spectrum sum = new Spectrum();
            const int firstNm = 360, lastNm = 830;
            // Simpson integration at 1 nm; 470 intervals. Calibration is made
            // only when R/T/exposure changes, never in a per-pixel operation.
            for (int nm = firstNm; nm <= lastNm; ++nm)
            {
                double weight = nm == firstNm || nm == lastNm ? 1.0 :
                    ((nm - firstNm) % 2 == 0 ? 2.0 : 4.0);
                double wavelength = nm * 1e-9;
                double lambda2 = wavelength * wavelength;
                double lambda5 = lambda2 * lambda2 * wavelength;
                double planckExponent = PlanckConstant * SpeedOfLight /
                    (wavelength * BoltzmannConstant * temperature);
                double radiance = 2.0 * PlanckConstant * SpeedOfLight * SpeedOfLight /
                    (lambda5 * (Math.Exp(planckExponent) - 1.0));
                double weightedRadiance = radiance * weight;

                sum.X += weightedRadiance * (
                    Lobe(nm, 0.362, 442.0, 0.0624, 0.0374) +
                    Lobe(nm, 1.056, 599.8, 0.0264, 0.0323) +
                    Lobe(nm, -0.065, 501.1, 0.0490, 0.0382));
                sum.Y += weightedRadiance * (
                    Lobe(nm, 0.821, 568.8, 0.0213, 0.0247) +
                    Lobe(nm, 0.286, 530.9, 0.0613, 0.0322));
                sum.Z += weightedRadiance * (
                    Lobe(nm, 1.217, 437.0, 0.0845, 0.0278) +
                    Lobe(nm, 0.681, 459.0, 0.0385, 0.0725));
            }
            double stepOverThree = 1e-9 / 3.0;
            sum.X *= stepOverThree;
            sum.Y *= stepOverThree;
            sum.Z *= stepOverThree;
            return sum;
        }
    }

    internal sealed class StellarVisualCalibration
    {
        internal readonly double Radius, Temperature, Exponent;
        internal readonly double RelativeVisibleLuminosity;
        internal readonly double LinearRed, LinearGreen, LinearBlue;
        internal readonly double SrgbRed, SrgbGreen, SrgbBlue;
        internal readonly double LinearLuminance, SrgbLuminance;
        private readonly double surfaceVisibleRatio;

        internal StellarVisualCalibration(double radius, double temperature, double exponent,
            double relativeVisibleLuminosity, double surfaceRatio,
            double red, double green, double blue)
        {
            Radius = radius;
            Temperature = temperature;
            Exponent = exponent;
            RelativeVisibleLuminosity = relativeVisibleLuminosity;
            surfaceVisibleRatio = surfaceRatio;
            LinearRed = red;
            LinearGreen = green;
            LinearBlue = blue;
            SrgbRed = StellarVisualMath.ToSrgb(red);
            SrgbGreen = StellarVisualMath.ToSrgb(green);
            SrgbBlue = StellarVisualMath.ToSrgb(blue);
            LinearLuminance = StellarVisualMath.WeightedLuminance(red, green, blue);
            // This is the same weighted scalar in the legacy gamma encoding,
            // provided for the runtime's existing Unity pipeline adaptation.
            // It is NOT an additional physical CIE luminance measurement.
            SrgbLuminance = StellarVisualMath.WeightedLuminance(SrgbRed, SrgbGreen, SrgbBlue);
        }

        internal double RelativeIlluminance(double centreDistance)
        {
            // Negative/NaN distances have no geometric meaning: fail dark.
            // +infinity has the physical limiting illumination zero.
            if (Double.IsNaN(centreDistance) || centreDistance < 0.0 ||
                Double.IsInfinity(centreDistance)) return 0.0;
            double distance = Math.Max(Radius, centreDistance);
            double angularRatio = Radius / distance;
            double referenceRatio = StellarVisualMath.AstronomicalUnit /
                StellarVisualMath.ReferenceRadius;
            // R/d <= 1 keeps this finite even when R and d are extremely large.
            return angularRatio * angularRatio * surfaceVisibleRatio *
                referenceRatio * referenceRatio;
        }

        internal double DisplayIntensity(double centreDistance, double gain, double maxIntensity)
        {
            if (!StellarVisualMath.PositiveFinite(gain) ||
                !StellarVisualMath.PositiveFinite(maxIntensity)) return 0.0;
            double q = RelativeIlluminance(centreDistance);
            if (!(q > 0.0)) return 0.0;
            // Log space prevents intermediate overflow before the display cap.
            double logIntensity = Math.Log(gain) + Exponent * Math.Log(q);
            double logMaximum = Math.Log(maxIntensity);
            if (logIntensity >= logMaximum) return maxIntensity;
            return Math.Exp(logIntensity);
        }
    }
}
