# Desert launch-site simulations

The project compiles the production `../Source/DesertLaunchSitesFix.cs` directly with host doubles, following the existing AirfieldTests pattern. It uses .NET 8 without test-framework packages.

Run from the workspace root:

```sh
dotnet run --project work/ass-bodyfix-airfield-20261206/DesertTests -- outputs/ass-bodyfix-1.2.0-20261206/desert-registration-tests.json
```

The 36 scenarios cover:

- Installation before native stock-site loading; prefix/postfix placement, idempotence, missing hooks and partial-install rollback.
- Missing DLC, unsupported or absent home body, invariant-culture parsing, disabled/duplicate/malformed configuration, and restoring pending original PQS names.
- Native bundle/prefab/additional-prefab identity, duplicate stock definitions, foreign City/PQS/parent scope and setup-array validation.
- Airport, launch pad and FlattenArea coordinates, native metre-scale separation and true headings, custom coordinates crossing the dateline, native model scale/snap offsets and platform properties.
- Missing terrain foundation blocking native setup, successful retry, and repeat setup without positional drift or duplicate models.
- GroundObjects relocation and duplicate-root rejection; day/night-switch body/location rebinding and cache reset.
- SPH versus VAB filtering, sandbox/career/science availability, mission and mission-builder exclusion, list-name deduplication and preservation of DLC ownership/POI fields.
- Native positioning completion, live spawn coordinate readiness and refresh, stale body references, nonfinite coordinates, sampling exceptions, and malformed spawn metadata.

The JSON report records the test names, pass count and SHA-256 of the production source used. The source link is mandatory: these tests fail to build if it is missing.

Host doubles reproduce the inspected relevant KSP API, object hierarchy and cache/list behavior. They do not emulate Unity prefab instantiation, terrain generation, native Harmony detours, scene lifetimes, native `PositioningCompleted` transitions, flight collision or actual vessel spawning. They cannot establish that a plane or rocket has launched successfully in KSP; that remains an in-game check. Numerical relocation assertions use independently audited native geometry and great-circle distances rather than duplicating the production relocation formula.
