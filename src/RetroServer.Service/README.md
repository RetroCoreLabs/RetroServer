# RetroServer — the file server

## What it is

The server. It hosts a **TNFS** server, an **Econet/AUN** file server and a **DriveWire** server over shared storage,
an **XMSG hub** and **XMSG node** for Norsk Data machines, and a **dial-up** internet service; it exposes a REST and
SignalR **management API**, and runs as a console application, as a **service** on Windows, Linux and macOS, or in a **Docker** container
([docs/DOCKER.md](../docs/DOCKER.md)).

**Every protocol starts off.** Switch one on in its settings file (`"Enabled": true`) or for one run on the
command line (`--Tnfs:Enabled=true`).

## Why you need it

It is the thing that actually answers a retro machine. Everything else in this family either implements a protocol
(RetroIO) or administers a running server (RetroAdmin); this is the process that listens.

Running as a Windows service matters more than it sounds: a file server that only exists while somebody has a
console window open is not a file server. It installs, starts with the machine, and logs somewhere you can read
afterwards.

The management API is part of the server rather than a separate process for a simple reason — it needs the live
objects. Statistics, sessions and settings are read from the running protocol servers, not from a file they wrote.

## What you can use it for

- **Serving files to real hardware** over TNFS and Econet at once, from the same storage, and disk images to a
  CoCo or Dragon over DriveWire.
- **Joining Norsk Data machines**: an XMSG Ethernet hub they connect to, and an XMSG node that is itself a machine
  on that network (programs such as the chat server connect to it).
- **Dial-up internet** for a machine with a modem: a text login, then SLIP and NAT.
- Running it as a **Windows service**, installed and automatic.
- Administering it live from `RetroAdmin`, or from anything that speaks HTTP.
- Trying the API by hand through **Swagger**, whose URL is printed at start-up.
- Serving a mix of sources: a directory, a disk image, a remote share — see `econet-config.json`'s `Discs[]`.
- Reading the startup banner to confirm what actually came up, and on which URLs.

## Prerequisites

| # | Requirement | Why | How to check |
|---|---|---|---|
| P1 | .NET SDK as pinned in `src/global.json`, or the published exe | To build or run | `dotnet --info` |
| P2 | RetroIO and RetroFrame packed to the local feed | Restore | `dir ..\localfeed` |
| P3 | **UDP and TCP 16384 free** | TNFS | `netstat -ano \| findstr 16384` |
| P4 | A free port for each other protocol you switch on: Econet UDP 32768, DriveWire TCP 65504, XMSG hub TCP 5010, XMSG node TCP 5011, dial-up TCP 6400 | Those protocols | `RetroServer --help` lists them |
| P5 | Free HTTP port(s) for the API | `RetroAdmin`, Swagger | The defaults are printed at start-up |
| P6 | Something to serve | Anything useful | A directory, or `econet-config.json` `Discs[]` |
| P7 | Administrator rights | **Installing the service only** | Running in the console needs none, and nor does the service |
| P8 | `RETROFS_DATA_PATH` understood | It moves the data directory **and the image corpus** | `$env:RETROFS_DATA_PATH` |

```powershell
src\publish\win-x64\RetroServer.exe                                          # console
RetroServer.exe --Management:Urls=http://localhost:5100;https://localhost:5101
```

### Configuration

Standard .NET configuration, so every setting can come from `appsettings.json`, the environment, or the command
line. Two groups worth knowing:

| Key | What it does |
|---|---|
| `Management:Urls` | Where the management API listens. Semicolon-separated. By default `http://localhost:5000` (5050 on macOS), and `https://localhost:5001` when the computer has a certificate |
| `Management:Swagger` | `true` serves the Swagger page at `/swagger` (default `true`) |
| `Management:LogLines` | Log lines kept for RetroAdmin (default 1000) |
| `Telemetry:OtlpEndpoint` | Send statistics and logs to an OpenTelemetry collector (default off); see [docs/TELEMETRY.md](../docs/TELEMETRY.md) |
| `Tnfs:` … `Econet:` … `DriveWire:` … `XmsgHub:` … `XmsgNode:` … `DialUp:` … | Each protocol's settings, `Enabled` first |

`RetroServer --help` lists every key the server reads. A key that is not read fails silently, so check
there rather than guessing.

### Running as a service

