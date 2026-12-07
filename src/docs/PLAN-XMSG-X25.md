# Plan: XMSG in RetroServer (file server, connect-to gateway, sync), then protocol switches and users

**Next:** Phase A: the console's `connect`: one `TadAskerSession` per console user on the node, its own port, frames through the node's pump.

## Phases and todos, in the order to do them (Ronny, 2026-12-07: what sintranx needs first)

### Phase A - connect-to gateway and the SINTRAN terminal (old Phase 7)

- [ ] When an asked-for TAD is in use, TADADM first checks its owner is still there and takes the TAD over if not
      (read by a helper session, NOT VALIDATED); our TadServer always refuses with code 5. Also: what TADADM sends
      for a request that is not a 7CORQ (bytes not known). Both need Ghidra - ask Ronny before opening it.
- [ ] Console `connect <name|number> [server]`: today it says "not built yet". `^]` logs the remote session out and
      returns to the menu. (Login, `systems`, `who`, `status`, `help`, `quit` are built: RetroIO 9790581, 494c3c0,
      2b00ec7, d4476a6; RetroAdmin fields RetroServer 28fa6e2; checked live on port 2323 on 2026-12-07.)
- [ ] Design found 2026-12-07 for `connect`: a gateway registered as one of the node's `ExtraServers` (an
      `IXmsgServer`). It owns one asker per console user: `OwnsPort` claims the asker's port (drawn with
      `AllocateSessionPort`), `Handle` gives the machine's frames to that asker, `DrainPending` sends what the console
      queued (start, typed lines, hang-up) on the pump thread. THE ASKER MUST NOT NUMBER ITS OWN FRAMES:
      `TadConnectClient.Assemble` keeps its own Flags 1 counter and the superseded seed model, while the node keeps
      one counter per machine; two counters to one machine repeat numbers, and a machine drops a repeated number in
      silence. So the asker's frames are built through the node's `IXmsgServerTransport.BuildDatagram`; where the
      secure-ACK channel and counter: READ 2026-12-07 - the node itself acknowledges every datagram to a port a
      server owns (`ClientPortOwner` remarks in RetroIO Hosting, measured on D100 2026-11-29), so inside the node
      the asker sends NO acknowledgement of its own. Work: give `TadConnectClient` / `TadAskerSession` a way to
      build frames through the transport and to leave the ACK out, keeping today's stand-alone form for its tests. `^]` (0x1D) must reach the console: `TelnetServerConnection` drops control
      characters now.
- [ ] One `TadAskerSession` per console user with its own port; a test with several sessions on one link.
- [ ] Connect letters go to the TARGET system named in `connect`, not the neighbour that relays.
- [ ] Terminal for SINTRAN users (`CONNECT-TO <RetroServer>`, `*TADADM`): login, XMSG and file server statistics,
      who, route table.

### Phase B - protocols off by default; users, groups and rights (old Phase 11)

- [ ] `RetroServerOptions.Enable*` are never set by the host (RetroIO BUGS.md).
- [ ] `RetroUser`: XMSG rights (file server, gateway, sync, console) and X.25 call; groups carry rights.
- [ ] Force the default admin password `retroadmin` to be changed.
- [ ] REST and RetroAdmin pages for users, groups and rights.
- [ ] One login for all protocols (XMSG file server, console, hub, dial-up PAP/CHAP, TNFS, Econet); per-protocol
      details in the user profile.
- [ ] RetroAdmin's Telemetry page seen working live.

### Phase C - waiting on others (do when unblocked)

- [ ] Chat trunks, server side, with a trunk setup guide - waits on Ronny's answer to nd-lang about moving the C#
      chat to ndchat. Then: `/list`, `/map`, `/topic`, who in all rooms, `/tell` (local and over a trunk), history
      on join, CHAT-MON commands on `CHAT-ADMIN`, docs page with the CHAT-MON table.
- [ ] Two machines at once (D100 on HDLC, D102 on the hub) with a datagram relayed through RetroServer - test is
      written (RetroIO 6f634e2), waits until fewer sessions use D100 and D102.
- [ ] WHEN SINTRAN sends its reachability request on HDLC (RetroIO BUGS.md, Q group) - match sintranx's lane-2 run.
- [ ] Which option bits make role bits 40h and 20h - a lane-2 probe was asked.
- [ ] Node defects that wait on measurements (RetroIO BUGS.md): our own resends, repeated requests, a letter to a
      full name, XEPCL on port close.

### Phase D - restart and the file server

- [ ] After our restart D100 reuses its old file-access connection and the listing hangs: find what a real file
      server answers to a request on a connection it does not know.
- [ ] Drop the message-number file if HDLC needs none, else keep it under `<data>/xmsg/peers/<machine>/`.
- [ ] Live check: RetroServer serving a folder to D100 (`@LIST-FILES`), then a TNFS server.
- [ ] USER from each request -> `<root>/<USER>/`, name checks, no path escape; no folder = "no such user".
- [ ] Password word checked against RetroServer users ("WRONG PASSWORD").

