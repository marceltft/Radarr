# Testing the "Exclusive For Matching Tags" feature locally

This branch adds a per-indexer **Exclusive For Matching Tags** option: when an
indexer has tags and this option enabled, movies with at least one matching tag
will only ever search/grab from indexers whose tags match the movie — all
untagged indexers are excluded for those movies. Movies without a matching tag
behave exactly as before.

The steps below build and run this checkout in Docker with a throwaway config
volume. Verified on macOS (Apple Silicon) with Docker Desktop, including a
cross-built linux/amd64 image (see DEPLOY).

## 1. Build and run

```bash
git checkout fm/radarr-latest-x2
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
docker exec radarr-latest-x2-test sed -i 's|<AuthenticationMethod>None</AuthenticationMethod>|<AuthenticationMethod>External</AuthenticationMethod>|' /config/config.xml
docker restart radarr-latest-x2-test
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
docker rmi radarr-latest-x2-test  # optional: remove the image
docker image prune                # optional: drop dangling build layers
```

## Alternative: run from source (no Docker)

Requires the .NET SDK version from `global.json` (10.0.405) and Node 22 + yarn.

```bash
yarn install --frozen-lockfile && yarn build          # frontend -> _output/UI
dotnet build src/Radarr.sln                           # backend  -> _output/net10.0
mkdir -p /tmp/radarr-test-data
_output/net10.0/Radarr -nobrowser -data=/tmp/radarr-test-data
```

Open http://localhost:7878 (default port). Cleanup: Ctrl-C and
`rm -rf /tmp/radarr-test-data`.

## DEPLOY: build a Synology-ready image from this branch

These are the exact commands used to produce the `docker save` tarball of this
branch that can be loaded on a Synology NAS (DSM 7 / Container Manager or the
`docker` CLI over SSH). Nothing is pushed to any registry. The image layout
matches the official Radarr / linuxserver images where it matters: web UI on
**port 7878**, all app state (database, settings) under **/config**, so an
existing config folder from an official/linuxserver container can be reused
as-is.

Run from the repo root on a machine with Docker (Docker Desktop's buildx is
fine; the amd64 leg is cross-built through QEMU, so expect the first build to
take a while):

```bash
docker buildx build --platform linux/amd64 --output type=docker,dest=radarr-amd64.tar .
docker buildx build --platform linux/arm64 --output type=docker,dest=radarr-arm64.tar .
python3 make-legacy-tar.py radarr-latest-x2-docker.tar \
  radarr-latest-x2:amd64 radarr-amd64.tar \
  radarr-latest-x2:arm64 radarr-arm64.tar
```

Why the last step: Synology's Container Manager runs Docker Engine **20.10**,
whose `docker load` only accepts the classic (legacy) `docker save` tar format.
Modern Docker Desktop (containerd image store) and buildx's `type=docker`
exporter emit OCI-layout tars instead, which 20.10 cannot load.
`make-legacy-tar.py` converts the per-arch export tars into one legacy-format
tar (uncompressed `layer.tar` dirs + `manifest.json`, with every layer digest
verified against the image config's `rootfs.diff_ids`). The resulting tarball
was verified to load and run on Docker Engine 20.10.24 and also loads fine on
current Docker. If your docker daemon still uses the classic image store
(`docker info` shows no containerd snapshotter), a plain
`docker save radarr-latest-x2:amd64 radarr-latest-x2:arm64 -o file.tar`
produces the same legacy format directly and you can skip the script.

Copy `radarr-latest-x2-docker.tar` to the NAS (e.g. via SMB/SCP into
`/volume1/docker/`), then on the NAS:

```bash
docker load -i /volume1/docker/radarr-latest-x2-docker.tar
docker run -d \
  --name radarr \
  --restart unless-stopped \
  -p 7878:7878 \
  -v /volume1/docker/radarr:/config \
  -v /volume1/media:/media \
  -v /volume1/media/downloads:/downloads \
  radarr-latest-x2:amd64
```

- Use `radarr-latest-x2:amd64` on Intel-based Synology models, or
  `radarr-latest-x2:arm64` on ARM models.
- Mount the same host folders at the **same container paths** your current
  Radarr container uses (commonly `/tv` + `/downloads` for the linuxserver
  image — adjust the `-v` lines accordingly). Path settings live in the
  config database, so identical mount points keep them valid.
- Point `/config` at your existing config folder (e.g. `/volume1/docker/radarr`)
  to migrate an existing install: on first start the database is migrated to
  the new schema and the `ExclusiveForTags` column is added by migration 244.
  The container runs as root, so it can read/write a config folder previously
  owned by a PUID/PGID user. **Back up the config folder first.**
- To roll back, stop/remove this container and start the official image with
  the same `-v /config` and port arguments; the config folder stays usable.
- UI: `http://<nas-ip>:7878` — identical to any Radarr install.

In DSM's Container Manager GUI the same steps are: copy the tarball over,
Project/Container → Import → pick the loaded image `radarr-latest-x2` (tag
`amd64`), port 7878, and add the same folder mounts for `/config`, `/media`,
`/downloads`.
