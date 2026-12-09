# XMSG node: links to Norsk Data machines

RetroServer's XMSG node reaches Norsk Data machines over links. Every link meets the same node: one system number,
one file server, one TAD terminal server. A datagram from one machine to another machine the node has a line to is
passed on to it, so RetroServer can sit between two machines as a relay.

The settings are in `xmsgnode-config.json` in the data folder, `--XmsgNode:<key>` on the command line, and the
XMSG node page of RetroAdmin. `RetroServer --help` lists them all.

## The kinds of link

| Link | Settings | Who opens it | How many |
|---|---|---|---|
| Ethernet (the XMSG hub, TCP) | `EthernetEnabled`, `Ethernet` | The node joins the hub | One hub; every machine on it |
| One HDLC line over TCP | `HdlcTcpEnabled`, `HdlcTcpMode`, `HdlcHost`, `HdlcPort` | `tcp_client`: the node dials. `tcp_server`: machines dial in to `HdlcPort` | One dial-out, or a listener for any machine |
| The list of HDLC lines over TCP | `HdlcLinks` (with `HdlcPort`, `HdlcMaxLines`, `HdlcIdleSeconds` for dial-in) | Each entry says: the machine dials in, or the node dials out | Any number of both kinds at once |
| One HDLC line on a serial port | `HdlcSerialEnabled`, `SerialPort`, `SerialSpeed` | A cable | One |

X.25 is not a link of the XMSG node. It is planned separately (Phase G of `PLAN-XMSG-X25.md`).

## The list of HDLC lines (`HdlcLinks`)

Entries are separated by commas. Each entry is one of:

| Entry | What happens |
|---|---|
| `in MACHINE` | Machine number `MACHINE` dials in to the node's HDLC port (`HdlcPort`, on this computer only). |
| `out MACHINE HOST:PORT` | The node dials out to `HOST:PORT`, where machine `MACHINE` waits. If the line closes, or the machine is not up yet, the node dials again every few seconds. |
| `out MACHINE HOST:PORT plain` | The same. The last word is the link security; `plain` is the default. |

Rules:

- Once any `in` entry is given, only the listed machines may dial in. A caller whose link names another machine
  number is closed, and the log says so.
- A dialled line whose link names a machine other than the one in its entry is closed, and the log says so.
- A machine may appear only once in the list.
- An IPv6 host is written in brackets: `out 103 [::1]:10362`.
- A list that cannot be read stops the node at start, with the reason in the log. The management API refuses to
  save it.

### Link security

Only `plain` is built: the HDLC bytes go over ordinary TCP, the way an emulator's HDLC line bridge sends them
(nd100x `--hdlc`). The words `tls`, `ssh` and `telnet` are refused by name, because nothing carries an HDLC line over
them yet. A setting that is accepted and then does nothing would look secure when it is not. What is planned:

- TLS on the HDLC listener and the hub, with its own port and switch, off by default, and a login before the first
  frame (`PLAN-XMSG-X25.md`, Phase F).
- TLS on a dial-out line, and SSH or telnet as a carrier for a line, are not planned yet (listed in Phase F as open).

Until then, the dial-in port listens on this computer only. To reach a machine on another computer, dial out to it
over a network you trust.

## Example: a relay

RetroServer is machine 200. D100 and D101 run on this computer and dial in. D103 runs on another computer and
waits on port 10362. RetroServer dials it.

```json
{
  "Enabled": true,
  "SystemNumber": 200,
  "PeerSystemNumber": 100,
  "EthernetEnabled": false,
  "HdlcPort": 10364,
  "HdlcLinks": "in 100, in 101, out 103 10.0.0.5:10362",
  "ReachedThrough": "",
  "RemoteNames": "D100:100, D101:101, D103:103"
}
```

The same for one run from the command line:

```powershell
RetroServer --XmsgNode:Enabled=true --XmsgNode:SystemNumber=200 --XmsgNode:PeerSystemNumber=100 `
  --XmsgNode:EthernetEnabled=false --XmsgNode:HdlcPort=10364 `
  --XmsgNode:HdlcLinks="in 100, in 101, out 103 10.0.0.5:10362"
```

D100 and D101 point their HDLC line at this computer's port 10364. A datagram from D100 to D103 arrives on D100's
line and is passed on over the line the node dialled to D103, with its hop count one lower.

`PeerSystemNumber` is still required. It names the machine the older single-line settings are for. With only the
list in use, set it to one of the listed machines.
