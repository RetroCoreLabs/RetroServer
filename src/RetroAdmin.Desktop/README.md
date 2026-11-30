# RetroAdmin — the server administration app

<!-- A still screenshot of RetroAdmin.Desktop doing its job. PNG, under 10 MB. Uncomment when
     the capture exists; keep the alt text, it is all a screen reader gets.
![RetroAdmin.Desktop in use.](../../docs/images/readme/RetroAdmin.Desktop.png)
-->

## What it is

An Avalonia desktop application for **watching and administering a running RetroServer**. Start and stop the
server, see live TNFS and Econet activity, manage users and groups, mount volumes, edit the firewall, and read the
logs.

## Why you need it

A server is a process with no face. Everything it knows — who is connected, what they are reading, whether the
firewall is refusing somebody, how much traffic is flowing — is reachable over the management API, and reading that
by hand with `curl` is fine once and tiresome after that.

The part that genuinely needs a GUI is the **live** view. The API pushes status and statistics over SignalR rather
than making a client poll, so activity appears as it happens. A burst of traffic between two polls is invisible to a
polling dashboard and visible here.

It talks to the server **only over HTTP and SignalR** — the same API anything else would use. It does not reference
the protocol implementations, which is why it can administer a server running on another machine just as easily as
one running locally.

## What you can use it for

- **Starting and stopping** the server, and seeing its state.
- Watching TNFS connections, requests and transfer volume, with graphs over 12 hours, a week or a month.
- Watching **Econet** activity: recent commands and file transfers.
- Watching the **XMSG hub** frames, and every part's **telemetry** (metrics and log).
- Editing the settings of every protocol: TNFS, Econet, DriveWire, the XMSG node, and the limits.
- Managing **users and groups** — the same RetroIDP accounts every protocol authenticates against.
- Mounting and browsing **volumes**.
- Editing **firewall** rules, including testing a rule before enabling it.
- Reading and filtering the server's **logs** remotely.

## Prerequisites

| # | Requirement | Why | How to check |
|---|---|---|---|
| P1 | .NET SDK as pinned in `global.json`, or the published exe | To build or run | `dotnet --info` |
| P2 | **A Windows desktop session** | It is an Avalonia GUI | Not usable over a plain SSH session |
| P3 | RetroIO packed to the local feed | Restore | `dir ..\localfeed` |
| P4 | **A reachable RetroServer management API** | Everything | The URL is printed when the server starts |
| P5 | Credentials | Anything past probing | A RetroIDP user |
| P6 | HTTPS if it is not local | The bearer token is a credential | |

> **Probe before you log in.** The client can tell "nothing is listening at this address" from "wrong password" —
> and reporting the first as the second has wasted time before. See
> `RetroIO.Management.Client` (`RetroIO/src/RetroIO.Management.Client/README.md`).

## How it reaches the server

```mermaid
flowchart LR
    ADMIN["RetroAdmin"]
    PROBE["Probe: is a server there?"]
    REST["REST<br/>Authorization: Bearer"]
    HUB["SignalR<br/>?access_token=..."]
    API["RetroServer's<br/>management API"]
    SRV["The TNFS and Econet servers,<br/>storage, identity, firewall"]

    ADMIN --> PROBE --> API
    ADMIN --> REST --> API
    ADMIN --> HUB --> API
    API --> SRV

    classDef app  fill:#2196F3,stroke:#1565C0,stroke-width:2px,color:#fff
    classDef q    fill:#FFA726,stroke:#F57C00,stroke-width:2px,color:#000
    classDef sock fill:#3F51B5,stroke:#283593,stroke-width:2px,color:#fff
    classDef core fill:#009688,stroke:#00695C,stroke-width:2px,color:#fff

    class ADMIN app
    class PROBE q
    class REST,HUB sock
    class API,SRV core
```

**Two different ways the token travels**, and getting it wrong gives you working REST and a hub that silently never
connects: REST takes it in an `Authorization: Bearer` header, and the SignalR connection takes it as an
`access_token` query parameter — because a WebSocket handshake cannot carry a custom header.

## Live, not polled

```mermaid
sequenceDiagram
    participant A as RetroAdmin
    participant API as Management API
    participant L as LiveDataService

    A->>API: login, get a token
    A->>API: open the SignalR hub with the token
    API-->>A: connected
    loop as things happen
        L->>API: status, TNFS and Econet statistics
        API-->>A: pushed
        A-->>A: redraw - no polling
    end
```

> **First-launch caveat:** headless tests cannot catch compiled-binding errors or a missing `avares://` resource.
> Watch for those on the first window after a change — they appear at runtime and nowhere else.

## Related

- [`RetroServer`](../RetroServer.Service/README.md) — the server this administers.
- `RetroIO.Management.Client` (`RetroIO/src/RetroIO.Management.Client/README.md`) — the typed client it
  uses.
- `RetroIO.Management.Contracts` (`RetroIO/src/RetroIO.Management.Contracts/README.md`) — the DTOs, which
  depend on nothing, so this app does not ship the protocol stack.
- Tests: `src/tests/RetroAdmin.Desktop.Tests`.

