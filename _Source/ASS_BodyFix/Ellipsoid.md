# ASS visual ellipsoids (ASS_BodyFix 1.6.0)

This extension generates an owned scaled-space mesh in memory. It adds
no GPU shader, native library, Kopernicus assembly reference or `.bin` writer.
It is built AnyCPU against the installed KSP 1.12 managed assemblies.

Configure an opt-in body in its ordinary Kopernicus node:

```cfg
Body
{
    name = Jupiter
    ScaledVersion
    {
        ASS_Ellipsoid
        {
            equatorialRadius = 70082069
            polarRadius = 65442199
        }
    }
}
```

Both fields are positive finite **semi-axis lengths in metres**, not diameters,
ratios or altitudes. The polar radius must not exceed the equatorial radius.
The pole follows the scaled body's local Y axis. Both equatorial axes have the
same length. The input is independent of `Properties/radius`. Omit the node to
retain normal Kopernicus behavior. Duplicate or malformed configuration rejects
this feature before any mesh is touched. Values are read from the post-MM
GameDatabase once at MainMenu; configuration changes require restarting KSP.

Only the rendered scaled-space surface changes. Atmosphere, altitude zero,
collision/death limits, gravity, Principia, PQS, resources and solar heating
remain governed by their existing spherical/body configuration. No claim is
made that the resulting body has latitude-dependent atmospheric physics.

The loader preserves the source mesh's UVs, triangle/submesh topology and
materials. It first removes previous axis-aligned ellipticity using the source
vertex envelope (not possibly stale cached bounds), normalizes the directions,
and builds the requested axes using
`ScaledSpace.ScaleFactor` (metres per scaled unit) and the actual transform-axis
scales from `localToWorldMatrix`. This supports an old cached ellipsoid without
applying its flattening twice. A substantially deformed, off-centre, unreadable,
sheared or mirrored source is rejected. It is intended for smooth gas giants,
not terrain-bearing scaled meshes. Mesh normals use the analytic ellipsoid
gradient; Unity recalculates UV tangents and bounds on the owned clone.

It applies after MainMenu and scene-load events, with eight fast startup checks,
then a five-second mesh-reference/transform guard for delayed asset loading.
An unchanged mesh and transform are a no-op; the guard does not read vertices
or allocate a mesh. There is no per-frame update or continuous geometry work.
An absent `ScaledSpace.Instance` is deferred because KSP's ScaleFactor getter
otherwise temporarily returns 1 instead of the instance's normal 6000.
The plugin targets the actual `CelestialBody.scaledBody` used in map/flight
views. A separate decorative planet clone used by the random main-menu scene
is not a target and may retain its original appearance.
On teardown, the original mesh is restored only if the renderer still uses
this plugin's clone; only owned clones are destroyed.

Build (choose an output outside GameData while developing):

```sh
python3 Source/build.py --ksp-root '/path/to/KSP' --output bin/ASS_BodyFix.dll
```

Tests exercise the production geometry/config reader with both requested axis
sets, nonuniform transform scale, an already-oblate cached source, repeated
rebuilds, analytic normals, physical dimensions and malformed configurations.
They do not run Unity lifecycle/rendering; verify the logged axes, map view,
flight close approaches and scene transitions in KSP after deployment.
Tests and output build files belong outside distributable GameData.

The development test harness and audit evidence remain in the authoring workspace; they are not part of this GameData installation.

## Configured ASS planets

Jupiter, Saturn, Uranus and Neptune now use `ASS_Ellipsoid` in their own body
configs. Their former handcrafted `Config/03_Ellipsoid/*.bin` files are retired.
Planet Nine is unchanged.

The Uranus/Neptune migration retains the former visual dimensions (rounded to
metres), plus their existing spherical radius, rotation, atmosphere and orbit:

| Body | Equatorial radius (m) | Polar radius (m) |
| --- | ---: | ---: |
| Uranus | 25556631 | 24975229 |
| Neptune | 24764376 | 24346318 |

These are present-day-like visual reference sizes, not cooling-model predictions
for ASS's future epoch. Ice giants also cool and can contract; their long-term
thermal evolution and heat transport remain uncertain. This migration applies
no assumed contraction percentage and no automatic spin change.
