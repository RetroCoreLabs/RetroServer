<!-- front -->
# RetroServer

[![build](https://github.com/RetroCoreLabs/RetroServer/actions/workflows/build.yml/badge.svg)](https://github.com/RetroCoreLabs/RetroServer/actions/workflows/build.yml)
[![release](https://img.shields.io/github/v/release/RetroCoreLabs/RetroServer)](https://github.com/RetroCoreLabs/RetroServer/releases)
![platforms](https://img.shields.io/badge/platforms-Windows%20%7C%20Linux%20%7C%20macOS-blue)
[![downloads](https://img.shields.io/github/downloads/RetroCoreLabs/RetroServer/total)](https://github.com/RetroCoreLabs/RetroServer/releases)
[![licence](https://img.shields.io/github/license/RetroCoreLabs/RetroServer)](LICENSE)

**Share files from your PC with an Atari, a BBC Micro, a Color Computer or a Norsk Data machine.**

<a href="https://github.com/RetroCoreLabs/RetroServer/releases/latest"><img src="https://raw.githubusercontent.com/RetroCoreLabs/RetroServer/main/src/docs/images/readme/button-download.svg" alt="Download" height="42"></a> <a href="#get-started"><img src="https://raw.githubusercontent.com/RetroCoreLabs/RetroServer/main/src/docs/images/readme/button-get-started.svg" alt="Get started" height="42"></a> <a href="#guides"><img src="https://raw.githubusercontent.com/RetroCoreLabs/RetroServer/main/src/docs/images/readme/button-guides.svg" alt="Guides" height="42"></a>
<!-- /front -->

RetroAdmin, the window that controls the server. Six of the eight services are running, and a machine has just read a floppy over TNFS.

![The RetroAdmin window with a card for each service of the server: TNFS, Econet, DriveWire, XMSG hub, XMSG node and X.25 switch are running.](https://raw.githubusercontent.com/RetroCoreLabs/RetroServer/main/src/docs/images/readme/overview.png)

## Which one do you need

Both. The server does the work, and the window tells it what to do.

| Program | What it is | Where it runs | Guide |
|---|---|---|---|
| [`RetroServer`](https://github.com/RetroCoreLabs/RetroServer/blob/main/src/RetroServer.Service/README.md) | The server. It answers the old machines, and can run unseen in the background | Windows, Linux and macOS, as a program or as a service; Docker | [The server](https://github.com/RetroCoreLabs/RetroServer/blob/main/src/RetroServer.Service/README.md) |
| [`RetroAdmin`](https://github.com/RetroCoreLabs/RetroServer/blob/main/src/RetroAdmin.Desktop/README.md) | The window on your desktop: switch services on, set them up, add users, see who is connected | Windows, on the same PC or another one | [RetroAdmin](https://github.com/RetroCoreLabs/RetroServer/blob/main/src/RetroAdmin.Desktop/README.md) |

## Why

An 8-bit machine with a network adapter - a FujiNet on an Atari, a Pi-based bridge on a BBC Micro - can reach files
over the network, but only in its own protocol. TNFS and Econet are what those machines speak.

RetroServer serves both from the same storage: a plain directory, a disk image, a remote share, or a mix of them at
once. The machine sees a filesystem and knows nothing about what is behind it.

## What you can do

### Turn on only what you need

Eight services, and every one is off until you say so. Here Econet and the XMSG hub are switched on, and Econet off again. No restart is needed.

![The Modules page of RetroAdmin: Econet and the XMSG hub are switched on and saved, their pages appear in the side panel, then Econet is switched off.](https://raw.githubusercontent.com/RetroCoreLabs/RetroServer/main/src/docs/images/readme/services.gif)

### Set up each service in its own page

A running service has two tabs: Settings, and Monitor for what it is doing now. Here TNFS is limited to the home network and asks for a user name, then the XMSG hub is opened.

![The TNFS settings in RetroAdmin: an address range is typed, mounts without a user name are switched off and the page is saved; then the settings and the monitor of the XMSG hub.](https://raw.githubusercontent.com/RetroCoreLabs/RetroServer/main/src/docs/images/readme/settings.gif)

### One list of users, for every machine

A user has one name and one password, whether the call comes from a BBC Micro or an Atari. Here a group gets its rights, and a new user joins it.

![The Users and groups page of RetroAdmin: the group norsk-data is made and given two rights, then the user astrid is made and put in the group.](https://raw.githubusercontent.com/RetroCoreLabs/RetroServer/main/src/docs/images/readme/users.gif)

### Decide who sees what

Every user gets a home folder, there is one folder for all, and you add others by name. [More about folders and rights](https://github.com/RetroCoreLabs/RetroServer/blob/main/src/docs/STORAGE.md).

![The Who sees what page of RetroAdmin, with a home folder for each user, a public folder, and the folder games.](https://raw.githubusercontent.com/RetroCoreLabs/RetroServer/main/src/docs/images/readme/folders.png)

### Put a Norsk Data floppy on the network

Search the [Norsk Data software archive](https://github.com/RetroCoreLabs/norskdata-software-archive) by name and press Mount. The machines on the network then read it like a disk of their own.

![The ND disk packs page of RetroAdmin: a search for COBOL in the archive, a floppy is picked and mounted, and it stands in the list of packs.](https://raw.githubusercontent.com/RetroCoreLabs/RetroServer/main/src/docs/images/readme/packs.gif)

### And more

- **Dial in with a modem:** the machine calls `ATDT host:port`, logs in, and is on a network of its own.
- **[Firewall and limits](https://github.com/RetroCoreLabs/RetroServer/blob/main/src/docs/reference.md#what-they-share)** run before anybody can log in. An audit log records security events.
- **[Statistics and logs](https://github.com/RetroCoreLabs/RetroServer/blob/main/src/docs/TELEMETRY.md)** look the same for every service, and can go to an OpenTelemetry collector.
- **[Programs of your own](https://github.com/RetroCoreLabs/RetroServer/blob/main/src/docs/XMSG-PLUGIN-SERVERS.md)** can join the Norsk Data network through the server, in any language.
- **Let an AI assistant do it:** RetroAdmin has an [MCP server](https://github.com/RetroCoreLabs/RetroServer/blob/main/src/RetroAdmin.Desktop/README.md#the-mcp-server-an-ai-assistant-or-a-script-can-do-everything-the-pages-do) inside, where everything the pages do is a tool.

## Get started

1. **Download** `RetroServer-...-win-x64.zip` from the [newest release](https://github.com/RetroCoreLabs/RetroServer/releases/latest) and unpack it in a folder of its own. Nothing is installed.
2. **Start RetroAdmin:** `RetroAdmin.Desktop.exe`. Windows may warn about an unknown program: press **More info**, then **Run anyway**.
3. **Press Start a server here.** This one runs while RetroAdmin is open; a [service](https://github.com/RetroCoreLabs/RetroServer/blob/main/src/docs/SERVICE.md) starts with the computer and runs all the time.
4. **Sign in** as `admin` with the password `retroadmin`.
5. **Open Modules,** switch on the service for your machine and press **Save**. Its page in the side panel has the folder it serves.

> [!IMPORTANT]
> **Change the password of `admin` and `SYST` first thing,** under Users and groups. Everybody can read the first one here.

| Your machine | Switch on | It connects to |
|---|---|---|
| Atari, Commodore 64 or Spectrum with a FujiNet or similar | TNFS | port 16384 |
| BBC Micro or Master with a bridge, or BeebEm | Econet | UDP port 32768 |
| Color Computer or Dragon, through an emulator's Becker port | DriveWire | TCP port 65504 |
| Norsk Data ND-100 or ND-500, real or in an emulator | XMSG hub; XMSG node and COSMOS file server for files | TCP port 5010 |
| Anything with a modem | Dial-up | TCP port 6400 |

**Linux or macOS?** The server alone is in the same [release](https://github.com/RetroCoreLabs/RetroServer/releases/latest), and [one command](https://github.com/RetroCoreLabs/RetroServer/blob/main/src/docs/SERVICE.md) makes it a service. **In a container?** [RetroServer in Docker](https://github.com/RetroCoreLabs/RetroServer/blob/main/src/docs/DOCKER.md). **From the source?** [Building RetroServer](https://github.com/RetroCoreLabs/RetroServer/blob/main/src/docs/building.md).

## How it works

![Old computers call RetroServer, each in its own protocol; RetroAdmin controls it. One list of users and one firewall stand in front of folders, disk images and other places.](https://raw.githubusercontent.com/RetroCoreLabs/RetroServer/main/src/docs/images/readme/how-it-works.svg)

**One storage namespace, two file protocols.** A file added through TNFS is visible over Econet, because both are
views of the same mounted volumes. The protocol and storage work lives in [RetroIO](https://github.com/RetroCoreLabs/RetroIO);
this repository is the **hosting** and the **administration**. [How RetroServer works](https://github.com/RetroCoreLabs/RetroServer/blob/main/src/docs/how-it-works.md) has the drawings.

## Status

Version 0.1 is the first one to download.

- **Works:** TNFS, Econet, DriveWire, the XMSG hub and node, the COSMOS file server, the X.25 switch, and dial-up with SLIP.
- **Tests:** 163 automatic tests pass here, many of them with the real window against a real server. The protocols have their own in RetroIO.
- **No automatic test plays a BBC user:** that needs a BBC Micro, a Master, or BeebEm. RetroCommander has been used as an Econet client.
- **COSMOS does not check passwords yet,** only that the user exists.
- **Not built or not proven yet:** PPP for dial-up, traffic out to the internet through the dial-up NAT (not tested), and a bridge from dial-up
  to the real LAN.

Faults and requests are welcome as [GitHub issues](https://github.com/RetroCoreLabs/RetroServer/issues).

## Guides

| You want to | Read |
|---|---|
| Know every service, port, setting and page | [Every service and setting](https://github.com/RetroCoreLabs/RetroServer/blob/main/src/docs/reference.md) |
| Run it as a service on Windows, Linux or macOS, with few rights | [RetroServer as a service](https://github.com/RetroCoreLabs/RetroServer/blob/main/src/docs/SERVICE.md) |
| Start the server by hand | [The server](https://github.com/RetroCoreLabs/RetroServer/blob/main/src/RetroServer.Service/README.md) |
| Know the window | [RetroAdmin](https://github.com/RetroCoreLabs/RetroServer/blob/main/src/RetroAdmin.Desktop/README.md) |
| Share folders, set rights, offer Norsk Data disks | [Storage: who sees what](https://github.com/RetroCoreLabs/RetroServer/blob/main/src/docs/STORAGE.md) |
| Run it in a container | [Docker](https://github.com/RetroCoreLabs/RetroServer/blob/main/src/docs/DOCKER.md) |
| Link Norsk Data machines together | [XMSG node links](https://github.com/RetroCoreLabs/RetroServer/blob/main/src/docs/XMSG-NODE-LINKS.md) |
| Write a program for that network | [XMSG programs](https://github.com/RetroCoreLabs/RetroServer/blob/main/src/docs/XMSG-PLUGIN-SERVERS.md) |
| Follow what it does | [Statistics and logs](https://github.com/RetroCoreLabs/RetroServer/blob/main/src/docs/TELEMETRY.md) |
| Understand the inside | [How it works](https://github.com/RetroCoreLabs/RetroServer/blob/main/src/docs/how-it-works.md) |
| Build it, or run the tests | [Building RetroServer](https://github.com/RetroCoreLabs/RetroServer/blob/main/src/docs/building.md) |

The [documentation site](https://retrocorelabs.github.io/RetroServer/) has the same guides.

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

## Related projects

| Project | What it is |
|---|---|
| [RetroIO](https://github.com/RetroCoreLabs/RetroIO) | The libraries with the protocols and the storage, for your own programs |
| [RetroCommander](https://github.com/RetroCoreLabs/RetroCommander) | Opens the same disks and servers as folders on your PC |
| [RetroCore](https://github.com/RetroCoreLabs/RetroCore) | Emulators of many old machines, which can connect to the server |
| [RetroX25](https://github.com/RetroCoreLabs/RetroX25) | The X.25 network the switch comes from |

## Contributing and licence

See [CONTRIBUTING.md](.github/CONTRIBUTING.md) for how to get a build running, what the code is
expected to look like, and what will get a change sent back. A security problem goes through
[SECURITY.md](.github/SECURITY.md) and never a public issue.

Most of the code up to spring 2026 was written by hand. Since then AI tools have helped with code, tests and
documentation, and for the last two years with reading scanned manuals, ROMs and chips. [How it is made](https://retrocorelabs.github.io/about/#how-it-is-made).

MIT. See [LICENSE](LICENSE).
