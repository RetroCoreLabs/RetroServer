# Plan: storage, rights, COSMOS packs and archive floppies in RetroAdmin

Next: build the floppy viewer and the folder and file picker; RetroIO's calls for both are in (a3c9550).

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
   and for a mounted pack. RetroIO's calls are in (a3c9550): the archive record, reading one file from an archive floppy or a
   mounted pack, and a mounted pack's file list.
2. **Explorer-style picker** for the folder or disk image file when adding a pack, instead of typing a path.
   Ronny decided: it shows only what is under a list of top folders kept in the server's settings, and the
   list can be edited from RetroAdmin. RetroIO's calls are in (a3c9550): browse, and read, add and remove the top folders.
3. **XMSG node: all links on at once.** Ronny (2026-11-30): Ethernet, HDLC over TCP and HDLC over a serial port can
   all be switched on together, all reaching the same ND machine (one peer system number). The XMSG Node page today
   offers one choice at a time. Waits for RetroIO to change the settings to three switches (asked 2026-11-30).
4. **The old Mounted Volumes page** (one text line per volume) stays beside the new pages. Ronny decided on
   2026-11-30 to keep it and decide later whether a form replaces it.
