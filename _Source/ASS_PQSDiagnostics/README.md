# ASS_PQSDiagnostics 1.1

Temporary, observation-only diagnostics for the Mars/Titan terrain problem in KSP 1.12.5. This is not a terrain repair. The DLL is staged for review and has not been tested in a running game.

## Installation and collection

Place `ASS_PQSDiagnostics.dll` inside `GameData/AfterSolarSystem`, then fully restart KSP. The only active scenes are the space center and flight. Reproduce the coarse/floating space center, allow at least two minutes after entering it, launch a vessel, wait two minutes, and return to the space center if useful. Preserve `KSP.log` and `Player.log`; all diagnostic entries begin `[ASS_PQSDiagnostics]`. Remove this DLL and restart when collection is complete.

Each scene gets a new component and timer. Snapshots occur at 1, 5, 15, 30, 60 and 120 seconds measured from component Awake, plus at most one `onShowUI` event. UI events are deferred to Update and coalesced; long frames crossing several deadlines produce one combined snapshot instead of a burst. There are at most seven snapshots per scene. The component stops observing after its schedule and bounded UI window. There is no per-frame logging. Timing is real time, not game UT; expensive synchronous loading can delay a checkpoint.

## Recorded state

- Scene, save folder, frame, elapsed time and trigger.
- Only the current `FlightGlobals.Bodies` Mars and Titan `body.pqsController`, including object path/instance, active flags, target/secondary target paths and positions, relative target position, target altitude/height, radius bounds, min/max LOD, speed-limited maximum LOD, subdivision flags/thresholds, and existing quad count.
- Existing quad-tree leaf/active-leaf histograms by subdivision, built leaves and mesh/active renderer/collider counts. These are observations of existing nodes, not requests to construct them. Cached/inactive nodes may remain in the tree, so compare both leaf histograms.
- Height-map and MapDecal/MapDecalTangent components: enabled flags, order, offsets, deformity and position/radius where present. Maps report their raw backing-field load state and dimensions; no virtual map getter is invoked. `State=Loaded` means the current Kopernicus state field; `n/a` means that implementation has no matching field. Dimensions alone do not establish valid samples.
- FloatingOrigin raw offset fields and the existing `_floatingOriginOffset` shader global; body/PQS/storage transforms, cached precise position, surface-relative mesh mode and vertex-build requirement flags. These field names were inspected in the installed KSP assembly.
- The four nearest active **LOD 10 leaves** per body, chosen by existing body-local `positionPlanet` versus `relativeTargetPosition`, so a bad world transform does not exclude the geographically relevant quad. Logs include actual transform, cached positions, the residual between its actual center and the center predicted from the PQS transform and `positionPlanet`, bounds, visibility/active flags, renderer layer, camera clipping/culling mask, mesh/filter/collider identities and shared material/shader identity. No `.material` or `MeshFilter.mesh` accessor is used, because those can instantiate resources.
- Up to nine existing draw-mesh vertices per selected quad are inspected (3x3 corners/edge centers/center for square grids; evenly spaced otherwise). The existing `MeshFilter.sharedMesh` must be readable and have at most 4,096 vertices before its bounded vertex-array copy is made. Each sample reports physical radius and altitude measured from the current body transform, corresponding cached `PQ.verts` altitude, and local-coordinate difference. These are **mesh data reads**, not terrain queries. The full mesh is not regenerated or uploaded. Nonreadable/oversized meshes are explicitly skipped.

Bounds per body/snapshot: 8,192 quad nodes; 512 transform nodes; 128 PQSMod components; 32 reported height/decal components. Child PQS (including oceans) and quad transform hierarchies are excluded from the main-sphere mod traversal. Any truncation is marked `capped=true`. Empty or capped histograms must not be read as a complete mesh census. Target paths are limited to 24 ancestors.

Detailed bounds are four quads per body, one array copy of at most 4,096 vertices per selected quad, and at most nine vertex computations per quad. There are no detailed samples if no active LOD 10 leaf is present. This is deliberately not a census of every visible mesh or shader-displaced vertex.

## Reading the new comparison

- Bad cached and draw-mesh local vertices with matching transforms suggest the already-built geometry is wrong; compare MapDecal cached state and the build flags.
- Cached vertices differing from the actual shared draw mesh indicate a mesh reference/upload mismatch.
- A large `actualMinusExpectedCenter` or inconsistent `PrecisePosition` suggests position synchronization rather than absent height data. Small sub-meter residuals are possible from Unity float transforms and should not be treated as a large placement failure.
- Valid vertices and placements with an invisible renderer, wrong layer/culling mask, or materially different bounds/material indicate visibility/rendering instead. Shader effects are not measured by CPU mesh vertices.
- A large camera world position alone is only a correlation: all objects may have shifted together, and float spacing at several million meters is much smaller than a kilometer-scale terrain hole. Compare residuals and actual mesh altitudes before selecting a repair.

The 1.0 run already showed matching LOD 10 leaf counts and loaded height maps in faulty and recovered KSC. At closely matched camera positions, `targetAltitude - targetHeight` was 3328.1473 m versus 3328.1561 m. Therefore version 1.1 does not assume that subdivision or height-map loading failed. It observes the remaining geometry/placement/rendering distinction.

## Observation constraints

The plugin does not call `GetSurfaceHeight`, map pixel or texture-loading methods, `RebuildSphere`, `StartUpSphere`, `ActivateSphere`, or any terrain setup/reset method. It does not change PQS fields, presets, game settings, save files, or textures. Reflection reads fields only; there are no arbitrary property getters. Ordinary Unity component/path/render-state getters are used. The only event subscription is `GameEvents.onShowUI`, removed when the observation window closes or the scene destroys the component. It disables only its own component. There is no Harmony, Kopernicus, Principia or third-party assembly reference.

The plugin does not record every terrain lifecycle call, coroutine existence or every frame of refinement, and does not independently validate height pixels. It can show wrong/null targets, disabled subdivision, limited LOD, absent/unchanging leaf structure, or unavailable maps at the sampled times. Those observations still need comparison between bad KSC and recovered flight/KSC before identifying a cause. Even read-only traversal has a finite observation cost; no game-side timing claim is made before a runtime trial.

## Build

Use an installed .NET SDK and the local game's managed assemblies; no NuGet packages or downloaded game binaries are used:

```sh
python3 build.py --ksp-root '/path/to/Kerbal Space Program' --output '/path/to/ASS_PQSDiagnostics.dll'
```

The build targets AnyCPU using the game's framework references, C# 7.3, optimization and deterministic output, with warnings treated as errors. The script supports macOS and Windows KSP managed-directory layouts. It writes only the explicitly selected output (default is a local sibling `GameData/AfterSolarSystem` directory).
