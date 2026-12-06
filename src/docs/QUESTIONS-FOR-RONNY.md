# Questions for Ronny (queued during the "all phases" loop)

**Next:** answer these when the loop stops. Each item says what waits on it. Items are deleted once answered.

## 1. A RetroServer started on 2026-12-05 holds its Debug folder

`dotnet run --no-build --project RetroServer.Service` has been running since 2026-12-05 11:26. Neither this session nor
its agents started it. While it runs, a build cannot replace its DLLs, so the Debug folder now holds DLLs from two
RetroIO package builds. The 10 RetroAdmin tests that start a real RetroServer from that folder then time out.
Waits on it: a full green RetroAdmin test run for commit 2e3d93c. Choice: you close it, or you allow it to be stopped.

## 2. HDLC listener and the firewall

The node's HDLC listener (`tcp_server`) only listens on 127.0.0.1. Should the RetroIO firewall rules also cover it, so
it can later listen on other addresses? Waits on it: the Phase 5 firewall item in PLAN-XMSG-X25.md.

## 3. The old link keys `XmsgNode:Link` and `XmsgNode:HdlcMode`

The loader still reads these two old keys and turns them into the three link switches (`ApplyOldLinkChoice`).
The memory note says RetroIO is unreleased and needs no backward-compatible paths. They are not in `--help`.
Remove them, or keep them? Nothing waits on it.

## 4. Files in the real data folder written during a test start

While a test start of RetroServer was being checked on 2026-12-06 at about 11:12, the start was made with a wrong
variable name, so it may have used the real data folder (Documents/RetroFS). Three files there were written then:
`ratelimit-state.json`, `idp/users.json` and `idp/groups.json`. The RetroServer from item 1 uses the same folder,
so which program wrote them is not known. The server writes those files on start; whether their content changed
is not known. OneDrive keeps the earlier versions if a check is wanted.
