# XMSG programs on RetroServer

RetroServer is an XMSG machine: it has its own XMSG node, with a system number, links to SINTRAN machines (the
Ethernet hub, HDLC lines), and a **program port** that separate programs connect to over **TCP, with gRPC and
protobuf**. A program on that port is an XMSG server or client exactly as a task on a SINTRAN machine is: it opens
ports, claims names, sends and receives. SINTRAN machines see it as a task on RetroServer.

**This page is the overview. The details live in RetroIO**, next to the code and the contract:

| What | Where, in the RetroIO repository |
|---|---|
| Writing a program, step by step, settings, testing | `src/docfx/xmsg/programs-guide.md` |
| **A program in any language** (Python, Go, Java, C++, C, Node, Rust): where the `.proto` file is, how to make the code (the "SDK") from it, a whole Python client | `src/docfx/xmsg/other-languages.md` |
| Every message and number on the connection | `src/docfx/xmsg/protocol-reference.md` |
| The contract itself | `src/RetroIO.Protocols.Xmsg.Plugins.Contracts/src/xmsg_plugin.proto`, also in that NuGet package under `proto/` |
| Log lines from programs | `src/docfx/xmsg/logging.md` |
| How the contract changes without breaking programs | `src/docfx/xmsg/versioning.md` |
| The C# client library | `RetroIO.Protocols.Xmsg.Plugins.Client` |
| A complete small program (server XECHO and client XPING) | `src/tools/RetroIO.Tools.XmsgEcho` (`xmsg-echo`) |
| Known limits of the node | `src/BUGS.md` |

The same pages are on the RetroIO documentation site, section "XMSG programs".

## Switching it on

In `xmsgnode-config.json` in RetroServer's data folder (RetroAdmin's XMSG node page edits the same file):

| Key | What it does | Default |
|---|---|---|
| `Enabled` | Runs the node | `false` |
| `SystemNumber`, `PeerSystemNumber` | RetroServer's own XMSG number, and the machine it talks to | none, both required |
| `ProgramBindAddress`, `ProgramPort` | Where programs connect. Anything but `127.0.0.1` only with `ProgramTlsEnabled` and RetroServer users | `127.0.0.1`, `5011` |
| `ProgramTlsEnabled` | TLS on the program port, with `TlsCertificatePath` / `TlsCertificatePassword` (a `.pfx` file). A program from another computer must then log in with a RetroServer user that has the console right (`Hello.user`, `Hello.password`; `PluginConnection.CreateChannel` + `ConnectAsync` with user and password in RetroIO). The node logs its certificate's SHA-256 thumbprint at start, for a program to pin | `false` |
| `ProgramToken` | The secret every program must send; empty means any program that reaches the port may connect | empty |
| `ProgramLogMinimum` | The lowest level of program log line kept | `Information` |

The full list of the node's keys, links included: RetroIO `src/docfx/xmsg/programs-guide.md`, section 1.

**RetroServer keeps no settings for programs** (Ronny, 2026-11-10). A program says what it needs when it connects:
the name to claim, the seats, the ports. The token is the only thing the two agree on; the program keeps it in its
own settings file, never on its command line.

## What a program is, and what it is not

```mermaid
flowchart LR
    subgraph M["XMSG machines"]
        D100["D100 (emulator or real)"]
        D102["D102 (emulator or real)"]
    end

    subgraph RS["RetroServer"]
        HUB["Ethernet hub"]
        NODE["XMSG node<br/>(own system number)"]
        PH["program port<br/>TCP, gRPC + protobuf"]
        BUILTIN["built-in servers<br/>*TADADM, *FA-SERVER"]
    end

    subgraph P["Programs (own processes, any language)"]
        ECHO["xmsg-echo<br/>(C#, RetroIO)"]
        CHAT["chat server and client<br/>(ndchat, a separate product)"]
        OTHER["your program<br/>(Python, Go, Java, C++ ...)"]
    end

    D100 -->|"Ethernet over TCP"| HUB
    D102 -->|"HDLC"| NODE
    HUB --- NODE
    NODE --- BUILTIN
    NODE --- PH
    PH <-->|"one gRPC stream each"| ECHO
    PH <-->|"one gRPC stream each"| CHAT
    PH <-->|"one gRPC stream each"| OTHER

    classDef app  fill:#2196F3,stroke:#1565C0,stroke-width:2px,color:#fff
    classDef core fill:#009688,stroke:#00695C,stroke-width:2px,color:#fff
    classDef ok   fill:#4CAF50,stroke:#2E7D32,stroke-width:2px,color:#fff

    class D100,D102 app
    class HUB,NODE,PH,BUILTIN core
    class ECHO,CHAT,OTHER ok
```

