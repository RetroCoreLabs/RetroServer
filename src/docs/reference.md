# RetroServer: every service and setting

What each service gives an old machine, which port it uses, where its settings are, and what every page of RetroAdmin does. Back to the [front page](https://github.com/RetroCoreLabs/RetroServer#readme).

## The services

**Every protocol starts off.** Each one is switched on on the Modules page of RetroAdmin, in its settings file, or for one run with
`--<Protocol>:Enabled=true`.

| Part | What it gives a retro machine | Default port | Settings file | Off by default |
|---|---|---|---|---|
| **TNFS** | Files over the Trivial Network File System (Atari, C64, Spectrum with a FujiNet or similar) | UDP and TCP 16384 | `tnfs-config.json` | yes |
| **Econet / AUN** | A Level-3 Econet file server for BBC Micro, Master or BeebEm (`*I AM`, `*CAT`, `*LOAD`) | UDP 32768 | `econet-config.json` | yes |
| **DriveWire** | CoCo and Dragon disk images over TCP, as an emulator's Becker port connects | TCP 65504 | `drivewire-config.json` | yes |
| **XMSG hub** | A virtual Ethernet segment that Norsk Data machines join over TCP (in RetroCore: `device add ETH 0 --net=tcp:HOST:PORT`), with an optional uplink to another hub, a TLS port with a login (off by default, TCP 5012; the uplink can use TLS too) and a pcap capture of every frame. It is the same hub as the stand-alone `xmsghub` program (RetroIO's `RetroIO.Protocols.Xmsg.Hub` package), so `xmsghub` is only needed on a computer without RetroServer. The hub runs inside the RetroServer process, so a restart of RetroServer drops every machine joined to it; run `xmsghub` for a hub that stays up while RetroServer restarts | TCP 5010 (TLS 5012) | `xmsghub-config.json` | yes |
| **XMSG node** | RetroServer as one XMSG machine with its own system number: it joins the hub, takes HDLC lines over TCP from machines that dial in and dials out to others, any number at once, and passes datagrams on between them (see [XMSG-NODE-LINKS.md](XMSG-NODE-LINKS.md)), runs the TAD terminal server, and opens a port that client and server programs connect to with a shared token, over TCP with gRPC and protobuf, from any language; HDLC lines and the program port can run inside TLS, with a login for other computers (for example `xmsg-echo` in RetroIO; see [XMSG-PLUGIN-SERVERS.md](XMSG-PLUGIN-SERVERS.md)) | TCP 5011 for programs | `xmsgnode-config.json` | yes |
| **Dial-up ISP** | A machine dials in with its modem (`ATDT host:port`), logs in with a RetroServer user that has the dial-up right, and gets SLIP onto one subnet with NAT to the internet; `.2` on the subnet reaches this computer | TCP 6400 | `dialup-config.json` | yes |
| **COSMOS file server** | Files and whole disk packs for Norsk Data machines, as `*FA-SERVER`. It runs inside the XMSG node: switching it on switches the node on too. See [STORAGE.md](STORAGE.md#norsk-data-disk-packs) | the node's links | `xmsgnode-config.json`, `FileServerEnabled` | yes |
| **X.25 switch** | RetroX25's `x25switch` with its telnet management console and monitoring stream; ports, routes and users come from an x25switch configuration file | set in that file | `x25switch-config.json` | yes |
| **Management API** | REST and SignalR for RetroAdmin and anything else that speaks HTTP; Swagger page at `/swagger` | HTTP 5000 (5050 on macOS), for this computer only; HTTPS 5001 too when the computer has a certificate | `appsettings.json` | no |

## What they share

- **One storage, every protocol.** A plain directory, a disk image, a remote share or Azure Blob Storage, or a mix
  of them, mounted as volumes (Econet discs are listed in `econet-config.json` `Discs[]`).
- **One identity.** Every protocol and the management API log in against RetroIDP users and groups.
- **Firewall and limits.** A firewall with allow and block lists and network (CIDR) rules runs before
  authentication, so a refused host never presents credentials. Limits cap TCP connections, sessions in total,
  sessions per address and idle time; an audit log records security events.
- **Three ways to run it:** a console app, a **service** on Windows, Linux and macOS (`RetroServer --install` and
  `--uninstall`, by an administrator; the service itself has few rights: [SERVICE.md](SERVICE.md)), or a **Linux Docker
  container** ([DOCKER.md](DOCKER.md)).
- **Statistics and logs** look the same for every part (named, labelled metrics with the log beside them) and can
  be sent to an OpenTelemetry collector ([TELEMETRY.md](TELEMETRY.md)).
- **Build identity.** `--version`, `--help`, the start-up log and the banner show the version, git commit, branch,
  uncommitted changes and build date. `GET /version` and `GET /health` answer without a login.

## RetroAdmin

A desktop window that signs in to a server (local or on another machine) over HTTP and SignalR, shows live data as
it happens, and edits the settings. Pages:

| Group | Pages |
|---|---|
| Top | Overview (every module with its state, and what it is doing), Modules (switch each one on or off, or restart it) |
| Modules | One page for each module that is on, with a Monitor and a Settings tab: TNFS (graphs over 12 hours, a week, a month), Econet, DriveWire, XMSG hub (frames), XMSG node (including where disk images are unpacked), COSMOS file server, Dial-up, X.25 switch |
| Server | Users and groups, Firewall, Limits and audit, Who sees what (home, public and other folders per storage), Files and rights (owner, friends and everybody else, R W A C D and the lock, on any file or folder), Start-up file (log levels, file storage). See [STORAGE.md](STORAGE.md) |
| Storage | ND disk packs (folders, disk images and floppies from the Norsk Data archive), Mounted volumes, Volumes |
| Watch | Telemetry, Logs (live, filtered) |
| Control | Start and stop the server from the window |

## Command line

`RetroServer --help` lists every setting the server reads. Any `Protocol:Key` can be given for one run, for
example `--Tnfs:Enabled=true --Tnfs:RootDirectory=D:\disks`, or as an environment variable
(`Telemetry__OtlpEndpoint=...`). `RETROFS_DATA_PATH` moves the data folder that holds the settings files, the
identity store and the logs. The start-up settings and the folders of "Who sees what" are in `appsettings.json` there.

TNFS runs over UDP and TCP, each switched on its own and each listening on the addresses given
(`tnfs-config.json`: `EnableUdp`, `EnableTcp`, `UdpBindAddresses`, `TcpBindAddresses`; default both on, on
`0.0.0.0`). For one run: `--Tnfs:EnableTcp=false`, or `--Tnfs:UdpBindAddresses=127.0.0.1` to keep it to this
machine; several addresses are comma separated, and an address that cannot be read stops the start. Over TCP
each message goes as its bare bytes, with no length in front, the same as tnfsd and FujiNet.

## Planned

Not built or not proven yet, so not claimed as working:

- PPP for dial-up, traffic out to the internet through the dial-up NAT (not tested), and a bridge from dial-up
  to the real LAN.
