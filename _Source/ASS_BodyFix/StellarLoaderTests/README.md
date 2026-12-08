# Loader transaction tests

Run `dotnet run --project StellarLoaderTests/StellarLoaderTests.csproj` from the source root.

Compiles the production StellarRadiationLoader with host stand-ins to verify configuration disable/error, partial-install rollback, isolation of other feature hooks, retry after failure and successful installation idempotency. This is not an actual Harmony detour or KSP runtime test.
