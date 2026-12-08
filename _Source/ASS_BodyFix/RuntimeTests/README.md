# Stellar visual runtime tests

Run from the ASS_BodyFix source package root, with .NET 8 or later:

```sh
dotnet run --project RuntimeTests -- RuntimeTests/results.json
```

The project compiles the **actual** `Source/StellarVisualLighting.cs` and `Source/StellarVisualMath.cs`. Only the KSP, Unity and Harmony boundary is replaced by host doubles. An independent cubic Hermite evaluator evaluates generated float keys and tangents. No NuGet package is needed.

The 16 groups cover strict and transactional configuration, opt-in behavior, unchanged physical fields, prefix-only binding, cache reuse and invalidation, restoring externally changed curves/colors, weak cache ownership and garbage collection, local/scaled/IVA units, unchanged flare AU with its inverse-distance input, gamma/linear intensity-domain compensation, finite monotone curves, invalid runtime state recovery, and isolated Harmony rollback on visual failure.

The final sweep covers 1000, 5640.81 and 40000 K; exponents 0.1, 0.25 and 1; gains 0.01, 1 and 10; and centre distances from the photosphere to 10^17 metres. Additional color checks cover 3000 K and 10000 K. The largest curve contains 835 keys. Results:

| Curve | Maximum relative error | Maximum absolute error |
|---|---:|---:|
| Local / IVA illumination | 0.113665% | 0.00689202 intensity |
| Flare | 0.0350082% | 0.00212494 intensity |

All curve segments, including the extreme far boundary, are tested for finite keys, nonnegative values, correct direction and no overshoot. The final far key is zero at the available float-distance boundary; it is a display-domain boundary, not a physical cut-off. Approximation error near this unplayably distant endpoint is intentionally excluded from the usable-distance accuracy sweep.

These checks do **not** run native Unity interpolation, Unity rendering, native Harmony detours, or game scene transitions. The separate RuntimeProbe validates the exact production reflection binding against installed game assemblies. In-game visual verification remains necessary for exposure preference, sunsets/occlusion, IVA, the map and the installed flare shader.
