# ASS_CubeHeight CPU height-map loader

The new PQS modifier reads six uncompressed 16-bit DDS faces directly as managed byte arrays. It does not create a Unity Texture2D/Cubemap, call a GPU graphics API, decode BC formats, use Kopernicus OnDemand, load an asset bundle, or import a native DLL. The same AnyCPU IL assembly is intended for Windows x64 and macOS Intel / the x64 game under Rosetta 2. Actual game sessions on those platforms have not yet been tested; a common code path is not proof of identical runtime behavior or performance.

This loader is independent of the separate macOS-only ASS_Mars32K **color** shader. Disabling the color package does not disable this height modifier. A six-face CPU height map is a cubemap projection, not a GPU Cubemap resource; no Metal/OpenGL/DX-specific shader is needed for terrain height and collision generation.

## Installed APT audit

The actual installed AdvancedPQSTools.dll was inspected, not assumed equivalent to current GitHub source. Its old VertexHeightCubeMap implementation invokes MapSODemandLarge.Load on all six faces for each vertex and decodes HeightAlpha through the OnDemand texture infrastructure. Its current upstream source differs in sampling and loading. This purpose-built modifier avoids depending on that old lifecycle or upgrading AdvancedPQSTools globally.

## Data contract

- Six equally sized square **L16 DDS** files, with little-endian uint16 payloads, one mip level or mipCount zero, DDPF_LUMINANCE flag 0x20000, 16 bit, R mask 65535, pitch 2×width.
- Encoded normalized height is `q / 65535.0`; this intentionally differs from the old HeightAlpha R+A normalization.
- **Closed-grid coordinates:** texel `[y,x]` is at `u=x/(N−1), v=y/(N−1)`. Shared edge texels must encode the same physical height. Sampling uses `u*(N−1),v*(N−1)` with bilinear interpolation. This is not the half-pixel grid used by the color texture pipeline.
- Raw DDS row/face orientation follows the approved height generator: Xp centre lon0; Xn lon180; Zp lon+90; Zn lon−90; Yp north; Yn south. See `CubeHeightData.Direction` and `Project` for complete axis matrices.
- Height contribution is `offset + deformity * sampledHeight`. Modifiers before and after it retain their established order. The optional patch retains `order=100`, `offset=-6640`, `deformity=29442`, radius scaling false.

All file reads happen during OnSetup. Six 8192² maps use 805,306,368 payload bytes (768 MiB) in system RAM, shared through a static cache across cloned PQS objects and scene changes. They remain resident until the game exits; no scene-change unload race is introduced. There is no second expanded RGB(A) copy and no additional height-map VRAM allocation. The initial file read can add startup time.

All six paths are checked before allocating maps. Bad format, length or missing faces selects the main 16K `fallbackMap` with the old 16-bit HeightAlpha decoding and Mitchell B=1, C=0 interpolation. The final float conversion and per-channel float multiplication match the installed APT/MapSO IL. A missing/bad fallback is an error, not a silently flat planet. A failed cubemap is not retried every vertex or every scene; repair files and restart to retry.

## Installation and removal

The main Mars configuration always defines VertexMitchellNetravaliHeightMap16 with a single 16384 by 8192 Mars_Height.dds in AfterSolarSystem/Textures/PluginData/04_MarsSystem/00_Mars. Leave ASS_CubeHeight.dll in AfterSolarSystem/Plugins. The loader alone does not enable the six faces.

Installing the optional GameData/ASS-2 directory adds Mars.cfg. After the ASS pass, that patch replaces the single Mars height node with ASSCubeHeight when the loader is installed. The six original L16 faces are in ASS-2/PluginData/MarsCube. The base height is also the loader fallback. The base and optional scaled meshes use distinct cache paths. Parallax Continued keeps its own scaled mesh when present. Both installations share the same 16K Mars_NRM.dds. Parallax Continued also reads Mars_Height.dds directly, including when ASS-2 is installed. Its -6340 to 23102 m range corresponds to the PQS offset and 29442 m relief before local filtering, Simplex noise and flattening. Remove the entire ASS-2 folder to switch back. Do not install earlier sample patches.

Assembly metadata confirms the name is `ASS_CubeHeight` (version 0.0.0.0; no KSPAssembly attribute). The installed ModuleManager 4.2.3 `GenerateModList` uses `Assembly.GetName().Name` for its mod identifiers, so `:NEEDS[ASS_CubeHeight]` matches without requiring a KSPAssembly attribute. A metadata scan of all installed GameData assemblies found no other type named `ASSCubeHeight`.

Do not leave both old and new height contributions enabled at order100. This modifier does not automatically update scaled-space mesh caches, precomputed normals, coast-colored maps, or Parallax displacement maps. Those need corresponding review when actual terrain changes. It adds no Burst-specific batch implementation; ordinary PQS execution is the supported path. BurstPQS uses an exact-type registry, so it detects this modifier as unsupported and falls back to ordinary PQS for Mars instead of incorrectly using its inherited VertexHeightMap adapter. Other bodies can retain their Burst acceleration.

## Build / validation

```sh
python3 build.py --ksp-root '/path/to/Kerbal Space Program' --output bin/ASS_CubeHeight.dll
dotnet run --project Tests/Tests.csproj -c Release
```

Build targets game-provided framework and Kopernicus references with AnyCPU IL and warnings as errors. It requires a .NET SDK to compile, not to run inside KSP.

Tests cover 10,000 independent analytic sphere samples, 24,000 seam approaches, axis round trips, PQS UV conversion, valid little-endian DDS decoding, truncated/compressed DDS rejection and legacy fallback decoding. Numerical tests are performed with the exact `CubeHeightData.cs` used by the game DLL. They are not a substitute for launching KSP and checking land, collision and loaded spacecraft heights.

The same numerical executable can sample final assets for cross-checks:

```sh
dotnet Tests/bin/Release/net8.0/Tests.dll sample /path/to/six-faces latlon.csv
```

Each input row is `latitude,longitude` in degrees; output appends normalized height. It reads `MarsHeightXn.dds` and the other five axis names.

For independent generator/loader parity, `parity /path/to/six-faces cpu-parity-fixture.f64` reads rows of four little-endian float64 values `(geoX,geoY,geoZ,expectedHeightContributionMeters)`. It requires agreement to better than one micrometre with `sample*29442-6640`.

Final v2 six-face 8192² assets with bilateral coast protection passed this check at 2,048 directions: maximum discrepancy 1.6371×10⁻¹⁰ m, RMS 8.1635×10⁻¹² m. The strict game loader accepted every actual DDS header and payload length. `final8k-parity.json` and `final8k-headers.json` bind this result to the complete face hashes and manifest SHA256 `3874732e75f71679a64bb4a4e4c5b134cac6b947b0ba064a82a453f37ffe3cb0`.

`ParserSmoke` loads the actual local game and Kopernicus assemblies using reflection, calls `ConfigNode.Parse` on the optional patch, and runs the installed Kopernicus parser against detached managed PQS fields. It validates all paths, offset, deformity, radius-scaling flag, modifier order and enabled flag, and calls Kopernicus's actual name-to-type resolver. This smoke passed with zero parser errors. It deliberately does not create Unity GameObjects or invoke OnSetup, and is not a game scene test.

```sh
dotnet run --project ParserSmoke/ParserSmoke.csproj -c Release -- '/path/to/Kerbal Space Program' bin/ASS_CubeHeight.dll /path/to/GameData/ASS-2/Mars.cfg
```

This source contains newly written sampler/loader code and no copied upstream shader or NASA raster. DEM texture licensing is documented with the asset package separately.
