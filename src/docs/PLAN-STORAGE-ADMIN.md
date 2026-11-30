# Plan: storage, rights, COSMOS packs and archive floppies in RetroAdmin

Next: wait for RetroIO security step 3 (rights) in the local feed, then build the file browser with rights.

Asked for by Ronny through the RetroIO session (2026-11-30): "the mounting and configuring needs to be
available in RetroServer backend and admin tool ... it must document everything, it must make the admin UI
beautiful and user friendly".

## Who builds what

- **RetroIO** builds the server side: the management API endpoints, the data shapes the admin sends and
  receives, and the client the admin calls (RetroIO plan item 3). Every setting comes with a plain-words
  description in that data, and the admin shows that text rather than writing its own.
- **RetroServer** builds the admin pages and all the documentation on top of what RetroIO delivers. It invents
  no storage behaviour. Where something is missing, the RetroIO session is asked.

RetroIO delivers in this order: storage settings (its security step 2), rights (step 3), then COSMOS packs,
disk images and the archive (step 4). Each page below starts when its part is in the local package feed.

## Pages to build

Every page uses plain words only: no setting key, class name or file name appears on screen unless the user
must type it somewhere.

1. **File browser with rights.** Browse any storage. Picking a file or folder shows its owner, its friend and
   its other rights as tick boxes (read, write, append, common, directory) plus the lock, and lets you change
   them. The page also says how Acorn's owner and public rights, and SINTRAN's friend lists (up to 8 friends
   per user), show up there.
2. **COSMOS packs.** A list of the packs the Norsk Data file server offers, PACK-ONE by default. For each pack:
   - where it comes from: a folder or a disk image file;
   - read-only or read/write (images start as read-only);
   - the name machines see, with a box to give it another name when its own name is taken;
   - security on (user and password checked against this server's users) or off (everyone sees everything).
   Add, remove and rename, with a plain warning before removal.
3. **Norsk Data floppy archive.** A search box over the archive of 1140 floppies (name, product, pack name).
   The results show name, product, size and kind of disk; pick one and press Mount to add it as a pack.
   Two floppies can share a name, so the list also shows what tells them apart.
   Measured in `catalog/index.json` (2026-11-30): 1140 entries; each has an id (`img-` plus 12 hex digits),
   a pack name, an image name, a label, a product number, tags and the directory listing. 142 pack names
   repeat, some entries have no pack name, and 674 have a product number. Size and kind of disk are not in
   the index; they are in `catalog/floppies.json`. So the results show pack name, image name and product,
   with the id as the tie-breaker. Agreed with RetroIO (2026-11-30): each result carries the full MD5 (the
   key, and the folder name under `images/`), the id, pack name (may be empty), image name, product, and size
   and kind of disk read from `floppies.json`. Mounting is by MD5.

Still to ask Ronny: should the old **Mounted Volumes** page (one text line per volume) stay beside the new
**Who Sees What** page ([STORAGE.md](STORAGE.md)), or be replaced? It stays until he answers.

## Documentation to write

- `docs/STORAGE.md` (the storage settings part is written): add how rights work, COSMOS packs, and a
  step-by-step "mount a floppy from the archive" with screenshots of the pages.
- The endpoints: a table of each one with what it does, pointing at RetroIO's API documentation for the full
  shapes rather than copying them.
- The RetroAdmin README and the root README "What it does" tables get the new pages and settings.

## Tests

- For each page, unit tests on its view model: loading the settings, a change being sent, and a refused change
  showing the server's message.
- `EverySettingHasAPageFieldTests` extended so every new setting RetroIO exposes has a field on a page.