- **A program runs as its own process** and dials RetroServer. Several programs connect at once, each on its own
  stream.
- **An emulator is never a program on this port.** nd100x, RetroCore and real machines are XMSG machines of their
  own and reach RetroServer over the hub or an HDLC line.
- **A product built this way stays outside RetroServer and RetroIO.** The chat (server, client, monitor) is such a
  product: it lives in the ndchat repository and plugs in over this port. RetroServer and RetroIO hold no code for
  any one program.

## What is built in, and what is a program

The line is drawn by what the code needs, not by how big it is:

- **Built in**, set up in RetroServer's own settings: the file server (`*FA-SERVER`), terminal logins from
  SINTRAN (`*TADADM`) and the login console. They are the node itself to the ND machines, or they need the
  node's own users, route table or terminal gateway.
- **A program on this port**: anything that only needs to open ports and send letters. xmsg-echo, the chat
  (ndchat), and `xmsg-sync` (file sync, push, pull and the remote batch letter to `*XFTRA`, in RetroIO
  `src/tools/RetroIO.Tools.XmsgSync`) are programs. They are clients run for a person, with that person's
  settings (which folder, which SINTRAN user, which machine), and a long transfer must not run on the node's
  one working thread.
- **No separate terminal client.** The old xmsgrunner `client` mode (CONNECT-TO a SINTRAN machine) is not
  carried over: the login console already does that job (`connect N` or `connect NAME` after a RetroServer
  login), and any telnet program is its client.

The old xmsgrunner programs (RetroXmsg) had to be standalone because each owned its own link and so had to keep
its own datagram sequence and link seed across restarts. On this port the node keeps all of that.

## Why not a DLL, why not raw frames

**Not a DLL loaded from the config.** A DLL runs inside RetroServer. A crash or a hang in it stops the node's
single working thread, and with it every link to every machine. It also ties the program to C# and to
RetroServer's build.

**Not raw XMSG frames to the program.** If a program got raw frames, every program would have to get the hard
rules right on its own:
- choosing sequence numbers;
- acknowledgements;
- spotting a resent request and sending the same answer again;
- answering a closed port with an error.

Those rules would then exist once per program, each copy a little different. That is the mistake this project
has paid for before.

**So the boundary sits where SINTRAN puts it for its own tasks.** A SINTRAN program never sees frames. It opens a
port, claims a name, receives a letter, reads it, sends an answer and closes the port. A program on RetroServer
gets exactly that, one request per XMSG call, and RetroServer keeps every wire rule in one place.

## Who does what

| RetroServer (the node) | The program |
|---|---|
| Links, the hub, HDLC lines | Nothing about links |
| Acknowledgements, sequence numbers per machine, saved state | Nothing about sequence numbers |
| Recovery when a machine's sequence is out of step | |
| Resending, spotting resent requests | |
| The error for a closed port | |
| The name table: a program's name shows in LIST-NAMES and `list servers` | Chooses its name and seat count |
| Port numbers and magic numbers (the address SINTRAN uses for a port) | Uses the numbers it is given |
| | Reads what arrived, decides the answer, sends it |

Where the node does not yet do one of these the way SINTRAN does (for example resending its own unanswered
messages), RetroIO `src/BUGS.md` says so.

## Life of a connection

- **The node's state lives on one thread, with no locks.** gRPC runs on its own threads, which only queue requests;
  the node's pump thread carries them out. A slow program only delays itself.
- **When the stream ends, RetroServer releases everything the program held**: its ports and its names. New letters
  to its name then get the error a SINTRAN machine gives for a name that is not there. A program that comes back
  connects and claims its name again; conversations from before are gone, as when a SINTRAN server program is
  restarted.
- **The node acknowledges a frame before the program sees it**, so a slow program does not make a machine resend.

## Still open

- **How long a SINTRAN client waits for an answer.** Not measured; it decides a sensible time limit for programs.
- **Programs on another computer** (built in RetroIO, 2026-12-09, waits for the next RetroIO package): with
  `ProgramTlsEnabled` and `ProgramBindAddress` such as `0.0.0.0`, a program connects over TLS and logs in with a
  RetroServer user; one on this computer needs no login. Example program side:
  `PluginConnection.CreateChannel("https://server.example:5011", pin)` then
  `PluginConnection.ConnectAsync(channel, "sync", "1.0", token, user, password)`.
- **Admin UI:** a page listing the connected programs, their names, seats, ports and counters.
- **A program in a language other than C# and Python, run against RetroServer.** The commands for Go, Java and
  C++ in RetroIO's `other-languages.md` are each language's standard tools, not yet run against this contract.
