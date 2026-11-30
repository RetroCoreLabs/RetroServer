# Plan: storage, rights, COSMOS packs and archive floppies in RetroAdmin

Next: read Ronny's notes from the review page (pictures of each new page in every theme) and change the pages.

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

1. **Ronny's look at the pages.** The screen tests (PageScreenTests) draw each new page with sample data in every
   theme. Ronny reviews the pictures and says what to change. A look against a running server comes after, if
   he wants it.
2. **The old Mounted Volumes page** (one text line per volume) stays beside the new pages. Ronny decided on
   2026-11-30 to keep it and decide later whether a form replaces it.