`RetroServer --install`, from an administrator's terminal, sets the server up as a service on Windows, Linux (systemd)
and macOS (launchd); `RetroServer --uninstall` removes it. The service runs with an account of its own that has next to
no rights, never as an administrator or root. [RetroServer as a service](../docs/SERVICE.md) has the steps for each
system, and how to share a folder with it.

`ServiceInstaller` holds what is the same everywhere, and `WindowsServiceInstaller`, `LinuxServiceInstaller` and
`MacServiceInstaller` the rest. On Windows the service is named `RetroServer`, with the display name `RetroServer` (it
used to be `RetroFS Server`); running `--install` over an earlier one changes its name and its account. It **does not
print the banners** there (`WindowsServiceHelpers.IsWindowsService()`), so an empty console is not a failure.
`src/eng/test-service.ps1` installs it on the build machines and checks its rights.

## What it hosts

```mermaid
flowchart TB
    HOST["RetroServer<br/>console, or a Windows service"]
    COMP["RetroIO.Server<br/>the single composition point"]
    CFG["RetroIO.Server.Hosting<br/>reads econet-config.json,<br/>TNFS settings, bootstraps identity"]

    TNFS["TNFS server<br/>UDP and TCP 16384"]
    ECO["Econet file server<br/>AUN over UDP"]
    DW["DriveWire server<br/>TCP 65504"]
    XM["XMSG hub and node<br/>TCP 5010 and 5011"]
    DIAL["Dial-up ISP<br/>TCP 6400"]
    API["Management API<br/>REST + SignalR + Swagger"]

    IDP["RetroIDP<br/>shared identity"]
    FW["Firewall<br/>before authentication"]
    VFS["RetroVFS<br/>the mounted volumes"]

    HOST --> COMP
    COMP --> CFG
    COMP --> TNFS
    COMP --> ECO
    COMP --> DW
    COMP --> XM
    COMP --> DIAL
    COMP --> API
    TNFS --> FW --> IDP
    ECO --> FW
    TNFS --> VFS
    ECO --> VFS

    classDef app  fill:#2196F3,stroke:#1565C0,stroke-width:2px,color:#fff
    classDef core fill:#009688,stroke:#00695C,stroke-width:2px,color:#fff
    classDef ok   fill:#4CAF50,stroke:#2E7D32,stroke-width:2px,color:#fff
    classDef q    fill:#FFA726,stroke:#F57C00,stroke-width:2px,color:#000

    class HOST app
    class COMP,CFG core
    class TNFS,ECO,DW,XM,DIAL,API ok
    class FW q
    class IDP,VFS core
```

**The firewall runs before authentication**, so a refused host never presents credentials.

## Starting up

```mermaid
flowchart TB
    START["Start"]
    SVC{"Running as a<br/>Windows service?"}
    CONF["Read configuration:<br/>appsettings, environment, command line"]
    IDP["RetroIdpBootstrap -<br/>a usable identity store on first run"]
    DISCS["EconetVfsDiscs -<br/>one VFS mount per disc"]
    LISTEN["Bind: TNFS, AUN, the API URLs"]
    BANNER["Print the banners and the Swagger URL"]
    QUIET["No banners - it is a service"]
    RUN["Serving"]

    START --> SVC
    SVC -->|"no"| CONF
    SVC -->|"yes"| CONF
    CONF --> IDP --> DISCS --> LISTEN
    LISTEN --> BANNER --> RUN
    LISTEN --> QUIET --> RUN

    classDef core fill:#009688,stroke:#00695C,stroke-width:2px,color:#fff
    classDef q    fill:#FFA726,stroke:#F57C00,stroke-width:2px,color:#000
    classDef ok   fill:#4CAF50,stroke:#2E7D32,stroke-width:2px,color:#fff

    class START,CONF,IDP,DISCS,LISTEN core
    class SVC q
    class BANNER,QUIET,RUN ok
```

First run creates a usable identity store by itself — a server whose very first start needed a manual
user-creation step is a server nobody gets working.

## Related

- `RetroIO.Server.Hosting` (`RetroIO/src/RetroIO.Server.Hosting/README.md`) — the configuration loading
  and disc composition this host uses.
- `RetroIO.Management.Api` (`RetroIO/src/RetroIO.Management.Api/README.md`) — the API it exposes.
- [`RetroAdmin`](../RetroAdmin.Desktop/README.md) — the desktop administration app.
- `tnfs-stress` (`RetroIO/src/tools/RetroIO.Tools.TnfsStress/README.md`) — load-test the TNFS side. Note it
  targets `localhost:16384` **hard-coded**.
