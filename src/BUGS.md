# Known problems in RetroServer and RetroAdmin

How an entry is closed: a test that fails first, then the fix, then the entry is deleted from this file; the commit
message of the fix says what was wrong. Problems in the protocols and the management API belong in RetroIO's
`src/BUGS.md`.

## Open

| Id | Where | What |
|---|---|---|
| B1 | RetroAdmin, Modules page and side panel: the XMSG node on a fresh install (2026-12-25, measured) | The XMSG node cannot be switched on from RetroAdmin on a fresh install. Its own and its peer's system numbers are 0 there, and the server refuses to switch it on: "The node needs its own system number and the peer's before it can be switched on." The numbers are set on the XMSG node Settings page, but RetroAdmin shows that page only while the node is on (`MainWindowViewModel.OnModulesSaved`, Ronny's rule of 2026-12-02 that a module that is off has no pages). So the person can only set them through the API. The same shape as the X.25 switch problem fixed in RetroIO 8498aa2d. Ronny decides the way out: show a switched-off module's Settings page, ask for the numbers on the Modules page, or give the node numbers of its own. `LiveServerWindowTests.ModulesPage_EveryModule_OnAndOff_IsWhatTheServerDoes` stays red on it; it then sets the numbers through the API so the rest is still checked. |
