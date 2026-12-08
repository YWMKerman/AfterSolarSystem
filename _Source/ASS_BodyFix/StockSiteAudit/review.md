# Frozen-source review: four stock launch sites on Mars

**Verdict: no unresolved blocking findings in the frozen implementation.** Static review is complete for the scoped restoration code. The package can proceed to the parent's backup/install step; actual Unity scene placement and launch remain in-game verification.

Reviewed on 2026-12-08 by the independent stock-asset/lifecycle audit agent. This agent changed no live source, DLL, configuration, game asset or save.

## Pinned artifacts

| Artifact | SHA-256 |
|---|---|
| `Source/StockLaunchSitesFix.cs` | `66726b626580304c46a30feefb625defb93d972a956dad50e1d6eae960d00c85` |
| `Build/ASS_BodyFix.dll` | `b0c73d9bec6b1ce814d008e59535fe36d83ccb99d78268e1000473e508e40851` |
| Local `Assembly-CSharp.dll` used for IL audit | `8a20892953fc14c02f352b393eb6712c665156d94a7d846d16c20a7de3e22f27` |

The implementation agent's final host report has **14 groups and 9,473 passing assertions**. I read the production source, corresponding host test cases/doubles and report, and independently verified the artifact hashes. I did not repeat the unchanged test suite. The separate release checker owns the full-assembly regression comparison with the prior DLL.

## Findings resolved before this freeze

1. **Kopernicus stock source retrieval.** Installed `Injector.StockSystemPrefab` is a static property, not a field named StockSystemPrefab. The fallback now reflects its getter, retaining the primary exact serialized unparented pad prefab path. It searches only the preserved original Kerbin PQS, checks uniqueness and expected hierarchy, and never relocates that source.
2. **Dressing first-position lifecycle.** Native ResetModList only runs OnSetup; it does not run OnPostSetup. The existing-City2 setup branch also skips ForceInitPQS, while SetupSystem has already cleared its PQS target. The final source now uses its main pad's native Orientate postfix to call the corresponding owned dressing's OnSetup/OnPostSetup with a reentry guard. This deterministically positions the dressing and grounds its supports before relying on later proximity/sphere startup. Editor entry can retry failed initialization/sampling. A host regression explicitly drives this main-pad sequence without StartSphere.
3. **Cached launch-site body reference.** Native LaunchSite.Body has a separate private lazy `body` cache. Updating only City2.body could leave a pre-read Kerbin cache behind and make Bound fail. Prepare now records and assigns this cache as part of the same transaction, and restores it on activation failure. Host regressions cover pre-warmed Kerbin and rollback while preserving the original prefab's body.

## Native sequencing and references

- The ready exact-name runtime Mars child enters the native existing-City2 path. LaunchSite.Setup resolves the runtime PQS, main transform and MobileLaunchPad/SpawnPoint; it sets isSetup=true before returning success, so AfterSiteSetup's strict Bound check runs at the correct time.
- Every successfully registered site, including existing-City2, enters native spheresToSetup. The coroutine assigns City2.launchSite, instantiates additional scenery, resets PositionMobileLaunchPad and assigns its launchSite, moves the origin to the facility and invokes main Orientate. The patch does not replace the mobile-pad support or native launch-spawn logic.
- City2.Reset only clears orientation/visibility completion flags and resets up to +Y. It does not erase target coordinates or sphere/body. Main clones are configured below inactive staging before activation. Runtime Mars sphere, City2 private body, LaunchSite cached body, main launchSite and DayNightGameObjectSwitch coordinates/body are all assigned coherently.
- The native additional-prefab helper can retrieve each dressing through AssetBase fallback; the four main pad prefabs cannot be retrieved this way. Keeping the helper for dressings and the exact serialized/retained City2 source for main pads matches local assets. The dressing's serialized empty launch record is cleared so scenery cannot update spawn data.
- All four are stock VAB rocket launchpads with native stock menu handling and no DLC requirement. Only the four exact opt-in definitions lose requiresPOIVisit after successful binding. No global DLC, difficulty, POI-save or editor-facility unlock is patched.

## Geometry and rollback

The current Foundation Column/Corner MeshCollider whitelist covers **all 22 independent buildings and 414 support colliders** in the four actual dressing prefabs. Huts and towers have 9 of each mesh; tanks have 12 of each. Nested Hut offsets, foundation groups and local TRS are included. Flare, roof and platform bounds are excluded.

Whole building roots move together, using each support's transformed bottom point. The smallest terrainRadius-minus-footRadius adjustment, followed by 0.35 m burial, ensures the shorter/highest support ends also meet the terrain. Sampling uses internal GetSurfaceHeight(Vector3d, true), matching native City2 and including FlattenArea outside active quads. The inspected dressing roots have unit scale; the code transforms the movement direction back through the parent to retain local scaling correctly. Repeat positioning always starts from original building positions, avoiding cumulative shifts.

Preparation validates the source and dressing before committing the stock record. Activation failure restores pqsName, pqsCity2, cached body and discovery state, removes ownership and destroys the failed clone. Repeat setup reuses only owned roots; foreign/ambiguous records or root instances are left untouched. Unsupported dressing geometry is hidden without disabling its independent main pad. Terrain samples for a whole dressing are validated before any building transform is changed.

## Scope and remaining verification

This is source, IL, metadata and asset-geometry review, not an in-game proof of Harmony detours, Unity colliders or launch clearance. The final integration check is a complete KSP restart, four visible/selectable VAB locations, one launch at each, and inspection of each mobile pad and building feet. Include scene return/save reload and the high-latitude Glacier plateau. Windows uses the managed API but no Windows execution was performed.

If terrain sampling is unavailable, the patch logs a warning and leaves building positions unmodified until a later orientation/editor retry; it does not fabricate ground elevations. A persistent `[ASS_BodyFix] Mars stock sites: foundation placement` warning therefore requires investigation before claiming all surrounding buildings are validated.

The intended static terrain integration remains a native Mars FlattenArea with final-height order 999994, 400 m flat core and 800 m blend at the user-specified Glacier coordinate, using the audited Position parser. Its concrete configuration and chosen non-Glacier locations are parent-owned integration artifacts, outside this source-review verdict.

Detailed evidence: `review-evidence.md`, `stock-audit.md/json`, `building-foundations.json`, `flatten-area-audit.md`, `setup-system.il.txt` and the exact IL files listed therein.
