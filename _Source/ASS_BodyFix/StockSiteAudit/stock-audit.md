# Four stock hidden launch sites: read-only audit

Examined the user's installed KSP assets and Assembly-CSharp.dll on 2026-12-08. Assembly SHA-256: `8a20892953fc14c02f352b393eb6712c665156d94a7d846d16c20a7de3e22f27`. No live game config, source, asset, or save was changed. This is static evidence, not an in-game launch test.

## Identities, menus, and DLC

| Stock ID | Display tag | Native original latitude, longitude | Rotation | Snap offset |
|---|---|---|---|---|
| Crater_Launch_Site | #autoLOC_6006117 | 8.38620856910948, −179.697772558105 | 80° | 3.5 m |
| MahiMahi_Launch_Site | #autoLOC_6006118 | −49.8023621105284, −120.765596715708 | 90° | 3.5 m |
| Cove_Launch_Site | #autoLOC_6006119 | 3.74747670276556, −72.2130985258983 | 125° | 3.5 m |
| GlacierLake_Launch_Site | #autoLOC_6006120 | 73.5615269812625, 84.246619756574 | 100° | 2.5 m |

All four use `pqsName=Kerbin`, `BundleName=stock`, `editorFacility=1` (VAB), `nodeType=0`, `requiresPOIVisit=true`, `poiName=POIKerbin` followed by their exact internal ID. These are rocket pads, not SPH runways. All share `MobileLaunchPad/SpawnPoint`, with root-local position `(−0.0399999991, 1.5599999428, −4)` m, forward +Z and up +Y. There is no DLC dependency. The main prefabPath is `Assets/Scenery/PQS/Stock Launch Sites/<ID>.prefab`, while launchSiteTransformURL is the exact ID.

The native editor code accepts `BundleName=stock` separately from `OtherLaunchSitesValid` and the Making History branch. Once registered and correctly bound, changing **only these four** `requiresPOIVisit=false` allows the native VAB list and map nodes without modifying DLC checks, global difficulty, or POI progress. Keep poiName as provenance. Do not add an unnecessary global editor availability override.

The requested Glacier Lake destination is Mars `(−84.59932, −21.00020)`. If preserving its original root +Z true heading 274.246619756574°, the new City2 `rotation` is 205.246819756574° (equivalently −154.753180243426°), since this stock `baseRotFacesNorthPole=false` branch gives heading = 90° + longitude + rotation. Parent task chooses the other three destinations.

## Precise stock asset retrieval

The main pads are complete standalone native prefab GameObjects in `sharedassets9.assets`:

| Site | Standalone GameObject | Its PQSCity2 | Separate original Kerbin child GO |
|---|---:|---:|---:|
| Cove | 6570 | 21013 | 7363 |
| Glacier Lake | 6571 | 21014 | 6969 |
| Mahi Mahi | 6572 | 21015 | 7273 |
| Crater Lake | 6573 | 21016 | 7189 |

The original `PSystemSetup.StockLaunchSites` entries point to the standalone PQSCity2 components (file ID 2, path IDs 21013–21016). Their Transform.m_Father is null. The other four GOs are actual children of the original `Kerbin` PQS Transform 10861. The two sets should not be confused with duplicate runtime facilities.

**`AssetBase.GetPrefab` cannot retrieve the main pads on this installation.** A full decode of level0's AssetBase component 135 found 111 prefabs; none has any of the four main launch-site names. `GetPrefab(string)` loops that array backwards, compares the complete GameObject name with exact string equality, and returns the asset, not a clone.

It **can** retrieve each complete set-dressing prefab, confirmed in the same array:

| AssetBase index | Exact GetPrefab name | sharedassets0 GO |
|---:|---|---:|
| 107 | Crater Set Dressing - Angled Foundations | 13013 |
| 108 | Cove Set Dressing | 12995 |
| 109 | GlacierLake_SetDressing_AngledFoundations | 14990 |
| 110 | MahiMahi Set Dressing | 12986 |

The additionalprefabPaths prefix for each is `Assets/Scenery/PQS/Stock Launch Sites/Launch Sites Set Dressings/Set Dressing Prefabs/`, followed by the exact above name, **without `.prefab`**. Keep these source strings intact.

