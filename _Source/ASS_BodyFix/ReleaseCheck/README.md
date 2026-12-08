# ASS_BodyFix 1.4.0 assembly regression audit

This standalone .NET 8 metadata reader audits the compiled .NET Framework game
plugin without executing game or Unity code. It does not depend on NuGet packages.

```sh
dotnet run --project ReleaseCheck/ReleaseCheck.csproj -- OLD_DLL NEW_DLL REPORT_DIRECTORY EXPECTED_NEW_SHA256 KSP_MANAGED_SYSTEM_DLL
```

The optional final hash argument pins the reviewed binary. The report compares
every original method against the new assembly, normalizing metadata tokens to
fully qualified nested type names, member signatures and generic instantiations.
It includes every IL instruction, numeric/string literal, branch and switch
destination, local-variable type, exception region, MaxStack and InitLocals flag.
This avoids confusing similarly named nested `Binding` types in independent
modules and avoids reporting harmless metadata table reordering as code changes.

The metadata checks also require the assembly identity, AnyCPU/ILOnly flags,
.NET Framework 4.7.2 target and existing addon startup attributes to remain
compatible. All old references must remain; the one added reference is
`System, Version=4.0.0.0` for `SortedSet<double>`, verified against the installed
game's `System.dll`. This is a game-supplied framework reference, not a new
third-party dependency. Version/file version must become 1.4.0.0, and the only
additional KSPAddon must be the persistent MainMenu visual-lighting loader.

Outputs:

- `assembly-regression.json`: checks, exact input hashes, addon/reference metadata,
  and missing/changed/added method names.
- `before-methods.json`, `after-methods.json`: normalized method bodies for audit.

This static audit does not establish visual appearance or in-game runtime
behavior on Windows/macOS; those require restarting KSP with the installed DLL.

## Reviewed artifact

- SHA-256: `9f19d8b49f8caf9c7568e0496e345cebd9a431282e2f6a56f4e44e13f7900d98`.
- All 16 checks passed.
- All 144 original methods are unchanged; 32 methods were added only under the
  new visual-lighting/math types (176 total).
- The old seven addon attributes remain byte-identical; the new eighth addon
  is `StellarVisualLightingLoader`, MainMenu startup, persistent once.
- The only additional reference is the already game-supplied System 4.0.0.0
  framework assembly. No hard Kopernicus, MFI, .NET 8 or new third-party runtime
  dependency was introduced.
