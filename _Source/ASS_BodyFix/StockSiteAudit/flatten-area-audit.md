# Glacier Lake terrain preparation: installed parser audit

Read-only check of the currently installed `Kopernicus.dll`, local KSP `Assembly-CSharp.dll`, and live `04-0_Mars.cfg`, on 2026-12-08. No live files were changed.

## The installed cfg loader supports FlattenArea

The installed type is `Kopernicus.Configuration.ModLoader.FlattenArea`, wrapping the stock `PQSMod_FlattenArea`. Metadata `ParserTarget` attributes and setter IL expose exactly:

- `DEBUG_showColors`
- `flattenTo`
- `innerRadius`
- `outerRadius`
- lowercase scalar `position` (Vector3), or uppercase nested `Position` (PositionParser)
- `smoothEnd`, `smoothStart`
- inherited `order`, `enabled`, `name`.

The loader does **not** expose stock native `useLatLon`, `bodyName`, `body`, `lat`, `lon`, `alt`, or `removeScatter` fields. Placing those names in a cfg is not a supported way to set them. Use the uppercase `Position` node instead. Its exact property names are `latitude`, `longitude`, `altitude`.

`PositionParser` reads `Kopernicus:currentBody` from parser state, obtains that body's radius, and calls `Utility.LLAtoECEF(latitude, longitude, altitude, currentRadius)`. The resulting Vector3 is assigned to the stock mod's `position`. The native `useLatLon` can remain its default false. Native OnSetup normalizes position and caches angular inner/outer radii, plus `flattenToRadius = sphere.radius + flattenTo`; no explicit runtime body-reference assignment is required for this cfg route.

## Exact ready-to-insert node

Place this under Mars `PQS { Mods { ... } }`, with the other terrain modifiers:

```cfg
FlattenArea
{
    name = ASS_GlacierLake_Flatten
    enabled = true
    order = 999994
    flattenTo = 4399.322
    innerRadius = 400
    outerRadius = 800
    smoothStart = 0
    smoothEnd = 0
    DEBUG_showColors = false
    Position
    {
        latitude = -84.59932
        longitude = -21.00020
        altitude = 4399.322
    }
}
```

The reference altitude supplied by the task is 4399.322 m. `flattenTo` is an absolute altitude above the body's configured radius, not an added deformation. The Position altitude specifies a point along the placement direction; the native mod normalizes this vector, so flattenTo is the field that sets actual ground height.

The 400 m core encloses the audited Glacier dressing horizontal radius 361.930 m and the main pad radius 53.005 m. The 400–800 m annulus blends back to the original terrain by native CubicHermite with zero endpoint slopes. Terrain beyond the outer radius keeps its incoming height. Native FlattenArea gives a **constant-radius ground surface**, not a Euclidean tangent plane; curvature drop across 400 m on Mars is only about 2.4 cm, appropriate for this facility.

## Ordering and lifecycle

The current Mars cfg's altitude-altering stages are:

| Modifier | Current order |
|---|---:|
| VertexSimplexHeight `_HeightNoise`, deformity 128 | 11 |
| FlattenOcean | 99 |
| ASSCubeHeight / fallback VertexMitchellNetravaliHeightMap16 | 100 |
| KSC MapDecalTangent | 999993 |

The later VertexColorSolid/VertexColorMapBlend/VertexSimplexNoiseColor and LandControl nodes are colour/scatter work. The current LandControl has no alterAltitude/deformity rule. Setting the new FlattenArea to **999994** puts it after all current height changes and before VertexColorSolid (999999) and LandControl (9999991). This makes the platform's final height feed subsequent surface classification. Its geographic extent is far from the existing KSC decal; the later order additionally prevents an old decal from overwriting it if future placements move.

Cfg creation happens during planet construction, before the native stock-launch-site setup coroutine moves the facilities. The native terrain engine therefore already has the flatten modifier when City2 samples the surface. There is no need to inject another runtime FlattenArea solely for this terrain preparation. Do not duplicate both cfg and runtime flatten nodes for the same site.

If scatter exclusion is required, `removeScatter` must be set through a narrowly scoped runtime reference to this exact `PQSMod_FlattenArea` (native field exists but the installed Kopernicus cfg wrapper does not expose it), or via a suitable separate scatter rule. It is not part of the minimum terrain node above. Current task only requires the topography audit.

The main pad should retain native snapToSurface and its 2.5 m snapHeightOffset, producing a nominal City2 root altitude 4401.822 m before any mobile-pad raycast adjustment. Dressing City2 uses offset 0, at nominal 4399.322 m. Re-ground each dressing building independently: their authored vertical offsets assume the original Kerbin slope and cannot be left as-is on this platform.

## Evidence and limits

`flatten-parser-attributes.txt` records exact property aliases extracted from the **installed** DLL. `ParserAttributes/` is the reproducing metadata tool. Setter and PositionParser method IL were cross-checked in `../mars-height-cubemap-20261208/review/kopernicus-all.il.txt`; native stock behavior in `../dessert-airfield-20261206/flatten-area.il.txt`. The local game assembly hash matches the earlier inspected binary. This is a static cfg/parser and geometry check; it does not assert a completed cold-start in-game terrain/launch test.
