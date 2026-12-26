# Known problems in RetroServer and RetroAdmin

How an entry is closed: a test that fails first, then the fix, then the entry is deleted from this file; the commit
message of the fix says what was wrong. Problems in the protocols and the management API belong in RetroIO's
`src/BUGS.md`.

## Open

| Id | Where | What |
|---|---|---|
| B1 | `tests/RetroAdmin.Desktop.Tests`, the whole suite in one run (2026-12-26, measured 3 runs) | Three full runs on 2026-12-26 each had ONE failure, a different test each time, and each of those tests passed when its fixture was run alone (the storage fixture 3 runs of 3): `X25Monitor_ShowsThePorts_AndACallMadeThroughTheSwitch` ("the Settings test left the switch running" was false), `DiskPacks_AddEditRemove_TheFileServerFollowsAtOnce` (a 30 s wait ran out; its message was not kept), and `TnfsRequests_DrawsItsLine` (Avalonia's headless start-up threw "The calling thread cannot access this object because a different thread owns it" in `HeadlessUnitTestSession.EnsureIsolatedApplication`). Not found yet whether these come from the live tests added that day (they start real servers and windows), from the test helpers that wait on HTTP calls with `GetAwaiter().GetResult()` on the UI thread, or from something older. Next step: keep every failure's text from full runs and compare. |
