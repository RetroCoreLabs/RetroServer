# How RetroServer works

How the machines, the services, the storage and the users hang together, with drawings. Back to the [front page](https://github.com/RetroCoreLabs/RetroServer#readme).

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
[`RetroIO.Identity`](https://github.com/RetroCoreLabs/RetroIO/blob/main/src/RetroIO.Identity/README.md).