`BundleLoader.LoadAsset<T>` only reads an actually loaded bundle, with no special `stock` branch. Main `SetupLaunchSites` has no AssetBase fallback when trying a missing main prefab. `SpawnAdditionalPrefabs` does have a fallback: split the additional path on `/` and call AssetBase.GetPrefab(last segment), then Instantiate under the chosen PQS. Consequently, use a source native City2 to instantiate the main pad, and leave the native helper to instantiate its dressing once.

## Safe source lifetime and recommended hook

Installed Kopernicus IL demonstrates the following order in `Injector.Awake`:

1. IL 02c6–02d0 saves `PSystemManager.Instance.systemPrefab` as public `Kopernicus.Injector.StockSystemPrefab`.
2. IL 02d6 `PrePatchFixups` only standardizes the original QuadMeshColliders physics material; it does not remove the four facilities.
3. IL 02dc–02e1 fires `Kopernicus.Events.OnPreLoad`.
4. IL 030c–0323 parses the new system and replaces `PSystemManager.systemPrefab`.

`TemplateLoader.Apply` instantiates `OriginalBody.gameObject` (IL 0007–0018), scaledVersion, and **OriginalBody.pqsVersion** (IL 013c–0158) under `Utility.Deactivator`. Subsequent TemplateLoader.PostApply mod removals operate on `TemplateLoader.Body`, the cloned body/PQS. They do not delete `OriginalBody` in StockSystemPrefab. Thus no global interception of Destroy or removePQSMods is needed.

The smallest practical integration is an Instantly-installed prefix on the ordinary `PSystemSetup.SetupLaunchSites()` entry point, before its coroutine starts:

- Resolve the runtime Mars PQS and exact stock LaunchSite records.
- For each site, prefer its valid standalone `site.pqsCity2.gameObject` source, verifying exact ID, spawn hierarchy, PositionMobileLaunchPad and expected stock metadata. Clone the source before changing any fields; never relocate the shared prefab itself.
- If that source has already been consumed or invalidated, find original Kerbin in `Injector.StockSystemPrefab.rootBody` recursively, inspect its `pqsVersion.GetComponentsInChildren<PQSCity2>(true)`, and take the unique exact-name/objectName matching City2 with the expected MobileLaunchPad/SpawnPoint. This original tree is retained independently of the mod-stripped clone.
- Instantiate the selected whole GameObject under an inactive staging parent, configure only that clone, and then parent it directly under the runtime Mars PQS with the exact ID. Set sphere/body references, target lat/lon/alt and rotation, launchSite references, and the registered source site's pqsName/pqsCity2. Retain the pad's native internal transforms, PositioningPoint, mobile-pad support assemblies, and snap offsets.
- With a ready same-name child under Mars, the native SetupLaunchSites finds it, invokes LaunchSite.Setup, creates the one dressing group through SpawnAdditionalPrefabs, and drives the main pad's raycast/Reset/Orientate/initialization sequence. The helper should not also be manually called to make a duplicate dressing.
- Configure the newly instantiated exact dressing in a SpawnAdditionalPrefabs postfix. Set its Mars sphere, geographical anchor, orientation, and each DayNightGameObjectSwitch's body/lat/lon/alt.

If an independent template cache is desired, an `Events.OnPreLoad` callback registered from the existing Instantly addon is a precise early hook: StockSystemPrefab is already assigned, but new-system parsing/removal has not begun. Clone only the four matching original Kerbin City2 roots and four AssetBase dressings into an **inactive, persistent cache parent**, then create separate runtime instances later. Do not activate or orient cache objects. In the examined code this early cache is optional, because the original tree and serialized standalone prefab references survive the template removal. Avoid an Injector.Awake prefix that assumes StockSystemPrefab has already been assigned.

This audit establishes local static source availability and hook ordering. Add runtime null/uniqueness/scene ownership checks and log failures rather than choosing arbitrary Resources.FindObjectsOfTypeAll matches. When retrying, reuse only the instances owned by this patch and do not clone an already registered runtime pad.

## Terrain, dressing, and model dimensions

