# StellarVisualMath independent numerical validation

Compile the actual production source into a pure .NET 8 console host:

```
dotnet run --project work/stellar-visual-20261208/MathTests/MathTests.csproj -- work/stellar-visual-20261208
```

The second argument is the research directory containing the separately downloaded official CIE CSV. The program verifies its original MD5 before use. That table is **test input only**, is not embedded into StellarVisualMath, and is not a game runtime dependency. It is licensed CC BY-SA 4.0 by CIE and must retain that attribution/license if the table is distributed. Source: https://cie.co.at/datatable/cie-1931-colour-matching-functions-2-degree-observer ; DOI https://doi.org/10.25039/CIE.DS.xvudnb9b . Full metadata: https://files.cie.co.at/Publications-datasets/CIE_xyz_1931_2deg.csv_metadata.json .

Production uses a new implementation of the mathematical piecewise-Gaussian CIE approximation in Wyman, Sloan & Shirley, *Simple Analytic Approximations to the CIE XYZ Color Matching Functions*, JCGT 2(2), 2013, equation 4 and table 1: https://jcgt.org/published/0002/02/01/paper.pdf . Coefficients represent that published mathematical fit; the implementation does not copy the paper's C++ code or the CC BY-SA CIE data table. Planck radiance uses exact SI h, c and k; integration is Simpson's rule at 1 nm over 360–830 nm.

The test oracle instead integrates **tabulated CIE values** using a separately written trapezoidal Planck integrator. It checks 157 temperatures from 1000 to 40000 K at 250 K spacing, plus independent earlier 5640.81 K reference numbers. This tests an approximation against external physical data, not against a duplicate of its implementation.

The 1009 assertions cover reference normalization, current Sun, radius-squared scaling, inverse-square distance, radius-independent colour, physical/exposure modes, gains/capping, photosphere/inside-star bounds, finite numbers and invalid inputs, overflow/underflow, complete-temperature-range colour gamut and independent CIE accuracy.

Observed error against the official CIE table over this sampled range:

- Maximum relative visible-luminosity error: **0.743916%**.
- Maximum absolute channel difference in max-normalized linear sRGB: **0.020529246**.
- At the current ASS Sun, approximate relative visible luminosity: **2.0359183680804818** vs tabulated-CIE **2.0358785304506717** (about **0.00196%** difference).
- Current Sun linear max-normalized RGB: `(1, 0.8682530455, 0.7905402700)`.
- Current Sun display sRGB: `(1, 0.9396915403, 0.9015788889)`, about `(255,240,230)`.
- ASS Mars SMA q: **0.8739378565**; exposure exponent 0.25, gain 1, cap 8 gives **0.9668745703** before runtime colour-luminance normalization.

The numerical colour error is a fit approximation, strongest at low temperatures; it is not a claim of exact stellar spectroscopy or of perceptual equality under all displays. The runtime must preserve separate physical q, display exposure and Unity colour encoding semantics.

## Production API

Namespace `ASSBodyFix`:

```
internal static bool StellarVisualMath.TryCreate(
    double radius, double temperature, double exposureExponent,
    out StellarVisualCalibration calibration)
```

All requested calibration fields are `internal readonly double`: `Radius`, `Temperature`, `Exponent`, `RelativeVisibleLuminosity`, `LinearRed/Green/Blue`, `SrgbRed/Green/Blue`, `LinearLuminance`, `SrgbLuminance`.

```
calibration.RelativeIlluminance(double centreDistance)
calibration.DisplayIntensity(double centreDistance, double gain, double maxIntensity)
```

RelativeIlluminance is normalized to the 5772 K, 695700000 m reference Sun at 1 AU. Distances from zero to R use R; negative/NaN/infinite distances return zero (positive infinity's physical limit). DisplayIntensity applies `gain*q^Exponent` and caps the result; it does not apply a colour-luminance correction. Invalid/nonpositive gain or maxIntensity returns zero.

TryCreate accepts finite positive radius/exponent and 1000–40000 K inclusive. A radius whose relative luminosity cannot be represented as a finite positive double is rejected. On rejection the output is null. No Unity types, allocations on distance evaluation, external lookup files or GPU dependencies are used.

`SrgbLuminance` is a weighted brightness scalar of the gamma-encoded RGB for legacy renderer normalization. Unlike `LinearLuminance`, it is not a physical CIE linear luminance.
