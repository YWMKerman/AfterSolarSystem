# EVE map-parting source review

Reviewed source: `Source/EVEMapCloudFix.cs`, SHA-256 `5cc143b16fdba90acfb8976074a961f642129d28c5cb35c7dda7472c0ce7c780`.

The first test run found that method discovery alone did not guarantee an exact argument signature: the default reflection binder can widen an `int` search to a `float` parameter. Inspection of the installed `0Harmony.dll` confirmed that `AccessTools.Method` uses this binder and flags 15420, without `ExactBinding`. The source now explicitly checks the three returned parameter types; the incompatible-signature case passes without altering the test fixture to conceal the issue.

No further blocking issue was found in the reviewed implementation. The patch targets only the existing EVE helper and changes its second integer argument to zero. Its void prefix keeps original execution, which clears both cloud and scaled-shadow material flags rather than merely preventing future writes. The class does not reference the EVE assembly at compile time or modify cloud textures, opacity, terrain, or camera state. Duplicate installation is guarded, and a partial Harmony failure removes only this patch owner's hooks and permits retry.

The patch also requires `CloudsRaymarchedVolume` and `RaymarchedCloudsQualityManager` in the same assembly as `Clouds2D`. Ordinary EVE and legacy particle clouds do not satisfy this gate. Missing or foreign-assembly marker types are rejected.

All 15 grouped host simulations pass. This validates source-level guards and the inspected helper contract; it does not validate actual Harmony detours or Unity rendering. A full KSP restart and visual inspection of cloud/aurora coverage remain necessary.
