# Stellar radiation verification

These checks validate the production source and transformed **installed-game** method bodies without starting KSP. They are not an in-game thermal or Unity/Harmony detour test.

Prerequisites: .NET 8 SDK, the user's local KSP 1.12 installation, installed Kopernicus and Harmony. No game DLLs or binaries are distributed with this test source.

From the `ASS_BodyFix` source project root, set `KSP_ROOT` to the game directory, then build the plugin and run:

```sh
python3 Source/build.py --ksp-root "$KSP_ROOT" --output GameData/AfterSolarSystem/ASS_BodyFix.dll

dotnet run --project StellarTests/ModelHost/ModelHost.csproj -- Source/StellarLuminosityModel.cs StellarTests/model-host-results.json

dotnet run --project StellarTests/ILProbe/ILProbe.csproj -p:KspRoot="$KSP_ROOT" -- "$KSP_ROOT" . GameData/AfterSolarSystem/ASS_BodyFix.dll
```

`ILProbe` currently expects both `Kopernicus.dll` and `Kopernicus.zRetooled.dll`, matching the audited installation. It loads them into separate .NET assembly load contexts that share the same stock KSP types, proving target discovery and transformation support both distinct Kopernicus type identities. For an installation containing only one Kopernicus binary, adapt the fixture list and expected target count; this does not imply the plugin requires both binaries.

## Checks performed

- `ModelHost`: production `StellarLuminosityModel.cs` compiled directly against minimal KSP/Unity/Harmony stand-ins; 18 groups and 71 assertions covering independent solar constants, R²/T⁴ scaling, home-orbit normalization, Mercury irradiance, invalid/overflow inputs, strict and transactional configuration, locale handling, all hook identities, initialization retries, shifter replacement, radius/home-orbit changes, multiple stars, and preservation of visual/insolation fields.
- `ILProbe`: independently decodes real method bodies using `MethodBody.GetILAsByteArray` and `Module.ResolveMember`; passes real `CodeInstruction`s and real `MethodInfo`s to the compiled production `Rewrite` method. It checks five targets (stock plus two methods in each Kopernicus identity), verifies all branches and selected native calls are preserved, performs graph-based stack-depth checks on original and rewritten IL, emits the rewritten body as a DynamicMethod delegate, and rejects changes to the audited IL contract. It also checks eight pure distance boundaries and five resulting-flux invariants through the compiled production helper.
- Parent verification additionally covers loader transaction/rollback behavior, unchanged existing plugin method IL, assembly metadata, and installed binary hashes.

## Host limitations

The game's bundled older Harmony cannot initialize its runtime detour machinery under this host's .NET 8 runtime. Therefore the probe decodes original IL independently and does **not** claim to have installed live Harmony hooks.

DynamicMethod emission and delegate creation succeed. Forced JIT preparation encounters Unity native ECall security restrictions outside the Unity player. This is recorded in `real-il-results.json`; it is **not** reported as a passed JIT or game test. Runtime checks still require restarting KSP and testing irradiance, eclipse behavior, solar panels, and a fresh vessel near the star. Existing overheated vessel temperatures are preserved intentionally.