---

## Pages

| Group | Page | What it does |
|---|---|---|
| Watch | Dashboard | Server state and a summary |
| Watch | TNFS Monitor | Connections, requests, data moved; graphs over 12 hours, a week or a month |
| Watch | Econet Monitor | Recent commands and file transfers |
| Watch | XMSG Hub | The frames on the hub |
| Watch | Telemetry | Every part's named metrics and its log |
| Watch | Logs | Live server log, filtered by level, searchable |
| Serve | Volumes, Who Sees What, Files and Rights, Norsk Data Disk Packs, Mounted Volumes | The mounted storage and its details; which folders each user sees on a storage; the rights and friends on any file or folder; the Norsk Data file server's disk packs and floppies from the Norsk Data archive ([STORAGE.md](../docs/STORAGE.md)) |
| Serve | Users & Groups | RetroIDP accounts, shared by every protocol |
| Settings | Settings | TNFS (root folder, ports, session limits) and Econet (root, disc name, port, network and station, reply format, discs) |
| Settings | DriveWire | Port, bind address and the drive list |
| Settings | XMSG Node | System numbers; how it reaches the ND machine: the Ethernet hub, an HDLC line over TCP (connecting out, or waiting on 127.0.0.1) and an HDLC line on a serial port, any number at once, all to the same ND, and a frame log that writes every frame on every link to a file; program port and token; file server. Applies when RetroServer restarts |
| Settings | Limits and Audit | Connection and rate limits, audit log |
| Settings | Firewall | Turn it on or off, allow and block lists, network (CIDR) rules |
| Settings | Start-up File | Log levels, and where files are stored (local or Azure Blob Storage) |
| Control | Start / Stop button | Start and stop the server from the window |

A test, `EverySettingHasAPageFieldTests`, fails when a server setting has no field on a page.

## Technology

.NET 10, Avalonia 11.3.6, CommunityToolkit.Mvvm, LiveCharts (SkiaSharp) for the graphs. The exact versions are in
`src/Directory.Packages.props`. The app is MVVM: `ViewModels/`, `Views/`, and `Services/ServerControl/` for the
connection and the start/stop controllers.

## Running it

```powershell
cd src
.\build.ps1                                   # builds, tests and publishes both apps
publish\win-x64\RetroAdmin.exe                # run the published app
dotnet run --project RetroAdmin.Desktop        # or run it from source
```

### The sign-in window

- **Address first.** The window uses the address in its box. Press **Connect** (or Enter) and it looks for a
  server there. Only when a server answers do the name and password appear, so credentials are never sent to an
  address that was not checked first. If you change the address afterwards, the name and password are hidden again
  until the new address answers.
- **Enter** signs in when the name and password are showing, and connects otherwise.
- **Status bar** at the bottom: RetroAdmin's own version, git commit and build date show at once; the server's
  shows once it answers (from its open `/version` page). A server too old to have `/version` shows
  "version unknown".

### The MCP server (an AI assistant or a script can do everything the pages do)

RetroAdmin has an MCP server built in. It starts and stops with the program and listens on
`http://127.0.0.1:5721/mcp` (this computer only). The address, or the reason it is off, shows at the top of the
main window. Connect, for example from Claude Code:

```powershell
claude mcp add --transport http retroadmin http://127.0.0.1:5721/mcp
```

- **Every management call is a tool**, named after it: `admin_get_users`, `admin_update_rights`,
  `admin_get_cosmos_packs`, `admin_browse_host_folder` and so on, plus `admin_connection`, which says which server
  RetroAdmin is signed in to and as whom. A call RetroIO adds to the management client becomes a tool on its own.
  Each tool's description is the client's own documentation; the fields of a request carry the same help text
  the pages show.
- **It acts as the person signed in at the window.** Sign in first; before that every tool except
  `admin_connection` answers "not signed in". There is no second password, which is why it only listens on
  127.0.0.1.
- **Many clients, one state.** Several MCP clients can connect at once. They and the window manage the same
  server, and the calls run one at a time. A page already open in the window shows a change after it is
  reloaded.
- **Each answer is the server's own JSON** (success, data, message, error). A settings update replaces the whole
  settings object: read it with the matching `admin_get_` tool, change the fields, send it all back.
- **Another port:** start RetroAdmin with `--mcp-port=6000`. If the port is taken, the server stays off and the
  window says so; it never picks another port by itself.

### Where RetroAdmin keeps its settings

In `%APPDATA%\RetroAdmin`: `server-connection.json` (how it reaches the server: the mode, the address, the Windows
service name, and whether to accept an untrusted certificate) and `ui-settings.json` (the theme). The first time it starts it copies them once from the old `%APPDATA%\RetroServe` folder, if
that exists.

### Windows-service mode

When RetroAdmin starts and stops a server on the same machine as a Windows service, it controls the service named
`RetroServer`, which is the name `RetroServer --install` registers. (An older RetroAdmin defaulted to the wrong
name, `RetroFSServer`.)

## Full Path

This file is `src/RetroAdmin.Desktop/README.md` in the RetroServer repository.
