using ASSBodyFix;
using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;

int assertions = 0;
void Check(bool condition, string label)
{
    assertions++;
    if (!condition) throw new Exception(label);
}
void Near(double actual, double expected, double relative, string label)
{
    Check(double.IsFinite(actual) && Math.Abs(actual - expected) <= relative * Math.Max(Math.Abs(expected), 1e-20),
        $"{label}: expected {expected:R}, actual {actual:R}");
}
StellarVisualCalibration Create(double radius, double temperature, double exposure = 0.25)
{
    Check(StellarVisualMath.TryCreate(radius, temperature, exposure, out var c), "valid calibration");
    return c;
}

double rs = 695700000, au = 149597870700;
var sun = Create(rs, 5772);
Near(sun.RelativeVisibleLuminosity, 1, 2e-14, "solar luminosity reference");
Near(sun.RelativeIlluminance(au), 1, 2e-14, "solar illumination reference");
var twice = Create(2 * rs, 5772);
Near(twice.RelativeVisibleLuminosity, 4, 2e-14, "radius squared");
Near(twice.RelativeIlluminance(au), 4, 2e-14, "radius illumination squared");
Near(sun.RelativeIlluminance(au * 2), .25, 2e-14, "inverse square distance");
Near(sun.RelativeIlluminance(au * 10), .01, 2e-14, "inverse square distance large");
Near(twice.LinearGreen, sun.LinearGreen, 1e-14, "radius does not tint star");
Near(twice.LinearBlue, sun.LinearBlue, 1e-14, "radius does not tint star blue");
var current = Create(1046402370, 5640.81);
Near(current.RelativeVisibleLuminosity, 2.0358785304506717, 0.0003, "current Sun visible luminosity versus CIE table");
Near(current.RelativeIlluminance(228331230049.41), .873920755808788, 0.0003, "current Mars versus CIE table");
Near(current.LinearGreen, .8633213609507676, .015, "current green versus CIE table");
Near(current.LinearBlue, .7884590590725926, .015, "current blue versus CIE table");
Near(current.SrgbGreen, .9373335218240029, .008, "current sRGB green versus CIE table");
Near(current.SrgbBlue, .9005287772581698, .008, "current sRGB blue versus CIE table");
Near(sun.DisplayIntensity(au * 2, 1, 8), Math.Sqrt(.5), 2e-14, "quarter power exposure");
Near(sun.DisplayIntensity(au, .9, 8), .9, 2e-14, "IVA/visual gain");
Near(sun.DisplayIntensity(0, 1, 8), 8, 1e-14, "display cap at star");
Near(sun.RelativeIlluminance(0), sun.RelativeIlluminance(rs), 1e-14, "centre clamps to photosphere");
Near(sun.RelativeIlluminance(rs * .9), sun.RelativeIlluminance(rs), 1e-14, "inside sphere clamps");
var raw = Create(rs, 5772, 1);
Near(raw.DisplayIntensity(2 * au, 1, 8), .25, 2e-14, "linear exposure mode");
var tinyPower = Create(rs, 5772, double.Epsilon);
Near(tinyPower.DisplayIntensity(2 * au, 1, 8), 1, 1e-14, "tiny positive exponent finite");
var extremePower = Create(rs, 5772, double.MaxValue);
Near(extremePower.DisplayIntensity(2 * au, 1, 8), 0, 1e-14, "extreme exponent underflow safe");
Near(extremePower.DisplayIntensity(.1 * au, 1, 8), 8, 1e-14, "extreme exponent overflow capped");

foreach (double invalid in new[] { double.NaN, double.PositiveInfinity, double.NegativeInfinity, 0d, -1d })
{
    Check(!StellarVisualMath.TryCreate(invalid, 5772, .25, out var c) && c == null, "reject invalid radius");
    Check(!StellarVisualMath.TryCreate(rs, invalid, .25, out c) && c == null, "reject invalid temperature");
    Check(!StellarVisualMath.TryCreate(rs, 5772, invalid, out c) && c == null, "reject invalid exponent");
}
foreach (double invalid in new[] { 999.999, 40000.001 })
    Check(!StellarVisualMath.TryCreate(rs, invalid, .25, out _), "reject out of band temperature");
foreach (double invalid in new[] { double.NaN, double.NegativeInfinity, -1d, double.PositiveInfinity })
    Check(sun.RelativeIlluminance(invalid) == 0, "invalid distance fails dark");
foreach (double invalid in new[] { double.NaN, double.PositiveInfinity, double.NegativeInfinity, 0d, -1d })
{
    Check(sun.DisplayIntensity(au, invalid, 8) == 0, "invalid gain fails dark");
    Check(sun.DisplayIntensity(au, 1, invalid) == 0, "invalid maximum fails dark");
}
Check(!StellarVisualMath.TryCreate(double.MaxValue, 5772, .25, out _), "reject overflowing relative luminosity");
Check(!StellarVisualMath.TryCreate(double.Epsilon, 5772, .25, out _), "reject underflowing relative luminosity");
var huge = Create(1e150, 40000);
Check(double.IsFinite(huge.RelativeIlluminance(1e151)), "huge finite geometry");
Check(huge.DisplayIntensity(1e151, double.MaxValue, 8) == 8, "huge finite gain capped");
Check(sun.RelativeIlluminance(double.MaxValue) == 0, "far distance underflow safe");