All four main roots have only Transform, PQSCity2, CrashObjectName, and PositionMobileLaunchPad. **There is no native FlattenArea or MapDecal.** Their City2 flags are snapToSurface=true, raycastSurface=true, setOnWaterSurface=false, baseRotFacesNorthPole=false, OrientateOnStart=false, OrientateOnPostSetup=false. Main-pad placement is explicitly handled by the native SetupLaunchSites coroutine. The mobile pads have four support/extension assemblies and four BottomPoints, minimumModelClearance=0.5 m, waterModelClearance≈2.7 m.

Each main pad's conservative root-space render/collision mesh envelope is x [−12.204,12.202], y [−11.828,4.624], z [−16.299,51.743] m, maximum horizontal radius 53.005 m. Main structure and spawn hierarchy match across all four.

| Dressing | Horizontal radius from root | Root-space vertical envelope |
|---|---:|---:|
| Cove | 193.175 m | +5.470 to +62.289 m |
| Mahi Mahi | 188.907 m | −16.915 to +40.374 m |
| Crater Lake | 286.654 m | −73.330 to −20.191 m |
| Glacier Lake | 361.930 m | −46.857 to +15.532 m |

Dressing anchors share the main pad's original latitude/longitude and rotation. Their stock snap offsets are 0; raycastSurface=false. Cove/Mahi/Crater set OrientateOnPostSetup=true, but Glacier dressing sets **both OrientateOnStart=false and OrientateOnPostSetup=false**. Enable a controlled deferred positioning path for that relocated clone; merely copying native flags leaves no ordinary automatic orientation callback.

The building groups underneath `Objects` have authored elevations for Kerbin's original slopes. A single root move onto flat Mars terrain will bury or suspend buildings, notably the Crater and Glacier groups. If preparing a flat platform, independently re-ground each building group while preserving its children/meshes and allowing a little foundation burial. Do not flatten a 4 km region by copying the unrelated Dessert airport settings. A roughly 400 m core would enclose these native footprints if that design is chosen, with a locally chosen smooth outer transition; actual plateau height and coast constraints must come from the target Mars terrain audit.

Full exact trees, mobile-pad fields, per-mesh envelopes, and spawn data are in `stock-audit.json` and `prefab-objects.json`; AssetBase registry evidence is `assetbase-prefabs.json`. IL evidence is `assetbase.il.txt`, `bundle-loader.il.txt`, and the referenced earlier `work/dessert-airfield-20261206/setup-launchsites-generic.il.txt` plus `work/mars-height-cubemap-20261208/review/kopernicus-all.il.txt`.

## Lifecycle correction found during implementation review

Do not infer dressing `OnPostSetup` from the native coroutine's final `PQS.ResetModList()`. Installed IL proves `ResetModList -> SetupMods -> Mod_OnSetup` only. `PQS.Mod_OnPostSetup` is called from `PQS.StartSphere(bool)` at IL 0329, conditional on `isAlive` and a non-null target. `PSystemSetup.SetupSystem` deliberately sets the home PQS target to null before invoking SetupLaunchSites, and the existing-City2 branch does not ForceInitPQS. After the coroutine it restores the prior target and loads the next scene; it does not explicitly invoke dressing OnPostSetup.

Therefore a relocated dressing should receive one explicit, scoped initialization/positioning pass after its clone is configured, or after its owned main pad receives the native Orientate call. `OnSetup` initializes native LodObjects before an explicit `OnPostSetup`/`Orientate`. Retaining `OrientateOnPostSetup=true` remains useful for later legitimate sphere restarts, but is insufficient by itself to prove initial setup. Native PQSCity2.OnUpdateFinished can also Orientate a visible, incompletely positioned instance; this is a later proximity-driven fallback, not a deterministic initial placement guarantee.

Main-pad lifecycle is independently confirmed: LaunchSite.Setup sets `isSetup=true` at IL 0228 before returning true. Successful existing-City2 sites are added to `spheresToSetup` at IL 058b–05a2, native resets their PositionMobileLaunchPad, assigns its launchSite, and calls the main City2.Orientate at IL 097f. This path is not skipped by pre-instantiating the main pad.

Evidence: `setup-system.il.txt`; `work/dessert-airfield-20261206/reset-modlist.il.txt`; `setup-mods.il.txt`; `setup-launchsites-generic.il.txt`; `pqscity2.il.txt`; `work/titan-height-diagnosis-20261204/PQS.il.txt`.
