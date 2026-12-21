# Project agent memory

This file is the project's committed home for project-intrinsic agent knowledge: build, test, release, architecture, and sharp-edge notes that should travel with the code.

- Add durable project-specific notes here as they are discovered through real work.

## Build & test (backend)

- Requires the .NET SDK version pinned in `global.json` (currently 10.0.405).
- Always build via the solution: `dotnet build src/Radarr.sln`. Building an
  individual `.csproj` fails with hundreds of SA1200 StyleCop errors because
  `src/Directory.Build.props` references `$(SolutionDir)stylecop.json`, and
  `$(SolutionDir)` is only defined for solution builds.
- For the same reason, run tests against already-built binaries:
  `dotnet test src/NzbDrone.Core.Test/Radarr.Core.Test.csproj --no-build --filter "FullyQualifiedName~<FixtureName>"`.
  Test assemblies land in `_tests/net10.0/`.

## Build & lint (frontend)

- `yarn install --frozen-lockfile`, then `yarn lint` (eslint) and `yarn build`
  (webpack). The webpack build transpiles TS via babel and does NOT typecheck;
  bare `tsc --noEmit -p frontend` currently reports ~228 pre-existing errors
  (lib/WeakMap declaration conflicts etc.), so compare error counts against a
  clean tree instead of expecting zero.

## Indexer tag filtering (sharp edges)

- Indexer-vs-movie tag restriction lives in two places that must stay in sync:
  `ReleaseSearchService.Dispatch` (automatic + interactive search) and
  `DecisionEngine/Specifications/RssSync/IndexerTagSpecification` (RSS sync and
  decision-engine backstop).
- `IndexerDefinition.ExclusiveForTags` (fork feature, migration 244, renumbered
  from 243 after upstream took 243 for mediainfo_multiple_streams): when an
  enabled indexer has tags and this flag, movies matching one of its tags may
  only use tag-matching indexers; untagged indexers are excluded for them.
