# Storage: who sees what

This page explains how RetroServer decides which folders each user sees on a storage, and how to set it up
in RetroAdmin or through the management API. The rules themselves are RetroIO's; this is how to use them.

The pictures of the pages are drawn by RetroAdmin's screen tests (PageScreenTests) with sample data in the Dark
theme. After a page changes, run the tests and copy the page's `-Dark.png` picture from `page-screens` beside the
test output into `docs/images/storage`.

It covers four things, each with its own page in RetroAdmin:

- [what a storage shows its users](#what-a-storage-shows-its-users) (Who Sees What);
- [rights on files and folders, and friends](#rights-on-files-and-folders) (Files and Rights);
- [Norsk Data disk packs](#norsk-data-disk-packs) (Norsk Data Disk Packs);
- [mounting a floppy from the Norsk Data archive](#mounting-a-floppy-from-the-norsk-data-archive), on the same page.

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
| Check rights on this storage | Whether the servers check file and folder rights here. See [Are the rights checked?](#are-the-rights-checked). | on | Off: rights are kept and shown, but every user may do everything. |
| Machines that give no user name | The user a machine is treated as when it logs in with no user name, and that user's groups. | `guest`, in group `visitors` | Such a machine has no user, as before. |

With nothing set, every server shows the storage exactly as it did before these settings existed.

All folders are relative to the folder the server serves from the storage, and must stay inside it.

### What TNFS shows

A TNFS machine that mounts `/` sees its home folder, the public folder and the other folders, side by side.
FujiNet and Spectranet both move through folders, so they reach them the normal way.

### When a change takes effect

A save is used **at once** by every new TNFS mount and every new Econet login, with no restart. A machine that
is already connected keeps the folders it got until it connects again.

### One root folder for every file server

The shared storage can have one **root folder**, set at the top of its Storage Folders page. Under it every user has
their own folders, and one folder is seen by everybody:

- `users/NAME/econet`: Acorn files; the Econet home of that user.
- `users/NAME/cosmos`: Norsk Data files; the COSMOS file server's first pack for that user.
- `users/NAME/tnfs`: Atari and Spectrum files.
- `users/NAME/shared`: seen by every protocol.
- `public`: seen by everyone.

Empty means each server keeps its own folder, as before. A server whose own folder is set on the command line or in
appsettings.json, an Econet server with its own discs, and a COSMOS file server with its own single folder keep
theirs. The root is used after a restart.

Files already in the old folders are not moved by setting the root. Press **Dry run** to see every move the server
would make, then **Move files**. Nothing is overwritten, disk images are not touched, and the shared Econet USER
folder stays where it is. Restart the server afterwards.

An Econet user with no home folder of their own now gets `users/NAME/econet`, made at their first login, with or
without a root.

How the folders show on each server (RetroIO 9ca571b):

- **Econet** shows the user's `users/NAME/shared` as `$.SHARED`, when the root is on one disc. A disc that is a
  folder (on this computer, TNFS, FTP or SFTP) gives each user `users/NAME/econet`, at login and at `*SDISC`. A disc
  that is a Norsk Data disk image keeps the USER folder or the disc root.
- **COSMOS** shows `users/NAME/shared` as a user called `(SHARED)`.
- A real top folder or user called SHARED is then hidden.

### File names in public and shared folders

When the root is set, a file in `public` or in a `users/NAME/shared` folder must have a name every machine can use: a
name of at most 10 characters, a type of at most 4, only A-Z, a-z, 0-9, `-` and `_`, one dot, and no two names that
differ only in capitals. A name that breaks the rule is refused (Econet error CC, COSMOS bad name, TNFS name too long
or not allowed). Econet shows `NAME.TYPE` as `NAME/TYPE`. RetroIO's documentation, storage/name-rules.md, has the
full rule.

### Renaming a user

On the Users page, pick the user, type the new name next to **Rename** and press it. The server renames the user,
moves `users/OLD` to `users/NEW`, and changes the owner of the user's files on every storage. It also moves the
user's top folder OLD to NEW in every COSMOS pack that is a folder (a pack that is a disk image is not changed), and
changes OLD to NEW in the user's saved Econet home and library folders, only where a part of the path is exactly the
old name, in capitals or not (RetroIO a4826b9). The page then says how
many folders were moved and owners changed, and lists anything it could not change, with the reason. A name another
user already has is refused.

## Setting it up in RetroAdmin

Open **Who Sees What** in the left-hand menu.

![The Who Sees What page: a storage chosen, with its home folder pattern, public folder, two other folders and the rights switch.](images/storage/who-sees-what.png)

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

## Rights on files and folders

Every file and folder has an **owner** and three **levels** of rights:

| Level | Who it is |
|---|---|
| Owner | The user who created it. For a file from before rights existed: the user whose home folder it is in. |
| Friends | Users on the owner's friend list. |
| Everybody else | Every other user. |

Each level is any of five rights:

| Letter | Right | What it allows |
|---|---|---|
| R | Read | Read the file. |
| W | Write | Change and overwrite it. |
| A | Append | Add to the end only. |
| C | Common | Several users may have the file open at once. Kept and shown; not checked yet. |
| D | Directory | Create, delete, rename, and change the rights. |

A **locked** file or folder cannot be deleted, renamed or saved over by anyone but an administrator, whatever the
letters say.

In short form the rights are written owner / friends / everybody else, with `L` at the end when locked:
`RWACD/RWA/R L`. A dash is a level with no rights.

### Two ways rights work

Which way a file uses depends on where it is. The Files and Rights page says which one, in blue under the file name.

- **Norsk Data** (a file on a SINTRAN disk image or a COSMOS pack): a user is the owner, a friend of the owner, or
  everybody else, and gets that **one** level only, as SINTRAN does. There are no extra grants here.
- **Owner, everybody else and grants** (every other storage: Econet, TNFS and the rest): the file also has any
  number of **grants**, each giving one user or one group some letters. A user gets the owner letters if they own
  the file, the letters of every grant naming them or one of their groups, and the everybody-else letters, **all
  added together**. Friends of the owner still get the friend letters.

Example: a file on Econet is RWACD/-/R with a grant group games-club: RW. CARL, in games-club, may read and
write; ALICE, in no group, may only read.

### Where the rights come from

- **Set here:** rights an administrator has set on that file or folder.
- **Acorn (Econet):** an Econet file's own owner and public access is shown as owner and everybody-else rights.
  Its L flag is the lock.
- **SINTRAN disk image:** a file on a Norsk Data disk image keeps its rights in the image (own, friend and public).
  A save writes them into the image. The image has no place for the lock, so it is not kept, and the owner is always
  the user whose folder holds the file: naming another owner is refused with the reason.
- **Nothing set:** the SINTRAN defaults for a new file are shown, `RWACD/RWA/R`.

### Are the rights checked?

Each storage has a switch, **Check rights on this storage**. It is on the Who Sees What page with the storage's other
settings, and at the top of the Files and Rights browser. A change is used by the running servers at once.

The switch is **on** unless somebody switched it off on purpose. A storage or disc saved off by an older version is
checked anyway: the old setting is ignored. When the switch is turned off in RetroAdmin, the server saves both that it is off and that this was chosen
(RetroIO 9ca571b). In a settings file, rights are off only with `CheckRights` false **and** `CheckRightsChosen` true.

- **Off:** the rights are kept and shown, but every user may do everything, as before rights existed.
- **On:** the servers check them. A file with no rights of its own gets the SINTRAN defaults (everybody else read;
  friends read, write and append; the owner everything), the owner of a new file is the user who made it, and
  administrators always pass.

### Friends

A user has up to **eight friends**. A friend is a user or a **group**: a group makes every member a friend and
takes one of the eight places. Each friend has their own letters (empty means `RWA`). In a file, a friend gets
the file's friend level, cut down to their own letters: if the file's friend level is `RWA` and BOB has given
ALICE only `R`, ALICE may only read.

SINTRAN's own friend lists (inside a disk image) work the same way, with the same limit of eight, but hold users
only: a group is refused there with the reason.

### Using the Files and Rights page

![The Files and Rights page: a folder listed on the left, and the rights of one locked file with the owner's friends on the right.](images/storage/files-and-rights.png)

1. Pick a storage at the top of the left side. Tick or untick **Check rights on this storage**; the line under it
   says what that means now.
2. Move through the folders: double-click a folder (or pick it and press **Open folder**) to go in, **Up** to go
   back. Each line shows the name, the owner and the rights in short form.
3. Pick a file or folder. The right side shows where its rights come from, its owner, a row of tick boxes for each
   level, and the lock.
4. Change them and press **Save rights**. **Undo changes** reads them back. Saved rights reach the running COSMOS
   and Econet file servers the next time the file is opened, with no restart. COSMOS disk packs are in the storage
   list too, and their rights are changed here the same way.
5. On a storage that is not Norsk Data, the card **Rights for named users and groups** lists the grants. Pick a
   user or a group and press **Add**, tick its letters, and press **Save rights**; **Remove** takes a grant away
   (also kept by **Save rights**). On a Norsk Data file the card is not shown.
6. When the owner is a user on this server, their friends are listed under the rights. Pick a user or a group,
   type the letters (or leave `RWA`), and press **Add**. **Remove** takes a friend off. A ninth friend is refused.

## Norsk Data disk packs

The Norsk Data file server (COSMOS `*FA-SERVER`, on the XMSG Node) offers one or more **disk packs**. A machine
names the pack before the user: `(PACK-TWO:BOB)FILE:SYMB`. With no pack name, as in `(BOB)FILE:SYMB`, it gets the
**default pack**, the first in the list. `(PACK-ONE:BOB)` and `(PACK-TWO:BOB)` are the same user BOB, in two
places.

A pack is one of:

| Kind | What it is | Read-only? |
|---|---|---|
| The file server's own storage | The storage set on the XMSG Node page. Named PACK-ONE unless renamed. | Your choice |
| A folder on the server computer | A folder holding one folder per SINTRAN user. Needs a name. | Your choice (writable by default) |
| A disk image on the server computer | A SINTRAN disk image (`.img`, floppy or hard disk). Takes the name written in it. | Your choice (read-only by default) |
| A packed disk image | A `.img.gz` file, unpacked once and kept. | Always |
| A floppy from the archive | An image from the Norsk Data software archive, downloaded once and kept. | Always |

Packed images and archive floppies are unpacked into the image unpack folder, set on the XMSG Node page (empty: a
folder inside the XMSG data folder).

For each pack you can set:

- **Read-only:** machines can read it, but every write, create, delete or rename is refused.
- **Known users only:** on, only users in the server's user list get in. Off, any user name the pack has a folder
  for gets in. Passwords are not checked yet.
- **The name:** rename a pack whose own name is taken. For example, an image that says PACK-ONE when PACK-ONE is
  already in use can be mounted as P-ONE.

Every change applies at once. Packs are kept after a restart, except changes to the file server's own storage pack,
which last until the server stops; change the storage on the XMSG Node page to keep those.

The page shows a message instead of the packs when the Norsk Data file server is switched off; switch it on, on
the XMSG Node page.

### Using the Norsk Data Disk Packs page

![The Norsk Data Disk Packs page: three packs with one chosen, an archive search with two floppies of the same name, and the form to add a pack.](images/storage/norsk-data-disk-packs.png)

1. The list on the left shows each pack with where it comes from and its state. Pick one.
2. Tick or untick **Read-only** and **Known users only**; each takes effect straight away.
3. To rename it, type the new name and press **Rename**.
4. To stop offering it, press **Remove this pack...** and then **Yes, remove it**. Its files are not deleted, and
   it can be added again.
5. To add a pack from the server computer, use the box at the bottom: choose a disk image file or a folder, give the
   path, a name if needed, and press **Add pack**. Instead of typing the path, press **Browse...** (see below).

### Picking a folder or a disk image on the server computer

![The picker open on a folder of floppy images, one chosen, with Use this file, Open and Cancel.](images/storage/server-file-picker.png)

**Browse...** opens a picker like Explorer, showing the disk of the computer RetroServer runs on (not the one RetroAdmin
runs on, when they differ). Double-click a folder to go in, **Up** to go back; double-click a disk image, or pick it and
press **Use this file**, to put its path in the box. When adding a folder, open it and press **Use this folder**.
Images are the files ending .img, .img.gz, .ndfs and .dsk.

The picker only shows what is under the **allowed top folders**, so an administrator login cannot list every file on
that computer. At the start the list holds RetroServer's own data folder. Open **Allowed top folders** at the bottom
of the picker to add one (type its full path, for example `D:\nd`, and press **Allow**) or remove one. The list is
kept by the server, and the same calls are open to scripts and AI assistants through RetroAdmin's MCP server
(`admin_browse_host_folder`, `admin_add_host_folder_root` and the others).

## Mounting a floppy from the Norsk Data archive

The [Norsk Data software archive](https://github.com/RetroCoreLabs/norskdata-software-archive) holds 1140 floppy
images. Many share a name, so each is known by its MD5 checksum.

1. Open **Norsk Data Disk Packs** in RetroAdmin.
2. In **Mount a floppy from the Norsk Data archive**, type part of a pack name, an image name or a product number
   (for example `COBOL`, or `ND-250306`) and press **Search** or Enter.
3. Each result shows the pack name in bold (or the image name, when the archive lists no pack name), and under it
   the image name, the product number, the size, the kind of disk and the archive's id. Use these to tell two
   floppies with the same name apart.
4. Pick one. Leave **Pack name** empty to use the name written in the image, or type another when that name is
   taken. Tick **Known users only** if only the server's users should get in.
5. Press **Mount**. The floppy is downloaded once, kept, and appears in the pack list, read-only.

## The management API for rights, friends, packs and the archive

These calls need an administrator login. The full data shapes are in RetroIO's management API documentation
(`RetroIO.Management.Contracts`).

| Call | What it does |
|---|---|
| `GET api/v1/rights/{storageId}?path=folder` | Lists a folder's files and folders with owner and short rights, whether rights are checked, and which way rights work there (Model). Empty path: the top. |
| `GET api/v1/rights/{storageId}/entry?path=entry` | Reads one entry's owner, three levels, lock, where they come from, which way rights work (Model), and its grants. |
| `PUT api/v1/rights/{storageId}/entry?path=entry` | Saves them. Grants left out keep the stored ones, an empty list removes them all. 400 for bad letters, an unknown owner or a bad grant, 404 for an unknown storage or entry, 409 for an owner a SINTRAN disk image cannot hold or grants on a Norsk Data file. |
| `GET api/v1/users/{userId}/friends` | Lists a user's friends with their letters. |
| `PUT api/v1/users/{userId}/friends/{friendId}` | Adds a friend (a user id or a group id) or changes their letters. 400 for a ninth friend, or a friend who is neither a user nor a group, or is the user. |
| `DELETE api/v1/users/{userId}/friends/{friendId}` | Takes a friend off. |
| `GET api/v1/cosmos-packs` | Lists the packs, default first. 404 when the Norsk Data file server is off. |
| `POST api/v1/cosmos-packs` | Adds a folder, a disk image or an archive floppy. 409 name taken, 404 unknown archive checksum, 400 cannot open. |
| `DELETE api/v1/cosmos-packs/{name}` | Stops offering a pack. |
| `PUT api/v1/cosmos-packs/{name}/name` | Renames a pack. 409 name taken. |
| `PUT api/v1/cosmos-packs/{name}/read-only` | Read-only on or off. 400 when a packed or archive image is made writable. |
| `PUT api/v1/cosmos-packs/{name}/security` | Known users only, on or off. |
| `GET api/v1/archive/search?text=` | Searches the archive: checksum, id, pack name, image name, product, size and kind of each image. 502 when the archive cannot be read. |
| `POST api/v1/archive/{md5}/mount` | Mounts an archive floppy as a read-only pack. 404 unknown checksum, 409 name taken. |
