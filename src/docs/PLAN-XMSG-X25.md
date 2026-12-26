# Plan: XMSG in RetroServer (file server, connect-to gateway, sync), then protocol switches and users

**Next:** Phase A: the TAD take-over (needs the node to report a refused secure letter), then the terminal for SINTRAN users.

## Phases and todos, in the order to do them (Ronny, 2026-12-07: what sintranx needs first)

### Phase A - connect-to gateway and the SINTRAN terminal (old Phase 7)

- [ ] When an asked-for TAD is in use, TADADM first checks its owner is still there and takes the TAD over if not
      (read by a helper session, NOT VALIDATED); our TadServer always refuses with code 5. Also: what TADADM sends
      for a request that is not a 7CORQ. READ in Ghidra 2026-12-09 (TADADM K, /COS-TADADM.BPUN, not yet seen on a
      wire): not a 7CORQ (test at 0x9861) -> TADADM answers 00 00 00 04 00 FE 01 xx (7REJE) and grants nothing;
      ours grants (TadServer.CheckConnectRequest). TAD in use -> secure send to the owner (0x9A70); XEIMA -19 or
      XERNA -25 -> take the TAD over and grant; accepted -> code 5. Unknown still: the pre-check at 0x99BB, the
      6-byte header sent to the owner, the path at 0x9953. To code: 7REJE first, then the take-over.