### Phase E - clear out xmsgrunner, toolkit, sync

- [ ] Move the chat load test to the chat samples in RetroIO.
- [ ] `retroserver-cli`: push / pull a file, batch job, link status, sync now, through the management API.
- [ ] Live check that xmsgrunner on the shared packages still reaches D100 over HDLC.
- [ ] Toolkit: connection to RetroServer with reconnect; shared logging and a log-level command; admin port
      `<NAME>-ADMIN` with STATUS / STOP / HELP; client parts with no drawing code; test package; `xmsg-mon`;
      program list for RetroAdmin.
- [ ] Sync: ask Ronny the sync settings first; then sync on the pump thread, REST and RetroAdmin pages, optional
      pcap per link, refuse to start beside an xmsgrunner with the same number.
- [ ] Chat clients: shared client part, `retro-chat`, Terminal.Gui v2, Avalonia.

### Phase F - internet links and plug-ins

- [ ] TLS on the hub and HDLC listeners (own port and switch, off by default).
- [ ] Login before joining the hub / before the first 7E on HDLC; clients in RetroCore, RetroIO, nd100x.
- [ ] Plug-in servers over gRPC (one stream per program, chat as the first); find how long a SINTRAN client waits.
- [ ] Later: SSH console; `ssh` out of the SINTRAN terminal.

### Phase G - X.25

- [ ] `RetroIO.Protocols.X25.Hosting` out of `x25switch`; XOT listen and dial-out; LAPB over TCP; routing by
      address prefix; console `call`; status in REST and RetroAdmin; clean teardown.

### Phase H - finish: RetroAdmin, quality, Docker

- [ ] Remove `server-settings.json` and `api/v1/settings/server` (read by nothing) - ask Ronny first.
- [ ] Hot paths reviewed for allocations.
- [ ] Deep security review of the whole server; every finding fixed or in BUGS.md.
- [ ] Docker: hub login checked through port mapping; Linux ways for certificates, printing, serial; shutdown seen
      with a machine connected; full test of every server in a container; publish to Docker Hub.

## Goal

RetroServer becomes one XMSG machine (one system number) and replaces xmsgrunner (`RetroXmsg/src/RetroXmsg.Runner`):
- a COSMOS file server (`*FA-SERVER`) with a folder per SINTRAN user, and Sync as a part of it;
- a login console (telnet, SSH later) from which a user can `connect-to` a SINTRAN machine, later also X.25 calls;
- a terminal a SINTRAN user can `CONNECT-TO`, with statistics commands (later `ssh` out to modern machines);
- answers to `LIST-ROUTE` / `LIST-SYSTEMS`, so it shows up on the ND like any other machine;
- many SINTRAN emulators at once, over HDLC and Ethernet;
- every protocol switched on and off, all off by default; users, groups and rights; every setting in RetroAdmin;
- then X.25: routing, XOT (X.25 over TCP, RFC 1613), X.25 calls from the same console.

Already built: the shared packages `RetroIO.Protocols.Xmsg.Hosting` (node building, topology, sync, shutdown),
`RetroIO.Protocols.Xmsg.Hub` (the Ethernet hub, hosted by RetroServer, admin page "XMSG Hub") and
`RetroIO.Protocols.Xmsg.Programs` (the command framework); xmsgrunner and the hub use them. Restart on Ethernet
without saved counters (`NdLinkLayer.Reopen`; measured live against D100 on 2026-11-21: D100 went back to 0 / 0).

## Decisions (Ronny)

