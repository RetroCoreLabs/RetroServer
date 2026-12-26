# Known problems in RetroServer and RetroAdmin

How an entry is closed: a test that fails first, then the fix, then the entry is deleted from this file; the commit
message of the fix says what was wrong. Problems in the protocols and the management API belong in RetroIO's
`src/BUGS.md`.

## Open

| Id | Where | What |
|---|---|---|
| B1 | `tests/RetroAdmin.Desktop.Tests`, the whole suite in one run (2026-12-26, measured 3 runs) | Three full runs on 2026-12-26 each had ONE failure, a different test each time, and each of those tests passed when its fixture was run alone (the storage fixture 3 runs of 3): `X25Monitor_ShowsThePorts_AndACallMadeThroughTheSwitch` ("the Settings test left the switch running" was false), `DiskPacks_AddEditRemove_TheFileServerFollowsAtOnce` (a 30 s wait ran out; its message was not kept), and `TnfsRequests_DrawsItsLine` (Avalonia's headless start-up threw "The calling thread cannot access this object because a different thread owns it" in `HeadlessUnitTestSession.EnsureIsolatedApplication`). Not found yet whether these come from the live tests added that day (they start real servers and windows), from the test helpers that wait on HTTP calls with `GetAwaiter().GetResult()` on the UI thread, or from something older. FOUND AND FIXED 2026-12-26, one cause: the set-up failure "no free port found in 50 tries" (seen in run 2 that day, three tests of one fixture at once). Windows hands out TCP ports one after another, one counter for the whole PC, and blocks UDP in whole ranges of 100 (49152-52646 on this PC); the test picked a TCP port and checked it for UDP, so once the counter walked into a blocked range every pick failed. `LiveServer.FreePort` now asks UDP for the port and checks TCP. After that, 5 full runs in a row: 156 of 156 each, with a RetroIO test run loading the PC during the first. STILL OPEN: the 30 s sign-in waits and the "different thread owns it" start-up error did not come back in those 5 runs, and their cause is NOT found. Next step: when one comes back, keep its full text and the server's log. |
