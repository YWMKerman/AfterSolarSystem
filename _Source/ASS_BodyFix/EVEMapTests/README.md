# EVE map-parting compatibility tests

Run `dotnet run --project EVEMapTests/EVEMapTests.csproj -- /path/to/report.json` from the source project directory.

The project directly compiles `Source/EVEMapCloudFix.cs`, without copying its implementation. It provides narrow host stand-ins for KSP, Unity and Harmony. Its EVE helper fixture follows the inspected installed binary: write `mapViewParting`, and write the mouse intersection only when the flag equals 1.

The 15 grouped cases cover default/disabled/malformed settings, optional EVE availability, ordinary EVE versus legacy particle clouds versus the actual raymarched engine, same-assembly ownership of the two engine markers, exact private-method binding, incompatible signatures, once-only installation, partial failure cleanup/retry, the unpatched positive control, and cloud/shadow state clearing while retaining original helper execution. They are deliberately not counts of individual assertions.

These tests do not execute native Harmony detours or render Unity scenes. They cannot prove actual clouds/auroras are visually correct; that requires restarting KSP with the compiled DLL and inspecting map and flight views.