- Shared code lives in RetroIO packages; xmsgrunner is removed once RetroServer does what it does (2026-11-11).
- One machine number for all of RetroServer. Name: "COSMOS File Server", with "Sync" as a section with its own switch.
- The old message stack (the runner's `legacy` mode: `RunLegacyAsync`, `LiveNode`) is deleted, not moved.
- Batch append becomes a command in a new tool `retroserver-cli`; the chat load test moves to the chat samples.
- Console: telnet first (localhost by default), SSH later behind the same stream interface.
- File server root = any storage location (local folder, TNFS endpoint or a `mounts.json` volume).
- Protocols off by default; an existing install gets its old on/off value written into its config.
- Plug-in servers are separate programs that dial RetroServer over gRPC; an emulator is never a plug-in.
- No login on 127.0.0.1; TLS and login only for connections from other machines.
- Management commands live in the server; a manager only sends the typed text and prints what comes back.
- Chat: complete C# server, trunks, CHAT-MON-style management, Terminal.Gui v2, then Avalonia.
- Requirements for ALL of RetroServer, every protocol (Ronny, 2026-11-22):
  - good statistics of what goes on in every protocol: live and shown in RetroAdmin;
  - every protocol has an on/off switch, default OFF; an admin user turns it on;
  - one user name and password across protocols wherever the protocol allows it; extend the user
    profile with per-protocol details where needed;
  - many clients at once, fast, high quality: no bugs, no memory leaks, modern C# with as few
    allocations as possible (Span, ArrayPool, stackalloc, no LINQ);
  - at the end, a deep security review of the whole server, with every hole found fixed.
- RetroServer can also run as a Docker container, as an option beside the normal install (Ronny, 2026-11-22).

## Architecture

```
                 RetroServer (one XMSG node, system number N)
  ┌─────────────────────────────────────────────────────────────────────┐
  │ XmsgNodeService (one pump thread, 20 ms tick, owns ALL node state)  │
  │                                                                     │
  │   shared servers:  *FA-SERVER (per-user roots)   *TADADM   chat     │
  │   gateway sessions (TadAskerSession per console user)               │
  │   sync jobs (SyncDaemon per mapping)                                │
  │                                                                     │
  │   link table:  one XmsgNodeHost per peer link                       │
  │     HDLC  : TCP listener, accepts MANY emulators (each = own link)  │
  │     HDLC  : outgoing dials to emulators that listen                 │
  │     Ether : hub (in-process HubServer) or multicast; link per peer  │
  │   per-peer state:  <data>\xmsg\peers\<system>\*.state               │
  └─────────────────────────────────────────────────────────────────────┘
        ▲ telnet console (later SSH): login -> menu -> connect-to <name|id>
```

Rules that hold everywhere:
- **One thread touches node state.** Receive threads only queue bytes/packets; the pump thread drains them.
  This fixes the Ethernet hazard for both hosts.
- **One node number, many links.** All links share the server set and the session port/number allocator, so
  two conversations on two links never get the same port.
- **Per-peer state, never shared between peers.** Sequence and seed files are keyed by the remote system
  number, under the data dir, never beside the exe.
- **A peer is identified by what it says, not by which socket it came from.** An HDLC connection is unnamed until
  the first frame tells us the remote system number; only then is its state file opened.

## Config shape (`<data>\xmsg-config.json`, same loader pattern as the other protocols)

```jsonc
{
  "enabled": false,
  "self": 19999,                       // our system number
  "motd": "RetroServer",
  "links": {
    "hdlcListen":  { "enabled": true, "bind": "0.0.0.0", "port": 10364, "maxConnections": 32 },
    "hdlcDial":    [ { "system": 102, "host": "127.0.0.1", "port": 1362 } ],
    "ethernet":    { "enabled": false, "net": "tcp", "host": "127.0.0.1", "port": 5010 },
    "hub":         { "enabled": false, "port": 5010 }
  },
  "nodes": [                           // the existing topology schema, unchanged
    { "id": 100, "alias": "d100", "reach": "neighbour", "link": 1 },
    { "id": 103, "alias": "d103", "reach": "via", "via": [ 100 ] }
  ],
  "fileServer": { "enabled": false, "provider": "native", "uri": "D:\\cosmos", "checkPasswords": true },
  // or: { "enabled": true, "provider": "tnfs", "uri": "tnfs://host:16384/cosmos" }
  // or: { "enabled": true, "mountRef": "cosmos-volume" }   -> an entry in mounts.json
  "console":    { "enabled": false, "bind": "127.0.0.1", "port": 2023, "escape": "^]" },
  "sync":       [ { "folder": "D:\\sync\\d100", "system": 100, "user": "*", "direction": "both" } ],
  "chat":       { "enabled": false },
  "capture":    { "enabled": false }
}
```

Every key also works as `--Xmsg:...` on the command line, and `--help` lists them.

## Critical files

- New: `RetroIO\src\RetroIO.Protocols.Xmsg.Hosting\` (+ tests), `RetroIO\src\RetroIO.Protocols.Telnet\` (+ tests)
- `RetroIO\src\RetroIO.Protocols.Xmsg.Servers\src\Fa\FaServer.cs`, `RetroIO.Protocols.Xmsg.Ndfs\src\FolderFileStore.cs`
- `RetroIO\src\RetroIO.Protocols.Xmsg.Live\src\Seam\EthernetLink.cs`, `LapbLayerAdapter.cs`, `TcpBridgeTransport.cs`
- `RetroIO\src\RetroIO.Server\src\RetroServerComposition.cs`, `RetroServerOptions.cs`
- `RetroIO\src\RetroIO.Server.Hosting\src\ProtocolConfigurationLoader.cs`, `Configuration\`
- `RetroIO\src\RetroIO.Management.Api\src\Services\ServerManager.cs`, `Controllers\` (new `XmsgController`)
- `RetroIO\src\RetroIO.Identity\src\RetroUser.cs`, `RetroFsProtocol.cs`, `RetroUserProtocolAuth.cs`
- `RetroServer\src\RetroServer.Service\Program.cs` (help text), `RetroServer\src\RetroAdmin.Desktop\` (XMSG page, users)
- `RetroXmsg\src\RetroXmsg.Runner\` (switch to the shared package; code removed from here)
