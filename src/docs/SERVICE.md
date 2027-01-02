# RetroServer as a service

A service starts with the computer, before anybody has signed in, and runs until you say stop. One command sets it up, on Windows, Linux and macOS. Back to the [front page](https://github.com/RetroCoreLabs/RetroServer#readme).

**The service never runs as an administrator or as root.** You need those rights once, to install it. The service itself gets an account of its own with next to no rights.

| System | Install | Remove | Runs as | Its settings, users and files |
|---|---|---|---|---|
| [Windows](#windows) | `RetroServer.exe --install` | `RetroServer.exe --uninstall` | `NT SERVICE\RetroServer` | `C:\ProgramData\RetroServer` |
| [Linux](#linux) | `sudo ./RetroServer --install` | `sudo ./RetroServer --uninstall` | `retroserver` | `/var/lib/retroserver` |
| [macOS](#macos) | `sudo ./RetroServer --install` | `sudo ./RetroServer --uninstall` | `_retroserver` | `/Library/Application Support/RetroServer` |
| [Docker](#docker) | `docker run` | `docker rm` | `app`, inside the container | the volume `/data` |

## First thing afterwards

1. Open RetroAdmin and sign in as `admin` with the password `retroadmin`. For a server on another computer, see [below](#a-server-on-another-computer).
2. **Change the passwords of `admin` and `SYST`,** under Users and groups. Until then everybody who can use that computer can sign in.
3. Switch on the services your machines need, under Modules. All of them are off.
4. [Open the firewall](#open-the-firewall) for those.

## Windows

1. Unpack `RetroServer-...-win-x64.zip`.
2. Press Start, type `terminal`, and choose **Run as administrator**.
3. Go to the folder and install:

   ```powershell
   cd "$env:USERPROFILE\Downloads\RetroServer-0.1.0-win-x64"
   .\RetroServer.exe --install
   ```

It copies the program to `C:\Program Files\RetroServer`, makes the service, starts it and tells you when it answers. You can delete the unpacked server afterwards; keep `RetroAdmin.Desktop.exe`.

| You want to | In a terminal run as administrator |
|---|---|
| Stop it, start it | `sc.exe stop RetroServer`, `sc.exe start RetroServer` |
| See how it is | `sc.exe query RetroServer`, or the Services window |
| Read its errors | Event Viewer, Windows Logs, Application |

## Linux

For a system with systemd: Debian, Ubuntu, Raspberry Pi OS (64-bit), Fedora and most others. Take `linux-x64` for a PC and `linux-arm64` for a Raspberry Pi.

```bash
tar -xzf RetroServer-0.1.0-linux-x64.tar.gz
cd RetroServer-0.1.0-linux-x64
sudo ./RetroServer --install
```

It copies the program to `/opt/retroserver`, makes the account `retroserver` and the unit `/etc/systemd/system/retroserver.service`, starts it and tells you when it answers.

| You want to | Command |
|---|---|
| Stop it, start it | `sudo systemctl stop retroserver`, `sudo systemctl start retroserver` |
| See how it is | `systemctl status retroserver` |
| Read its log | `journalctl -u retroserver -f` |

## macOS

Take `osx-arm64` for a Mac with Apple silicon and `osx-x64` for one with Intel. The program is not signed by Apple, so the mark of a download has to go first:

```bash
tar -xzf RetroServer-0.1.0-osx-arm64.tar.gz
cd RetroServer-0.1.0-osx-arm64
xattr -dr com.apple.quarantine .
sudo ./RetroServer --install
```

It copies the program to `/Library/RetroServer`, makes the hidden account `_retroserver` and the launchd job `/Library/LaunchDaemons/com.retrocorelabs.retroserver.plist`, starts it and tells you when it answers.

On a Mac the server listens for RetroAdmin on port **5050**, because AirPlay uses 5000.

| You want to | Command |
|---|---|
| Stop it | `sudo launchctl bootout system/com.retrocorelabs.retroserver` |
| Start it | `sudo launchctl bootstrap system /Library/LaunchDaemons/com.retrocorelabs.retroserver.plist` |
| See how it is | `sudo launchctl print system/com.retrocorelabs.retroserver` |
| Read its errors | `sudo cat "/Library/Application Support/RetroServer/service-errors.log"` |

## Docker

```bash
docker run -d --name retroserver --restart unless-stopped -v retroserver-data:/data -p 127.0.0.1:5000:5000 retroserver:local
```

`--restart unless-stopped` makes it start with the computer. How to build the image, and which ports to publish: [RetroServer in a Docker container](DOCKER.md).

## Update it

Unpack the new version and run `--install` again. The program is replaced; settings, users and files stay.

`--uninstall` also leaves the settings, users and files. Delete the data folder yourself when you do not want them any more.

## Share a folder of your own

The service can read and write its own data folder and nothing of yours. Give it each folder you want to share, and only those.

**Windows,** read only; write `M` in place of `RX` when the machines may also write:

```powershell
icacls D:\RetroDisks /grant "NT SERVICE\RetroServer:(OI)(CI)RX"
```

**Linux.** Home folders are hidden from the service, so use a folder outside them:

```bash
sudo install -d -o retroserver -g retroserver /srv/retro
```

The machines can read it now. To let them write too, run `sudo systemctl edit retroserver`, add these two lines, and restart the service:

```ini
[Service]
ReadWritePaths=/srv/retro
```

**macOS:**

```bash
sudo mkdir -p /Users/Shared/Retro
sudo chown _retroserver:_retroserver /Users/Shared/Retro
```

## Open the firewall

Open only the ports of the services you have switched on, and only for your own network. The ports are in [Every service and setting](reference.md#the-services). For TNFS:

```powershell
# Windows, in a terminal run as administrator
New-NetFirewallRule -DisplayName "RetroServer TNFS" -Direction Inbound -Action Allow -Protocol UDP -LocalPort 16384 -RemoteAddress LocalSubnet
```

```bash
# Linux with ufw; write your own network
sudo ufw allow from 192.168.1.0/24 to any port 16384 proto udp
```

Port 5000 stays closed. RetroAdmin reaches it without.

## A server on another computer

The address for RetroAdmin, `http://localhost:5000`, answers on the server's own computer only. Nobody on the network can try passwords there. To use RetroAdmin from your PC, let SSH carry it:

```bash
ssh -L 5000:localhost:5000 you@the-server      # a Mac as server: -L 5000:localhost:5050
```

While that runs, RetroAdmin on your PC signs in at `http://localhost:5000`, and everything between the two is encrypted.

## What keeps it safe

| | Windows | Linux | macOS |
|---|---|---|---|
| Its account | No password, nobody can sign in with it, in no administrators group | The same | The same |
| The program | Only an administrator can change it | Only root can change it | Only root can change it |
| Users and passwords | Only the service and administrators can read them | Only the service and root | Only the service and root |
| Special rights | One: to pass through folders | None, and it cannot get any | None |
| The rest of the computer | What every account may read | Read only; home folders hidden | What every account may read |

You can look at it yourself: `sc.exe qprivs RetroServer` on Windows, and `systemd-analyze security retroserver` on Linux. Every release is installed as a service on all three systems and checked for these points before it is published.
