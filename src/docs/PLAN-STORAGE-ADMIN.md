# Plan: storage, rights, COSMOS packs and archive floppies in RetroAdmin

Next: when RetroIO sends the version with the "check rights" switch, put it on the Who Sees What page.

Asked for by Ronny through the RetroIO session (2026-11-30): "the mounting and configuring needs to be
available in RetroServer backend and admin tool ... it must document everything, it must make the admin UI
beautiful and user friendly". The pages and their documentation ([STORAGE.md](STORAGE.md)) are built; what is
left is below.

## Who builds what

- **RetroIO** builds the server side: the management API endpoints, the data shapes, and the client the admin
  calls. Every setting comes with a plain-words description, which the admin shows as it is.
- **RetroServer** builds the admin pages and the documentation on top. It invents no storage behaviour; where
  something is missing, the RetroIO session is asked.

## Open

1. **Switch rights checking on per storage.** The server tells the browser whether rights are checked on a
   storage, but the setting that turns it on (CheckRights) is not in the storage settings yet. RetroIO is
   adding it (asked 2026-11-30). Then: a tick box on the Who Sees What page, the page-field test case, and the
   "Are the rights checked?" part of STORAGE.md.
2. **Look at the new pages on screen.** Who Sees What, Files and Rights, and Norsk Data Disk Packs have unit
   tests on their view models, but nobody has opened them against a running server yet.
3. **The old Mounted Volumes page** (one text line per volume) stays beside the new pages. Ronny decided on
   2026-11-30 to keep it and decide later whether a form replaces it.
