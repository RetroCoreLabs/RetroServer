# Storage: who sees what

This page explains how RetroServer decides which folders each user sees on a storage, and how to set it up
in RetroAdmin or through the management API. The rules themselves are RetroIO's; this is how to use them.

More will be added here as it is built: rights on files and folders, Norsk Data (COSMOS) packs, and mounting
a floppy from the Norsk Data software archive.

## What a storage shows its users

A storage is where the served files are kept. The list holds:

- the shared storage every server uses (a folder on this computer, or an Azure blob container);
- each mounted volume (a folder on this computer, another TNFS server, or a Norsk Data disk image);
- each Econet disc.

Each one has its own settings. For each storage you can set:

| Setting | What it does | Example | When it is empty |
|---|---|---|---|
| Every user's own folder | Where each user's home folder is. `{user}` stands for the user name. | `home/{user}`: BOB gets `home/BOB` | Users have no home folder there. TNFS shows no home; Econet keeps its own rule (the USER folder of the disc, or the disc root). |
| Folder everyone sees | A folder every user sees. TNFS shows it as `public`. | `public` | There is no public folder. |
| Other folders to show | More folders, each with the name users see and the folder it is. | name `games`, folder `shared/games` | There are none. |
| Machines that give no user name | The user a machine is treated as when it logs in with no user name, and that user's groups. | `guest`, in group `visitors` | Such a machine has no user, as before. |

With nothing set, every server shows the storage exactly as it did before these settings existed.

All folders are relative to the folder the server serves from the storage, and must stay inside it.

### What TNFS shows

A TNFS machine that mounts `/` sees its home folder, the public folder and the other folders, side by side.
FujiNet and Spectranet both move through folders, so they reach them the normal way.

### When a change takes effect

A save is used **at once** by every new TNFS mount and every new Econet login, with no restart. A machine that
is already connected keeps the folders it got until it connects again.

## Setting it up in RetroAdmin

Open **Who Sees What** in the left-hand menu.

1. Pick the storage at the top. The line under it says where the storage is kept, which servers use it, and
   whether any folders are set.
2. **Every user's own folder:** type the pattern. The green line under the box shows what it gives for the
   user BOB, so you can check it before saving.
3. **Folder everyone sees:** type the folder, or leave it empty.
4. **Other folders to show:** press **+ Add a folder** for each one, and fill in the name users see and the
   folder on the storage. **Remove** takes a row out; nothing changes on the server until you save.
5. **Machines that give no user name:** type the user, and tick their groups. The tick boxes are the groups
   on the server. A group that was saved but does not exist on the server any more is still shown, ticked,
   so a save does not lose it.
6. Press **Save**. If the server refuses, the reason is shown under the page and nothing is saved.
   **Undo changes** reads the saved settings back.

The grey text under each field is the server's own description of it, so it always matches what the server
does.

### Why a save is refused

The server checks every save and says why it refuses one:

- the home folder pattern has no `{user}`;
- a folder leaves the served folder (it has `..`, is a full path, or is a link that points outside);
- two shown folders have the same name (home and public count);
- another folder has no name or no folder;
- a group is listed twice.

## The management API

These calls need an administrator login. The full data shapes are in RetroIO's management API
documentation (`RetroIO.Management.Contracts`).

| Call | What it does |
|---|---|
| `GET api/v1/storage-folders` | Lists the storages that have these settings: id, name, where it is kept, which servers use it, and whether any folder is set. The ids are `shared`, `mount:` plus a volume id, and `econet-disc:` plus a disc number. |
| `GET api/v1/storage-folders/{id}` | Reads one storage's settings. The id has a colon in it, so it is escaped in the address (`mount%3Agames`). |
| `PUT api/v1/storage-folders/{id}` | Saves them. Answers 400 with the reason when a rule above is broken. |

The settings are kept in `appsettings.json` under `FileSystem:Folders`.