// Independent oracle: official CIE table is test input only, never compiled
// into production. A separately written Planck integrator (trapezoid) tests
// both the analytic-CIE approximation and the full temperature range.
string root = Path.GetFullPath(args.Length > 0 ? args[0] : "..");
byte[] csv = File.ReadAllBytes(Path.Combine(root, "CIE_xyz_1931_2deg.csv"));
Check(Convert.ToHexString(MD5.HashData(csv)).ToLowerInvariant() == "17cca777db64b17170f06f67ce9d3ab7", "official CIE checksum");
var table = System.Text.Encoding.UTF8.GetString(csv).Split('\n', StringSplitOptions.RemoveEmptyEntries)
    .Select(line => line.Trim().Split(',').Select(x => double.Parse(x, CultureInfo.InvariantCulture)).ToArray()).ToArray();
double[] Oracle(double temperature)
{
    double[] xyz = new double[3];
    for (int j = 0; j < table.Length; j++)
    {
        double lambda = table[j][0] / 1e9;
        double flux = (2 * 6.62607015e-34 * Math.Pow(299792458d, 2)) /
            (Math.Pow(lambda, 5) * (Math.Exp((6.62607015e-34 * 299792458d) /
            (1.380649e-23 * temperature * lambda)) - 1));
        double weight = j == 0 || j == table.Length - 1 ? .5 : 1;
        for (int i = 0; i < 3; i++) xyz[i] += weight * flux * table[j][i + 1] * 1e-9;
    }
    return xyz;
}
double[] Rgb(double[] xyz)
{
    double x = xyz[0] / xyz[1], z = xyz[2] / xyz[1];
    double[] rgb = { 3.2406255 * x - 1.5372080 - .4986286 * z,
        -.9689307 * x + 1.8757561 + .0415175 * z,
        .0557101 * x - .2040211 + 1.0569959 * z };
    rgb = rgb.Select(v => Math.Max(0, v)).ToArray();
    double maximum = rgb.Max();
    return rgb.Select(v => v / maximum).ToArray();
}
var samples = new List<object>();
double refY = Oracle(5772)[1], maxRatioError = 0, maxRgbError = 0;
for (int temperature = 1000; temperature <= 40000; temperature += 250)
{
    var calibration = Create(rs, temperature);
    double[] xyz = Oracle(temperature), rgb = Rgb(xyz);
    double exactRatio = xyz[1] / refY;
    double ratioError = Math.Abs(calibration.RelativeVisibleLuminosity / exactRatio - 1);
    double rgbError = Math.Max(Math.Abs(calibration.LinearRed - rgb[0]),
        Math.Max(Math.Abs(calibration.LinearGreen - rgb[1]), Math.Abs(calibration.LinearBlue - rgb[2])));
    maxRatioError = Math.Max(maxRatioError, ratioError);
    maxRgbError = Math.Max(maxRgbError, rgbError);
    Check(double.IsFinite(calibration.RelativeVisibleLuminosity) && calibration.RelativeVisibleLuminosity > 0, "sweep finite luminosity");
    Check(calibration.LinearRed >= 0 && calibration.LinearRed <= 1 && calibration.LinearGreen >= 0 && calibration.LinearGreen <= 1 && calibration.LinearBlue >= 0 && calibration.LinearBlue <= 1, "sweep gamut");
    Check(calibration.LinearLuminance > 0 && calibration.SrgbLuminance > 0, "sweep luminance scalar");
    Check(ratioError < .01, "relative photopic fit within 1 percent over 1000-40000K");
    Check(rgbError < .021, "absolute linear RGB fit within .021 over 1000-40000K");
    samples.Add(new { temperature, exactRatio, approximateRatio = calibration.RelativeVisibleLuminosity, ratioError, rgbError });
}
var result = new { status = "passed", assertions, maxRelativePhotopicError = maxRatioError,
    maxAbsoluteLinearRgbError = maxRgbError,
    currentSun = new { current.RelativeVisibleLuminosity, current.LinearRed, current.LinearGreen, current.LinearBlue,
        current.SrgbRed, current.SrgbGreen, current.SrgbBlue, current.LinearLuminance, current.SrgbLuminance,
        marsRelativeIlluminance = current.RelativeIlluminance(228331230049.41),
        marsDisplayIntensity = current.DisplayIntensity(228331230049.41, 1, 8) }, samples };
File.WriteAllText(Path.Combine(root, "MathTests/results.json"), JsonSerializer.Serialize(result, new JsonSerializerOptions { WriteIndented = true }) + "\n");
Console.WriteLine($"PASS: {assertions} assertions; max photopic relative error={maxRatioError:P6}; max absolute linear RGB error={maxRgbError:G8}");
Console.WriteLine(JsonSerializer.Serialize(result.currentSun, new JsonSerializerOptions { WriteIndented = true }));
