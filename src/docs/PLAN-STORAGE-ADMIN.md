# Plan: storage, rights, COSMOS packs and archive floppies in RetroAdmin

Next: build the floppy viewer when RetroIO sends the archive record and read-a-file calls.

Asked for by Ronny through the RetroIO session (2026-11-30): "the mounting and configuring needs to be
available in RetroServer backend and admin tool ... it must document everything, it must make the admin UI
beautiful and user friendly". The first pages and their documentation ([STORAGE.md](STORAGE.md)) are built.
What is left comes from Ronny's review of the page pictures (2026-11-30) and his decisions on it.

## Who builds what

- **RetroIO** builds the server side: the management API endpoints, the data shapes, and the client the admin
  calls. Every setting comes with a plain-words description, which the admin shows as it is.
- **RetroServer** builds the admin pages and the documentation on top. It invents no storage behaviour; where
  something is missing, the RetroIO session is asked.

## Open

1. **Floppy viewer, inside RetroAdmin** (Ronny: "before mounting have the option to select a floppy and view
   its metadata ... browse files, view them - all that we can do in the web page"). The web page is the
   norskdata-software-archive catalogue: details, user list, file list with types, sizes, dates and program
   checksum marks, hex view, text view, saving a file, label photos. For an archive floppy before mounting,
   and for a mounted pack. Waits for RetroIO: the full archive record, and reading one file from an archive
   floppy or a mounted pack (asked 2026-11-30).
2. **Explorer-style picker** for the folder or disk image file when adding a pack, instead of typing a path.
   Ronny decided: it shows only what is under a list of top folders kept in the server's settings, and the
   list can be edited from RetroAdmin. Waits for RetroIO's browse call and the settings for the list.
3. **Rights that differ per system.** Ronny decided:
   - Norsk Data (COSMOS) storages: owner, friend and everybody else, with the friend list. A friend line may
     name a user or a group; a group counts as one of the 8. A SINTRAN disk image's own lists hold users only.
   - Econet, TNFS and the rest: owner and everybody else, plus any number of grants per file or folder, each
     "this user or this group gets these letters". No friend list.
   The Files and Rights page shows the model the storage uses. RetroIO's package now carries the fields
   (FileRightsDto Model and Grants; FriendDto Kind, GroupId and GroupName), and two tests are RED until the page
   shows them: EveryFieldOf_FileRightsDto_IsOnItsPage and EveryFieldOf_FriendDto_IsOnItsPage.
4. **The old Mounted Volumes page** (one text line per volume) stays beside the new pages. Ronny decided on
   2026-11-30 to keep it and decide later whether a form replaces it.
