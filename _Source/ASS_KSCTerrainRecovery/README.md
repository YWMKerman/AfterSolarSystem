# ASS_KSCTerrainRecovery 0.1.0 — experimental recovery test

This is a bounded recovery test for the Mars KSC terrain display after switching saves. The underlying cause is not established. A successful `RebuildSphere` return does not prove visual recovery.

The plugin remembers the most recent nonempty save name seen in KSC or Flight during the current KSP process. Main menu and other scenes do not erase that memory. Only entering KSC with a different save name arms recovery. Initial startup, returning to KSC from Flight in the same save, and Flight scenes never rebuild terrain.

Recovery waits 45 real seconds after entering the new KSC, then requires five continuous seconds with the same PQS and target: Mars is the home world; its main PQS is started, alive, active, enabled and active in the hierarchy; a target exists; map export is not running; and the main UI Canvas is enabled and active. The earliest attempt is therefore approximately **50 seconds**, delayed further by loading or readiness changes. At 150 seconds without a successful readiness window it gives up. Exiting the scene, changing saves, disabling or destroying the component cancels it and removes its event subscription.

It invokes the public `PQS.RebuildSphere()` **at most once per armed KSC visit**. The attempt is latched before the call, with no retry on exception. This rebuild destroys and regenerates runtime terrain quads, invokes PQSMod lifecycle callbacks, and resets child PQS spheres (including the ocean). It may cause a brief loading pause or temporary terrain disappearance. The plugin does not set terrain fields, change precision settings or the floating origin, edit save files or textures, or manipulate vessels. It uses no Harmony and changes no third-party DLLs.

Log prefix: `[ASS_KSCTerrainRecovery]`. `completed=1 meaning=RebuildSphereReturned` reports only that the call returned; terrain rebuilding can continue afterward. Use ASS_PQSDiagnostics and visual inspection to assess the result.

Installation, when selected for testing: place `ASS_KSCTerrainRecovery.dll` directly inside `GameData/AfterSolarSystem`. Remove that DLL and restart KSP to disable it. This build is initially staged only; no installation is performed by its build script.

Build with a .NET SDK and local KSP 1.12 assemblies:

```text
python3 build.py --ksp-root "path/to/Kerbal Space Program" --output "path/to/ASS_KSCTerrainRecovery.dll"
```

The DLL targets the game's framework assemblies, not .NET 8. No game assemblies are redistributed. Verification includes a real-reference, warnings-as-errors build and 12 lifecycle simulations that compile the actual source against mock KSP/Unity APIs. These simulations cover triggering, timing, cancellation, exception handling, UI readiness, and map-export suppression; they do not simulate Unity terrain rendering or validate an in-game fix.
