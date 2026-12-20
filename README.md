# RetroServer

**A server for retro machines.** Two applications: a service that serves **TNFS**, **Econet/AUN** and **DriveWire**
from any storage RetroIO can mount, runs an **XMSG Ethernet hub** and is an **XMSG node** on a Norsk Data network,
and offers **dial-up** internet to machines that call in with a modem; and a desktop app to administer it.

[![build](https://github.com/RetroCoreLabs/RetroServer/actions/workflows/build.yml/badge.svg)](https://github.com/RetroCoreLabs/RetroServer/actions/workflows/build.yml)
[![release](https://img.shields.io/github/v/release/RetroCoreLabs/RetroServer)](https://github.com/RetroCoreLabs/RetroServer/releases)
[![licence](https://img.shields.io/github/license/RetroCoreLabs/RetroServer)](LICENSE)
[![downloads](https://img.shields.io/github/downloads/RetroCoreLabs/RetroServer/total)](https://github.com/RetroCoreLabs/RetroServer/releases)
[Applications](#the-two-applications) · [What it does](#what-it-does) · [Prerequisites](#prerequisites) · [How it fits together](#how-it-fits-together) · [About TNFS and Econet](#about-tnfs-and-econet)

<!-- A 5-15 second recording: RetroServer starting, a real machine mounting a share, and
     RetroAdmin showing the session. Under 10 MB. Uncomment when the capture exists.
![RetroServer starting, a retro machine mounting a share over TNFS, and RetroAdmin showing the live session.](docs/images/readme/demo.gif)
-->
## How this code was written

Some of the code in this repository was written with the help of AI, mostly Claude (Anthropic).
Ronny Hansen directs the work, tests it against real hardware and emulators, and is responsible for
what is in the repository. We say so plainly so you know what you are using.

## Why this repo exists

An 8-bit machine with a network adapter - a FujiNet on an Atari, a Pi-based bridge on a BBC Micro - can reach files
over the network, but only in its own protocol. TNFS and Econet are what those machines speak.

RetroServer serves both from the same storage: a plain directory, a disk image, a remote share, or a mix of them at
once. The machine sees a filesystem and knows nothing about what is behind it.

The protocol and storage work lives in [RetroIO](https://github.com/RetroCoreLabs/RetroIO) and is consumed here as
NuGet packages. This repository is the **hosting** and the **administration**.

## The two applications

| Application | What it is | README |
|---|---|---|
| `RetroServer` | The server: TNFS, Econet, DriveWire, the XMSG hub and node, dial-up; a REST and SignalR management API | [README](src/RetroServer.Service/README.md) |
| `RetroAdmin` | Avalonia desktop app to watch and administer a running server | [README](src/RetroAdmin.Desktop/README.md) |

---

## What it does

### The server

| Part | What it gives a retro machine | Default port | Settings file | Off by default |
|---|---|---|---|---|
| **TNFS** | Files over the Trivial Network File System (Atari, C64, Spectrum with a FujiNet or similar) | UDP and TCP 16384 | `tnfs-config.json` | yes |
| **Econet / AUN** | A Level-3 Econet file server for BBC Micro, Master or BeebEm (`*I AM`, `*CAT`, `*LOAD`) | UDP 32768 | `econet-config.json` | yes |
| **DriveWire** | CoCo and Dragon disk images over TCP, as an emulator's Becker port connects | TCP 65504 | `drivewire-config.json` | yes |
| **XMSG hub** | A virtual Ethernet segment that Norsk Data machines join over TCP (in RetroCore: `device add ETH 0 --net=tcp:HOST:PORT`), with an optional uplink to another hub, a TLS port with a login (off by default, TCP 5012; the uplink can use TLS too) and a pcap capture of every frame. It is the same hub as the stand-alone `xmsghub` program (RetroIO's `RetroIO.Protocols.Xmsg.Hub` package), so `xmsghub` is only needed on a computer without RetroServer. The hub runs inside the RetroServer process, so a restart of RetroServer drops every machine joined to it; run `xmsghub` for a hub that stays up while RetroServer restarts | TCP 5010 (TLS 5012) | `xmsghub-config.json` | yes |
| **XMSG node** | RetroServer as one XMSG machine with its own system number: it joins the hub, takes HDLC lines over TCP from machines that dial in and dials out to others, any number at once, and passes datagrams on between them (see `src/docs/XMSG-NODE-LINKS.md`), runs the TAD terminal server, and opens a port that client and server programs connect to with a shared token, over TCP with gRPC and protobuf, from any language; HDLC lines and the program port can run inside TLS, with a login for other computers (for example `xmsg-echo` in RetroIO; see `src/docs/XMSG-PLUGIN-SERVERS.md`) | TCP 5011 for programs | `xmsgnode-config.json` | yes |
| **Dial-up ISP** | A machine dials in with its modem (`ATDT host:port`), logs in with a RetroServer user that has the dial-up right, and gets SLIP onto one subnet with NAT to the internet; `.2` on the subnet reaches this computer | TCP 6400 | `dialup-config.json` | yes |
| **Management API** | REST and SignalR for RetroAdmin and anything else that speaks HTTP; Swagger page at `/swagger` | HTTP 5000, HTTPS 5001 | `appsettings.json` | no |

- **One storage, every protocol.** A plain directory, a disk image, a remote share or Azure Blob Storage, or a mix
  of them, mounted as volumes (Econet discs are listed in `econet-config.json` `Discs[]`).
- **One identity.** Every protocol and the management API log in against RetroIDP users and groups.
- **Firewall and limits.** A firewall with allow and block lists and network (CIDR) rules runs before
  authentication, so a refused host never presents credentials. Limits cap TCP connections, sessions in total,
  sessions per address and idle time; an audit log records security events.
- **Three ways to run it:** a console app, a **Windows service** (`RetroServer --install` and `--uninstall`,
  from an elevated prompt; the same exe, no banners as a service), or a **Linux Docker container**
  ([docs/DOCKER.md](src/docs/DOCKER.md)).
- **Statistics and logs** look the same for every part (named, labelled metrics with the log beside them) and can
  be sent to an OpenTelemetry collector ([docs/TELEMETRY.md](src/docs/TELEMETRY.md)).
- **Build identity.** `--version`, `--help`, the start-up log and the banner show the version, git commit, branch,
  uncommitted changes and build date. `GET /version` and `GET /health` answer without a login.

### RetroAdmin

A desktop window that signs in to a server (local or on another machine) over HTTP and SignalR, shows live data as
it happens, and edits the settings. Pages:

| Group | Pages |
|---|---|
| Watch | Dashboard, TNFS Monitor (graphs over 12 hours, a week, a month), Econet Monitor, XMSG Hub (frames), Telemetry, Logs (live, filtered) |
| Serve | Volumes, Who Sees What (home, public and other folders per storage), Files and Rights (owner, friends and everybody else, R W A C D and the lock, on any file or folder), Norsk Data Disk Packs (folders, disk images and floppies from the Norsk Data archive), Mounted Volumes, Users & Groups. See [docs/STORAGE.md](src/docs/STORAGE.md) |
| Settings | Settings (TNFS and Econet), DriveWire, XMSG Node (including where disk images are unpacked), Limits and Audit, Firewall, Start-up File (log levels, file storage) |
| Control | Start and stop the server from the window |

### Command line

`RetroServer --help` lists every setting the server reads. Any `Protocol:Key` can be given for one run, for
example `--Tnfs:Enabled=true --Tnfs:RootDirectory=D:\disks`, or as an environment variable
(`Telemetry__OtlpEndpoint=...`). `RETROFS_DATA_PATH` moves the data folder that holds the settings files, the
identity store and the logs.

TNFS runs over UDP and TCP, each switched on its own and each listening on the addresses given
(`tnfs-config.json`: `EnableUdp`, `EnableTcp`, `UdpBindAddresses`, `TcpBindAddresses`; default both on, on
`0.0.0.0`). For one run: `--Tnfs:EnableTcp=false`, or `--Tnfs:UdpBindAddresses=127.0.0.1` to keep it to this
machine; several addresses are comma separated, and an address that cannot be read stops the start. Over TCP
each message goes as its bare bytes, with no length in front, the same as tnfsd and FujiNet.

### Planned

Not built or not proven yet, so not claimed as working:

- **The COSMOS file server** (`*FA-SERVER`, switched on with `XmsgNode:FileServerEnabled`): the settings exist, but
  it has not been checked live against a SINTRAN machine, and the folder-per-user rule and the password check
  are not done.
- A login console with `connect-to` a SINTRAN machine, X.25 routing and XOT.
- PPP for dial-up, traffic out to the internet through the dial-up NAT (not tested), and a bridge from dial-up
  to the real LAN.

See the plans linked under Status.

---

## Status

No tagged release yet, so the release and download badges above are empty until the first
`v*` tag is pushed. Both applications build and run.

- **The solution builds in Release with no errors** (warnings count as errors).
- **The protocols are tested in RetroIO, not here.** This repository hosts and administers;
  one test project covers the admin app. See [Tests](#tests) for the last count.
- **Every protocol starts off.** Each one is switched on in its settings file or for one run with
  `--<Protocol>:Enabled=true`; an install from before 2026-11-23 keeps what it had. `RetroServer --help` lists
  every setting.
- **CI:** the build workflow runs `python src/eng/check-docs.py`, packs RetroIO and RetroFrame from their own
  public repositories into a local package folder, and then runs `./build.ps1`, the same script a developer and
  the release job run.
- **Docker:** a Linux image, built and started by the CI build: [docs/DOCKER.md](src/docs/DOCKER.md).
- **Plans:** [XMSG and X.25](src/docs/PLAN-XMSG-X25.md), [dial-up](src/docs/PLAN-DIALUP-ISP.md),
  [XMSG plug-in servers](src/docs/XMSG-PLUGIN-SERVERS.md).
- **Not yet measured:** throughput to a real 8-bit client. No number is claimed here.

---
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

```powershell
# from the repository root
.\src\build.ps1                          # build, test, publish both apps
src\publish\win-x64\RetroServer.exe      # run the server
```

Until the RetroIO and RetroFrame packages are on nuget.org they come from the local feed. CI builds that feed
itself from the two public repositories (see Status).

---

## How it fits together

```mermaid
flowchart LR
    subgraph CLIENTS["Retro machines"]
        ATARI["An Atari / C64 / Spectrum<br/>with a network adapter"]
        BBC["A BBC Micro or Master,<br/>or BeebEm"]
        COCO["A CoCo or Dragon,<br/>or an emulator"]
        ND["Norsk Data machines<br/>and emulators"]
        MODEM["A machine with<br/>a modem"]
    end

    subgraph SERVER["RetroServer"]
        TNFS["TNFS server<br/>UDP 16384"]
        ECO["Econet file server<br/>AUN over UDP"]
        DW["DriveWire server<br/>TCP 65504"]
        HUB["XMSG hub and node<br/>TCP 5010 and 5011"]
        DIAL["Dial-up ISP<br/>TCP 6400"]
        API["Management API<br/>REST + SignalR"]
    end

    VFS["RetroVFS<br/>one namespace"]
    DIR["A directory"]
    IMG["A disk image"]
    REMOTE["A remote share"]

    ADMIN["RetroAdmin<br/>desktop administration"]

    ATARI -->|"TNFS"| TNFS
    BBC -->|"Econet / AUN"| ECO
    COCO -->|"DriveWire"| DW
    ND -->|"XMSG over Ethernet"| HUB
    MODEM -->|"ATDT, then SLIP"| DIAL
    TNFS --> VFS
    ECO --> VFS
    DW --> IMG
    VFS --> DIR
    VFS --> IMG
    VFS --> REMOTE
    ADMIN -->|"HTTP + SignalR"| API

    classDef ext   fill:#E91E63,stroke:#AD1457,stroke-width:2px,color:#fff
    classDef core  fill:#009688,stroke:#00695C,stroke-width:2px,color:#fff
    classDef media fill:#9C27B0,stroke:#7B1FA2,stroke-width:2px,color:#fff
    classDef app   fill:#2196F3,stroke:#1565C0,stroke-width:2px,color:#fff

    class ATARI,BBC,COCO,ND,MODEM ext
    class TNFS,ECO,DW,HUB,DIAL,API core
    class VFS core
    class DIR,IMG,REMOTE media
    class ADMIN app
```

**One storage namespace, two file protocols.** A file added through TNFS is visible over Econet, because both are
views of the same mounted volumes. DriveWire serves disk images from its own
drive list, and the XMSG parts and dial-up carry network traffic rather than files.

---

## Identity is shared

Both protocols authenticate against **RetroIDP** — the same users, groups and passwords. Econet's `*I AM` resolves
to a `RetroUser` (case-insensitively); a TNFS mount authenticates the same way; the management API issues bearer
tokens for the same accounts.

```mermaid
flowchart LR
    IAM["Econet *I AM"]
    MOUNT["TNFS MOUNT"]
    LOGIN["Management API login"]
    IDP["RetroIDP<br/>GUID-based users and groups"]
    OWN["File ownership,<br/>quotas, permissions"]

    IAM --> IDP
    MOUNT --> IDP
    LOGIN --> IDP
    IDP --> OWN

    classDef ext  fill:#E91E63,stroke:#AD1457,stroke-width:2px,color:#fff
    classDef app  fill:#2196F3,stroke:#1565C0,stroke-width:2px,color:#fff
    classDef core fill:#009688,stroke:#00695C,stroke-width:2px,color:#fff
    classDef ok   fill:#4CAF50,stroke:#2E7D32,stroke-width:2px,color:#fff

    class IAM,MOUNT ext
    class LOGIN app
    class IDP core
    class OWN ok
```

The GUID is what makes that safe: rename a user, or reach them through a different protocol's spelling of the name,
and the ownership does not move. See
`RetroIO.Identity` (`RetroIO/src/RetroIO.Identity/README.md`).

---

## What cannot be tested here

**Nothing in this family speaks AUN as a client of a full Econet session.** We serve Econet and can watch it, but
testing it end to end needs a BBC Micro, a Master, or BeebEm. That is recorded the same way in the manual test
documents, and a section that cannot be run must be marked **SKIPPED**, never passed.

TNFS has no such gap: `tnfs-stress` (`RetroIO/src/tools/RetroIO.Tools.TnfsStress/README.md`) loads it hard, and
`RetroCommander` is a TNFS client.

---

## Tests

| Project | Covers |
|---|---|
| `src/tests/RetroAdmin.Desktop.Tests` | The admin app: sign-in and server connection, the server start/stop controllers, settings pages (every server setting must have a page field), firewall and limits, DriveWire drive list, telemetry and XMSG hub rows, build identity |

Last run: 139 tests, 139 passed, 0 failed, 0 skipped, 13 December 2026
(`dotnet test RetroServer.slnx -c Release -nodeReuse:false`, run from `src/`).

The protocols and the storage are tested in RetroIO. A protocol bug found here should become a test **there** —
this repository hosts and administers; it does not implement.

Manual test procedures are kept outside this repository, in the workspace's migration notes (a local folder that
is not published), as `Manual tests - RetroServer.md`.

## About TNFS and Econet

**TNFS** - the Trivial Network File System - is how a 1980s 8-bit machine reaches files over
a modern IP network. It is deliberately simple, runs over UDP, and is what a FujiNet cartridge
in an Atari, or a similar adapter in a Commodore or a Spectrum, speaks when it mounts a remote
disk.

**Econet** is Acorn's network from 1981, used to connect BBC Micros in British schools - one
of the first local networks most people in the UK ever touched. **AUN** (Acorn Universal
Networking) carries Econet over UDP/IP, so a real BBC Micro with a bridge, or an emulator, can
reach a modern server. A Level-3 Econet file server provides the `*` commands a BBC user
typed: `*I AM`, `*CAT`, `*LOAD`.

---
## Conventions

- Names follow the workspace naming standard; diagrams follow the workspace Mermaid palette. Both live one level
  up in the workspace root, **outside this repository**, so they are paths rather than links: `NAMING.md` and
  `MERMAID_COLOR_STANDARDS.md`.
- `python src/eng/check-docs.py` checks every link and diagram here.
- **The documentation site** (<https://retrocorelabs.github.io/RetroServer/>, built by
  `.github/workflows/docs.yml`) is these Markdown files, placed by `src/eng/gen_docs_site.py`. A new `.md` file must
  be added to the page list or the excluded list in that script, or `python src/eng/gen_docs_site.py --check`
  fails. Build it with `python src/eng/gen_docs_site.py` and then
  `mkdocs build --strict -f src/docs-site/build-site/mkdocs.yml -d <a folder outside the checkout>`.
- The org is **RetroCoreLabs**. `HackerCorpLabs` is retired.

## Contributing

See [CONTRIBUTING.md](.github/CONTRIBUTING.md) for how to get a build running, what the code is
expected to look like, and what will get a change sent back. A security problem goes through
[SECURITY.md](.github/SECURITY.md) and never a public issue.

## Licence

MIT. See [LICENSE](LICENSE).
