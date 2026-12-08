# Stock launch-site restoration checks

`StockTests.csproj` compiles the exact production `../Source/StockLaunchSitesFix.cs` against narrow host contract doubles. It requires the .NET 8 SDK and no external packages.

Run:

```sh
dotnet run --project StockTests.csproj
```

The checked implementation restores only the four explicitly configured stock VAB launch sites on the Mars homeworld. It clones installed native assets, keeps native launch-site/spawn/mobile-pad setup, and changes discovery requirements only after successful binding. It neither distributes stock game assets nor changes global DLC, discovery, or game-difficulty options.

The configuration is read during the game's initial planetary-system setup. Restart KSP after changing it. Removing or disabling the node prevents restoration on the next startup; live removal/reconfiguration of already registered facilities is not implemented.

The 18 groups in `results.json` cover configuration guards and ranges, locale-independent parsing, native-source immutability, four-site binding, pre-read native body-cache rebinding, missing assets/duplicate records, retained Kopernicus stock-system fallback, clone-activation rollback, duplicate-dressing prevention, foundation support placement, deferred retry after unavailable terrain, and true-heading conversion. The first-positioning test drives the native main-pad `Orientate` contract and verifies that it triggers exactly one owned dressing `OnSetup`/`OnPostSetup` sequence without `PQS.StartSphere`. `ResetModList` alone only calls `OnSetup`, so it is not used as evidence of initial scenery positioning. The foundation test includes an authored nested offset, uneven support legs, and an oversized flare mesh that must be excluded. It verifies that the same internal `GetSurfaceHeight(Vector3d, true)` contract used by native City2 is selected so FlattenArea participates even outside an active quad.

The production source also compiles against the user's actual KSP 1.12, Unity and Harmony assemblies with warnings treated as errors. Reflection bindings for `LaunchSite.body`, `PQSCity2.body`, `PQSCity2.Reset`, `PQS.GetSurfaceHeight(Vector3d, bool)` and the static `Kopernicus.Injector.StockSystemPrefab` property were checked against local IL/API metadata. Native model geometry and foundation mesh names were independently read from local Unity assets (`stock-audit.md`, `building-foundations.json`).

The 1.5.1 regression adds the actual native `Orientate -> LaunchSite.SetSpawnPointsLatLonAlt` contract before the postfix. With the repair disabled, a reconstructed nonnull scenery record with a null spawn array throws; with the owned-scenery prefix enabled, repeated `OnPostSetup` scene cycles succeed while all real pad spawn points remain intact. An unowned malformed record still throws instead of being silently suppressed. The log did not identify the original failing City2, so this regression proves the repaired invariant and failure path, not the runtime writer that created the malformed record.

These checks do not execute Unity physics, real Harmony detours, PQS rendering, or the actual editor launch menu. After a full game restart, the final validation is to select and launch from all four VAB sites and inspect support legs/buildings, especially the specified high-latitude Glacier Lake site. Windows uses the same managed API; an actual Windows run was not performed.
