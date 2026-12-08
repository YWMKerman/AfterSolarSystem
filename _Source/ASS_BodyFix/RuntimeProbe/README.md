# Installed API metadata probe

This developer probe loads managed metadata and invokes only the production reflection `Binding` constructor. It does not call Unity native methods, instantiate scene objects, install Harmony patches, or mutate game files. It also scans external member references to `LightShifter.au` and `SunFlare.AU`.

On the current macOS installation:

```sh
dotnet run --project RuntimeProbe -- \
  '/path/to/Kerbal Space Program' \
  runtime-api-bindings.json \
  '/path/to/built/ASS_BodyFix.dll' \
  '/path/to/Kerbal Space Program/GameData/Kopernicus/Plugins/Kopernicus.dll'
```

Run a separate process with the fourth argument changed to `Kopernicus.zRetooled.dll` to verify that binary as well. Both installed filenames declare the same assembly identity (`Kopernicus`); they cannot be loaded independently into the same default load context just by their filenames.

The current probe resolves the game's managed dependencies from the macOS `KSP.app/Contents/Resources/Data/Managed` layout and recursively scans GameData. The production plugin itself is AnyCPU and has no macOS-specific binding path.

The two final reports each pass 41 checks, including direct construction of the new production `StellarVisualLighting.Binding`. Their parser-attribute metadata confirms that the IVA color configuration key is **`IVASunColor`**, while its runtime shifter field is **`ivaSunColor`**. A metadata scan cannot rule out other consumers using native code or dynamic reflection, so the implementation preserves the existing `au` value.
