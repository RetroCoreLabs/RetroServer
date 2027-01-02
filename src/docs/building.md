# Building RetroServer

From the source code to the two programs, the tests, and how this documentation is made. Back to the [front page](https://github.com/RetroCoreLabs/RetroServer#readme).

The protocol and storage work lives in [RetroIO](https://github.com/RetroCoreLabs/RetroIO) and is consumed here as
NuGet packages. This repository is the **hosting** and the **administration**.

## Prerequisites

| # | Requirement | Needed for | How to check |
|---|---|---|---|
| P1 | .NET SDK as pinned in `src/global.json` | Everything | `dotnet --info` |
| P2 | PowerShell 7+ | `build.ps1` | `$PSVersionTable.PSVersion` |
| P3 | **RetroIO and RetroFrame packed to the local feed** (`localfeed`, the folder beside the repositories; `src/nuget.config` names it). Each has `src/eng/publish-local.ps1 -Feed <folder>` | Restore | `dir ..\localfeed` |
| P4 | `.\src\build.ps1` run | Testing the published exes | `dir src\publish\win-x64\*.exe` |
| P5 | Free ports for each protocol you switch on: TNFS 16384, Econet UDP 32768, DriveWire TCP 65504, XMSG hub TCP 5010 (TLS 5012), XMSG node TCP 5011, dial-up TCP 6400 | Serving | `netstat -ano \| findstr 16384` |
| P6 | A free HTTP port for the management API | `RetroAdmin`, Swagger | Default URLs are printed at start-up |
| P7 | Something to serve | Anything useful | A directory, or a disk image |
| P8 | A Windows desktop session | `RetroAdmin` only | It is an Avalonia app |
| P9 | **A real 8-bit machine or an emulator** | An end-to-end test | FujiNet, a BBC Micro, or BeebEm |

In an empty folder, from nothing to the two programs:

```powershell
git clone https://github.com/RetroCoreLabs/RetroIO
git clone https://github.com/RetroCoreLabs/RetroFrame
git clone https://github.com/RetroCoreLabs/RetroServer
pwsh -File RetroIO\src\eng\publish-local.ps1
pwsh -File RetroFrame\src\eng\publish-local.ps1
pwsh -File RetroServer\src\build.ps1
```

After that, in this repository:

```powershell
# from the repository root
.\src\build.ps1                          # build, test, publish both apps
src\publish\win-x64\RetroServer.exe      # run the server
```

Until the RetroIO and RetroFrame packages are on nuget.org they come from the local feed. CI builds that feed
itself from the two public repositories (see **CI** below).

- **The solution builds in Release with no errors** (warnings count as errors).
- **CI:** the build workflow runs `python src/eng/check-docs.py`, packs RetroIO and RetroFrame from their own
  public repositories into a local package folder, and then runs `./build.ps1`, the same script a developer and
  the release job run.
- **Docker:** a Linux image, built and started by the CI build: [DOCKER.md](DOCKER.md).

## Tests

| Project | Covers |
|---|---|
| `src/tests/RetroAdmin.Desktop.Tests` | The admin app: sign-in and server connection, the server start/stop controllers, settings pages (every server setting must have a page field), firewall and limits, DriveWire drive list, telemetry and XMSG hub rows, build identity |

Run them with `dotnet test RetroServer.slnx -c Release -nodeReuse:false`, from `src/`.

The protocols and the storage are tested in RetroIO. A protocol bug found here should become a test **there** —
this repository hosts and administers; it does not implement.

- **The protocols are tested in RetroIO, not here.** This repository hosts and administers;
  one test project covers the admin app.

### What cannot be tested here

**A BBC user's whole session over Econet** needs a BBC Micro, a Master, or BeebEm.
[RetroCommander](https://github.com/RetroCoreLabs/RetroCommander) is an Econet client and has been used against RetroIO's Econet server, but it does not type
`*I AM` and `*CAT`.

TNFS has no such gap: [`tnfs-stress`](https://github.com/RetroCoreLabs/RetroIO/blob/main/src/tools/RetroIO.Tools.TnfsStress/README.md) loads it hard, and
`RetroCommander` is a TNFS client.

## Conventions

- `python src/eng/check-docs.py` checks every link and diagram here.
- **The documentation site** (<https://retrocorelabs.github.io/RetroServer/>, built by
  `.github/workflows/docs.yml`) is these Markdown files, placed by `src/eng/gen_docs_site.py`. A new `.md` file must
  be added to the page list or the excluded list in that script, or `python src/eng/gen_docs_site.py --check`
  fails. Build it with `python src/eng/gen_docs_site.py` and then
  `mkdocs build --strict -f src/docs-site/build-site/mkdocs.yml -d <a folder outside the checkout>`.
