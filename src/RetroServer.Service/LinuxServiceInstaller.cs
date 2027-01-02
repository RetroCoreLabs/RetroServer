//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2027 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs
// RetroFS -- Accessing yesterday's data with today's standards
//

using System;
using System.IO;
using System.Runtime.Versioning;

namespace RetroServer.Service;

/// <summary>
/// Runs RetroServer as a systemd service on Linux.
/// </summary>
[SupportedOSPlatform("linux")]
internal static class LinuxServiceInstaller
{
    /// <summary>
    /// The account the service runs as, and its group.
    /// </summary>
    private const string Account = "retroserver";

    private const string ProgramFolder = "/opt/retroserver";
    private const string DataFolder = "/var/lib/retroserver";
    private const string UnitFile = "/etc/systemd/system/retroserver.service";

    /// <summary>
    /// The unit. Everything the server does not need is taken away.
    /// </summary>
    /// <remarks>
    /// Not here on purpose: MemoryDenyWriteExecute, because .NET writes the machine code it runs; and no capability at all,
    /// because every port RetroServer uses is above 1023. ProtectHome hides the home folders: a folder to serve from there
    /// is named in an override file (docs/SERVICE.md).
    /// </remarks>
    private const string Unit =
        """
        [Unit]
        Description=RetroServer, files for retro computers
        Documentation=https://retrocorelabs.github.io/RetroServer/
        After=network-online.target
        Wants=network-online.target

        [Service]
        Type=exec
        User=retroserver
        Group=retroserver
        ExecStart=/opt/retroserver/RetroServer
        WorkingDirectory=/var/lib/retroserver
        StateDirectory=retroserver
        StateDirectoryMode=0700
        UMask=0077
        Environment=RETROFS_DATA_PATH=/var/lib/retroserver
        Environment=HOME=/var/lib/retroserver
        Environment=DOTNET_BUNDLE_EXTRACT_BASE_DIR=/var/lib/retroserver/.net
        Restart=on-failure
        RestartSec=10
        # The XMSG node logs its users out before the links close.
        TimeoutStopSec=30

        NoNewPrivileges=yes
        CapabilityBoundingSet=
        AmbientCapabilities=
        ProtectSystem=strict
        ProtectHome=yes
        PrivateTmp=yes
        PrivateDevices=yes
        ProtectClock=yes
        ProtectHostname=yes
        ProtectKernelLogs=yes
        ProtectKernelModules=yes
        ProtectKernelTunables=yes
        ProtectControlGroups=yes
        RestrictAddressFamilies=AF_INET AF_INET6 AF_UNIX AF_NETLINK
        RestrictNamespaces=yes
        RestrictRealtime=yes
        RestrictSUIDSGID=yes
        LockPersonality=yes
        SystemCallArchitectures=native

        [Install]
        WantedBy=multi-user.target

        """;

    /// <summary>
    /// Installs or updates the service and starts it.
    /// </summary>
    /// <returns>
    /// Process exit code: 0 on success.
    /// </returns>
    public static int Install()
    {
        string systemctl = Systemctl();
        if (ServiceInstaller.Tool(Need("id"), true, "-u", Account).Code != 0)
        {
            ServiceInstaller.MustRun(Need("useradd"), "--system", "--user-group", "--no-create-home",
                "--home-dir", DataFolder, "--shell", ServiceInstaller.FindUnixTool("nologin") ?? "/bin/false", Account);
        }

        ServiceInstaller.Tool(systemctl, true, "stop", "retroserver.service");
        string program = ServiceInstaller.CopyProgram(ProgramFolder);
        const UnixFileMode everyoneRuns = UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute
            | UnixFileMode.GroupRead | UnixFileMode.GroupExecute | UnixFileMode.OtherRead | UnixFileMode.OtherExecute;
        File.SetUnixFileMode(ProgramFolder, everyoneRuns);
        File.SetUnixFileMode(program, everyoneRuns);
        ServiceInstaller.MustRun(Need("chown"), "-R", "root:root", ProgramFolder);

        File.WriteAllText(UnitFile, Unit.Replace("\r\n", "\n"));
        File.SetUnixFileMode(UnitFile, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.GroupRead | UnixFileMode.OtherRead);

        // On a system with SELinux a copied file keeps the label of a download, and systemd may not run that.
        string? restorecon = ServiceInstaller.FindUnixTool("restorecon");
        if (restorecon != null)
        {
            ServiceInstaller.Tool(restorecon, true, "-R", ProgramFolder, UnitFile);
        }

        ServiceInstaller.MustRun(systemctl, "daemon-reload");
        ServiceInstaller.MustRun(systemctl, "enable", "retroserver.service");
        ServiceInstaller.MustRun(systemctl, "restart", "retroserver.service");
        Console.WriteLine($"Service retroserver: account {Account}, program in {ProgramFolder}, settings and users in {DataFolder}.");
        return ServiceInstaller.WaitForAnswer("journalctl -u retroserver");
    }

    /// <summary>
    /// Stops and removes the service. The data and the account stay.
    /// </summary>
    /// <returns>
    /// Process exit code: 0 on success.
    /// </returns>
    public static int Uninstall()
    {
        string systemctl = Systemctl();
        if (!File.Exists(UnitFile))
        {
            Console.Error.WriteLine("The service is not installed.");
            return 1;
        }

        ServiceInstaller.MustRun(systemctl, "disable", "--now", "retroserver.service");
        File.Delete(UnitFile);
        ServiceInstaller.MustRun(systemctl, "daemon-reload");
        ServiceInstaller.RemoveProgram(ProgramFolder);

        // The account stays with its data: a deleted number can be given to somebody else, who then owns the files.
        Console.WriteLine($"Service removed. Settings, users and files are still in {DataFolder}, with the account {Account}.");
        return 0;
    }

    private static string Systemctl()
    {
        if (!Directory.Exists("/run/systemd/system"))
        {
            throw new InvalidOperationException("this system does not run systemd. In a container, run RetroServer as it is.");
        }

        return Need("systemctl");
    }

    private static string Need(string tool) =>
        ServiceInstaller.FindUnixTool(tool) ?? throw new InvalidOperationException("this system has no " + tool + ".");
}