- [ ] Console `connect`: WORKS LIVE (2026-12-09, retroserver's D100 copy over HDLC): connect by name or number,
      log in as SYSTEM, WHO-IS-ON, LOGOUT back to the menu, a second session. Fixed on the way (RetroIO): the
      typed line's Return (38465680), CERS for a CESC (20b2434a), LOGOUT ends the console session (478ea237), the
      name table (72e6e2a9). Still to do: the `[server]` part. Seen once and not again: the very first connect after
      the copy booted got no answer. Every prompt shows "R@": SINTRAN sends 01 02 52 40, the same bytes as in the
      real capture (conn-to-d102-from-100.pcapng frames 812, 1114). Checked 2026-12-10: correct, not a fault. The
      `R@` is its own terminal-data item after the 7SYCN "logged in" word, and the real CONNECT-TO on a real SINTRAN
      shows `R@WHO-IS-ON` on its own console (nd-lang docs/measurements/connect-to-remote-lane2-2026-12-08.md,
      section 3).
- [ ] Differences found by the sintranx run (nd-lang docs/measurements/retroserver-sintranx-2026-12-08.md),
      NOT VALIDATED yet - check each against the real-SINTRAN captures before fixing. Fixed: the asker's TAD
      open and hang-up went to fixed ports 0156/0211; the TAD log-in now uses RetroServer's users and the
      console right instead of SYSTEM/SYSTEM (Ronny); TADADM's first answer is 0 in use / 10 free; an ND link
      no longer answers an idle poll, so two ND stations stop answering each other for ever (all RetroIO,
      2026-12-09). Still to check:
      the letter's machine name: real SINTRAN puts the name from its name table (set by DEF-REMOTE) into the
      letter; ours always builds `D<number>` (RetroIO XmsgTadGateway.cs). The lab machines' names happen to be
      `D<number>` too. Fix: a name table in the node config, CONNECT-TO by name, the name passed through;
      `D<number>` only when nothing is set. Still unknown: an unknown name, and upper case;
      long screen output: real SINTRAN sends two 257-byte pieces and waits for the asker's DUMM for each, we send
      one 240-byte piece per XMSG acknowledgement (harm not known); the PASSWORD prompt after a failed login is
      0x96 on a real machine (one sample, rule unknown), ours stays 0x92;
      our own 30 s idle link poll (real SINTRAN sends none; it ignores ours, so kept for now).
      Checked, NOT faults (2026-12-09): the TAD's logical unit in TADADM's 28-byte answer (real machines hand
      out whichever TAD is free: 0x00-0x04 all seen in working captures; ours starts at 0x02); the
      reachability check at link start (deliberate: it tells the far side we restarted, else its message
      count stays off and conversations die silently - measured 2026-08-04, see XmsgNodeHost.AnnounceRestart);
      screen messages several at once (fixed by RetroIO 067c2285: held until the asker's CERS, as real SINTRAN);
      the first PASSWORD prompt's flag 0x92 (matches every capture). Differs on purpose: menu choice 4 ends the
      session from the TAD side at once; real SINTRAN leaves that to the asker (Ronny kept the instant end).
- [ ] Terminal: with more than about three links the `xmsg` table needs more than one TAD message, and D100 is
      noted to show only the last one (RetroIO 11c81a9c). Check live with several links.

### Phase B - protocols off by default; users, groups and rights (old Phase 11)

- [ ] Rights are built (RetroIO a85d7cfe, 5eb13015; RetroAdmin 0ec0245, 7d9913a) and the console login checks its
      right, and the file server on secured packs (Ronny: open packs stay open). Still to do: sync and X.25 check
      theirs once they exist.
- [ ] One login for all protocols (XMSG file server, console, hub, dial-up PAP/CHAP, TNFS, Econet); per-protocol
      details in the user profile.
- [ ] RetroAdmin's Telemetry page seen working live.

### Phase C - waiting on others (do when unblocked)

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
- [ ] Live check: a TNFS server (the XMSG file server list, read and write were seen working on a D100 copy 2026-12-09).
- [ ] Ethernet: the list of machines reachable on the Ethernet link (design needed, Ronny decides the shape). Since
      2026-12-25 the node starts with only its own number (RetroServer BUGS B1): on HDLC the machine says its number in
      the link start; on Ethernet the node learns a machine only when that machine addresses it, so with no peer
      number it can never speak first to one. SINTRAN's model, read in the manuals: `DEFINE-REMOTE-NAME name number`
      (the name table; ours is RemoteNames), `DEFINE-SYSTEM-ROUTE system via-system` for a machine reached through
      another, adjacent machines need none (ND-30.025.02 2.5.3-2.5.4; ours is ReachedThrough), and
      `DEF-NETWORK-CONN system ENNS0` binding each Ethernet machine to the Ethernet interface, whose virtual number is
      9800 (NDInsight SINTRAN/XMSG/DOC/COSMOS-RE ENNS0-DEF-NETWORK-CONN notes). Ours has no such list: only the one
      optional PeerSystemNumber is opened at start. To design: the setting (a list of machine numbers on the Ethernet
      link), opening and INIT for each, how Routes and "link up" report them, and the RetroAdmin field.
- [ ] A COSMOS conversation open when the file server is switched off while the node runs gets no answer; the far end
      waits for its own limit (120 s for RetroIO's COSMOS file source, measured 2026-12-25). Linked to the first item
      of this phase: find what a real file server answers on a connection it does not know, then send that.

### Phase E - clear out xmsgrunner, toolkit, sync

- [ ] Echo server (xmsg-echo): answers echo requests from remote systems, and can send echo requests to a remote
      system and show the answer (Ronny, 2026-12-09).
- [ ] `retroserver-cli`: push / pull a file, batch job, link status, sync now, through the management API.
- [ ] xmsgrunner is being retired (Migration plan "RetroXmsg retirement"): its sync, push, pull and batch are now
      `xmsg-sync` (RetroIO src/tools/RetroIO.Tools.XmsgSync) on this server's program port, its terminal client is
      the console's `connect`. On a D100 copy 2026-12-10 the old xmsgrunner completed no transfer and no session;
      xmsg-sync's push, pull and sync worked.
- [ ] Toolkit: connection to RetroServer with reconnect; shared logging and a log-level command; admin port
      `<NAME>-ADMIN` with STATUS / STOP / HELP; client parts with no drawing code; test package; `xmsg-mon`;
      program list for RetroAdmin.
- [ ] Sync: each folder can choose its direction; the default is both ways, newest file wins, the older one kept as
      a backup (Ronny, 2026-12-09). Then sync on the pump thread, REST and RetroAdmin pages, optional
      pcap per link, refuse to start beside an xmsgrunner with the same number.

### Phase F - internet links and plug-ins

- [ ] SSH carrier for host links: `ssh` as the link security of an `HdlcLinks` entry (Ronny, 2026-12-09: "do tls now
      and add an option for ssh later"). Refused by name today, naming this item. Telnet as a carrier: not planned.
- [ ] Login clients for HDLC lines in RetroCore and nd100x (the bytes: RetroIO protocol reference, "HDLC line
      login"), so an emulator on another computer can dial a TLS listener.
- [ ] Plug-in servers over gRPC (one stream per program, chat as the first); find how long a SINTRAN client waits.
- [ ] Later: SSH console; `ssh` out of the SINTRAN terminal.

### Phase G - X.25

- [ ] `RetroIO.Protocols.X25.Hosting` out of `x25switch`; XOT listen and dial-out; LAPB over TCP; routing by
      address prefix; console `call`; status in REST and RetroAdmin; clean teardown.

### Phase H - finish: RetroAdmin, quality, Docker

- [ ] `server-settings.json` and `api/v1/settings/server`: the plan said "read by nothing", Ronny said remove both
      (2026-12-09) - but that was wrong: RetroIO 631646ff reads it at start and applies LogLevel and MaxLogEntries,
      live through the API. Not removed; ask Ronny again with the right facts.
- [ ] Hot paths reviewed for allocations.
- [ ] Deep security review of the whole server; every finding fixed or in BUGS.md.
- [ ] Docker: hub login checked through port mapping; Linux ways for certificates, printing, serial; shutdown seen
      with a machine connected; full test of every server in a container; publish to Docker Hub.

### Decided 2026-09-02 and not yet in a phase above

From the first RetroServer plan (written before the code moved into RetroIO). Each was Ronny's decision then; none
is built. Checked 2026-12-12.

- [ ] **A WebSocket gateway** beside the telnet console, on the management endpoint (`/ws/gateway`): one connection
      per terminal session, JSON control frames and binary data frames, and a per-service configuration the client
      asks for and the server answers (`terminal`, `disk`, `floppy`, `ethernet`, `hdlc`). First read RetroCore's
      own `WebSocketGateway` tool (RetroCore `Nuget/Tools/WebSocketGateway`): RetroServer must speak that protocol,
      not a second one.
- [ ] **Linux service.** `Program.cs` has `UseWindowsService()` only. Add `UseSystemd()` and ship a unit file
      (`Type=notify`, data folder through `RETROFS_DATA_PATH`).

### Carried over from the XMSG and chat finish plan (closed 2026-12-14)

- [ ] **Watch: early end of a COSMOS listing (002C)** and **XMSG error 27 at a link kill** - not seen in 56 and
      90 rounds. Both are RetroIO BUGS.md rows with the next step written there.
- [ ] **Our own resends, what is left:** the D100's ~40 s period, two non-secure choices and gaps 4 and 5 - RetroIO
      BUGS.md row "our own resends". None measured.
- [ ] **Tell the libxmsg session** (none running on 2026-12-14): alignment rows 1, 2, 5 and 6 are ready to port to
      the C library; rows 3 and 4 follow the resends work. The rows are in the note "XMSG C alignment", kept in the
      Migration folder beside the repositories.
- [ ] **Tell the RetroCore and nd100x sessions** (none running on 2026-12-14): login on HDLC lines is their code.
- [ ] **Check this server's node keeps the reachability count as lane 2 does:** lane 2 zeroes it both ways when a
      19h is ANSWERED (nd-lang `docs/measurements/xmsg-innak-lane2-2026-12-12.md`); RetroIO's node does since
      65f70fae, but whether this server's node path ever resets it on SENDING is not checked. (RetroIO BUGS also
      notes Ethernet still zeroes it on send - only HDLC was measured.)
- [ ] **The Ethernet hub keeps its own copy** (about 150 lines) of the node's TLS and login code.
- [ ] **The retrocommander session** needs the package version 0.1.0-local.20261209235955 when it is back.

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
- Batch append becomes a command in a new tool `retroserver-cli`; the chat load test moved to ndchat (done 2026-12-09).
- Console: telnet first (localhost by default), SSH later behind the same stream interface.
- File server root = any storage location (local folder, TNFS endpoint or a `mounts.json` volume).
- Protocols off by default; an existing install gets its old on/off value written into its config.
- Plug-in servers are separate programs that dial RetroServer over gRPC; an emulator is never a plug-in.
- No login on 127.0.0.1; TLS and login only for connections from other machines.
- Management commands live in the server; a manager only sends the typed text and prints what comes back.
- Chat: the C# XMSG chat lives in ndchat now (trunks, CHAT-MON management, clients are planned there).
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
