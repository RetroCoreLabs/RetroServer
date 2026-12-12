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
| `in MACHINE` | Machine number `MACHINE` dials in to the node's HDLC port (`HdlcPort` on `HdlcBindAddress`, `127.0.0.1` by default). |
| `in MACHINE tls` | The same, inside TLS: the listener shows the node's certificate. |
| `out MACHINE HOST:PORT` | The node dials out to `HOST:PORT`, where machine `MACHINE` waits. If the line closes, or the machine is not up yet, the node dials again every few seconds. |
| `out MACHINE HOST:PORT plain` | The same. The last word is the link security; `plain` is the default. |
| `out MACHINE HOST:PORT tls` | The same, inside TLS. The far end's certificate must be one this computer trusts, issued for `HOST`. |
| `out MACHINE HOST:PORT tls:PIN` | The same, inside TLS, accepting exactly the certificate whose SHA-256 thumbprint is `PIN` (64 hex digits). For a self-signed certificate. |

Rules:

- Once any `in` entry is given, only the listed machines may dial in. A caller whose link names another machine
  number is closed, and the log says so.
- A dialled line whose link names a machine other than the one in its entry is closed, and the log says so.
- A machine may appear only once in the list.
- An IPv6 host is written in brackets: `out 103 [::1]:10362`.
- A list that cannot be read stops the node at start, with the reason in the log. The management API refuses to
  save it.

### Link security

- `plain`: the HDLC bytes go over ordinary TCP, the way an emulator's HDLC line bridge sends them (nd100x
  `--hdlc`). A plain listener listens on `127.0.0.1` only; the node does not start if `HdlcBindAddress` says
  otherwise.
- `tls`: the same bytes inside TLS. The listener needs `TlsCertificatePath` (a `.pfx` file with its key) and
  `TlsCertificatePassword`; the node logs the certificate's SHA-256 thumbprint at start, which is the `PIN` a far
  node gives. The dial-in lines all say `plain` or all say `tls`: one port speaks one way.
- Another address for the listener (`HdlcBindAddress`, such as `0.0.0.0`) is taken only with `tls` and RetroServer
  users. A line from another computer must log in with a RetroServer user that has the console right before its
  first HDLC byte; a line from `127.0.0.1` need not. The exact bytes are in the RetroIO protocol reference ("HDLC
  line login"). The node logs in on its own `tls` dial-out lines with `HdlcLoginUser` and `HdlcLoginPassword`, a
  user on the far server.
- `ssh` is refused by name: SSH as a carrier is a plan item (`PLAN-XMSG-X25.md`, Phase F, "SSH carrier for host
  links"). `telnet` is refused and not planned. A setting that is accepted and then does nothing would look secure
  when it is not.
- An emulated ND machine (nd100x `--hdlc`) speaks plain TCP only; a TLS line is for a RetroServer, or another
  program that speaks TLS, at the far end.
- Who starts the link: on an `out` line the node sends the first link-setup frame (SABM) as soon as the line is
  open, as RetroServer's single HDLC line and the COSMOS file source always have toward D100. On an `in` line the
  caller starts it and the node answers (a SINTRAN machine starts its own line). So two RetroServer nodes linked to
  each other, one `out` and one `in`, come up on their own, plain or `tls` (RetroIO test `XmsgNodeToNodeTests`).
  The node never sends a SABM to bring a dead link back: that one is known to kill a SINTRAN machine's XMSG.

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

## Example: TLS to another computer

RetroServer A (machine 200) lets machine 103 on another computer dial in over TLS. Its file:

```json
{
  "Enabled": true,
  "SystemNumber": 200,
  "PeerSystemNumber": 103,
  "EthernetEnabled": false,
  "HdlcPort": 10364,
  "HdlcBindAddress": "0.0.0.0",
  "HdlcLinks": "in 103 tls",
  "TlsCertificatePath": "certs/node.pfx",
  "TlsCertificatePassword": "the-pfx-password"
}
```

At start A logs `TLS certificate CN=..., SHA-256 3F2A...` - the 64 hex digits are its pin. The far side dials A with
`out 200 a.example:10364 tls:3F2A...` (the whole thumbprint), and logs in with `HdlcLoginUser` /
`HdlcLoginPassword`, a user on A with the console right. With a certificate from an authority the far computer
trusts, `tls` without the pin is enough.

`PeerSystemNumber` is still required. It names the machine the older single-line settings are for. With only the
list in use, set it to one of the listed machines.


## The Ethernet hub over TLS

The XMSG hub (`xmsghub-config.json`) has a TLS port of its own beside the plain port 5010. It is off by default and
the plain port does not change. Machines on this computer keep using 5010; a machine or another hub on another
computer joins the TLS port and logs in first, with a RetroServer user that has the XMSG console right (the same
`XLG1` login bytes as an HDLC line). Hub A, open to other computers:

```json
{
  "Enabled": true,
  "Port": 5010,
  "TlsEnabled": true,
  "TlsPort": 5012,
  "TlsBindAddress": "0.0.0.0",
  "TlsCertificatePath": "certs/hub.pfx",
  "TlsCertificatePassword": "the-pfx-password"
}
```

At start A logs `listening for TLS on 0.0.0.0:5012, certificate CN=..., SHA-256 3F2A...`. Hub B on another computer
joins it as its uplink:

```json
{
  "Enabled": true,
  "Uplink": "a.example:5012 tls:3F2A...",
  "UplinkLoginUser": "hub-b",
  "UplinkLoginPassword": "its-password"
}
```

`tls` without the pin is enough when A's certificate comes from an authority B's computer trusts. A TLS port on an
address other than 127.0.0.1 with no RetroServer users stops the hub at start, with the reason on its page.