# Questions for Ronny (queued during the "all phases" loop)

**Next:** answer these when the loop stops. Each item says what waits on it. Items are deleted once answered.

## 4. Files in the real data folder written during a test start

While a test start of RetroServer was being checked on 2026-12-06 at about 11:12, the start was made with a wrong
variable name, so it may have used the real data folder (Documents/RetroFS). Three files there were written then:
`ratelimit-state.json`, `idp/users.json` and `idp/groups.json`. The RetroServer from item 1 uses the same folder,
so which program wrote them is not known. The server writes those files on start; whether their content changed
is not known. OneDrive keeps the earlier versions if a check is wanted.

## 5. Restart announcement on HDLC as the default

RetroServer's node can now send the XMSG restart announcement when an HDLC line comes up (off by default). On D100
today, a node that had lost its counters failed without it (the copy ended "NO ANSWER FROM REMOTE SYSTEM") and
worked with it in 2 of 2 runs. An older test from August saw the link drop after an announcement. Turn it on by
default? Waits on it: Phase 1 in PLAN-XMSG-X25.md.
