# Testing the "Exclusive For Matching Tags" feature locally

This branch adds a per-indexer **Exclusive For Matching Tags** option: when an
indexer has tags and this option enabled, movies with at least one matching tag
will only ever search/grab from indexers whose tags match the movie — all
untagged indexers are excluded for those movies. Movies without a matching tag
behave exactly as before.

The steps below build and run this checkout in Docker with a throwaway config
volume. Verified on macOS (Apple Silicon) with Docker Desktop; the image also
builds on amd64 hosts.

## 1. Build and run

```bash
git checkout fm/radarr-dualsrc-k8
docker compose up --build -d
```

The first build takes ~10–15 minutes (NuGet restore + frontend + backend
compile). Subsequent builds are cached. Then open:

    http://localhost:7878

The container stores its config/database in the named volume
`radarr-test-config` — it never touches a real Radarr install.

On first launch Radarr shows an **Authentication Required** modal. Either pick
*Forms (Login Page)* and create a throwaway login, or skip authentication
entirely for this local test instance:

```bash
docker exec radarr-dualsrc-test sed -i 's|<AuthenticationMethod>None</AuthenticationMethod>|<AuthenticationMethod>External</AuthenticationMethod>|' /config/config.xml
docker restart radarr-dualsrc-test
```

## 2. Where the setting is

1. **Settings → Indexers** → add an indexer (or edit an existing one).
2. In the indexer modal, below **Tags**, there is a new checkbox:
   **Exclusive For Matching Tags** — "Movies with at least one matching tag
   will only use indexers whose tags match the movie; all other indexers are
   excluded for those movies."

## 3. Seeing the filtering work

Setup (mirrors the dual-audio use case):

1. Create a tag, e.g. `dual-audio` (Settings → Tags, or just type it on the
   indexer below).
2. On your dual-audio indexer: add the `dual-audio` tag AND tick
   **Exclusive For Matching Tags**. Leave your other indexers untagged.
3. On a test movie (Movie → Edit), add the `dual-audio` tag.

Observe:

- **Interactive search** (movie page → magnifying glass → Interactive Search):
  only results from the tagged indexer appear; untagged indexers are not
  queried at all. The log (System → Logs) shows
  `Searching indexers for ... 1 active indexers`.
- **Automatic search**: same filtering — trigger with the movie's Search
  button.
- **RSS sync**: releases for that movie coming from any other indexer are
  rejected with "Movie is restricted to indexers with matching tags by an
  exclusive indexer" (visible in debug logs / release rejection reasons).
- A movie **without** the tag still searches all indexers as before, and
  unticking the checkbox restores today's behavior everywhere.

## 4. Cleanup

```bash
docker compose down -v            # stop and delete the throwaway config volume
docker rmi radarr-dualsrc-test    # optional: remove the image
docker image prune                # optional: drop dangling build layers
```

## Alternative: run from source (no Docker)

Requires the .NET SDK version from `global.json` (8.0.421) and Node 22 + yarn.

```bash
yarn install --frozen-lockfile && yarn build          # frontend -> _output/UI
dotnet build src/Radarr.sln                           # backend  -> _output/net8.0
mkdir -p /tmp/radarr-test-data
_output/net8.0/Radarr -nobrowser -data=/tmp/radarr-test-data
```

Open http://localhost:7878 (default port). Cleanup: Ctrl-C and
`rm -rf /tmp/radarr-test-data`.
