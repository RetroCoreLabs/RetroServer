//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2027 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs
// RetroFS -- Accessing yesterday's data with today's standards
//

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.Versioning;

namespace RetroServer.Service;

/// <summary>
/// Runs RetroServer as a launchd daemon on macOS.
/// </summary>
[SupportedOSPlatform("macos")]
internal static class MacServiceInstaller
{
    /// <summary>
    /// The account the service runs as, and its group. macOS keeps the underscore for service accounts.
    /// </summary>
    private const string Account = "_retroserver";

    private const string Label = "com.retrocorelabs.retroserver";
    private const string PlistFile = "/Library/LaunchDaemons/" + Label + ".plist";

    // Not under /usr/local: with Homebrew on an Intel Mac that folder belongs to a user.
    private const string ProgramFolder = "/Library/RetroServer";
    private const string DataFolder = "/Library/Application Support/RetroServer";

    private const string Dscl = "/usr/bin/dscl";
    private const string Launchctl = "/bin/launchctl";

    /// <summary>
    /// The launchd job. Umask 63 is 077: what the server writes is for the server alone.
    /// </summary>
    private const string Plist =
        """
        <?xml version="1.0" encoding="UTF-8"?>
        <!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
        <plist version="1.0">
        <dict>
            <key>Label</key><string>com.retrocorelabs.retroserver</string>
            <key>ProgramArguments</key><array><string>/Library/RetroServer/RetroServer</string></array>
            <key>UserName</key><string>_retroserver</string>
            <key>GroupName</key><string>_retroserver</string>
            <key>InitGroups</key><false/>
            <key>Umask</key><integer>63</integer>
            <key>WorkingDirectory</key><string>/Library/Application Support/RetroServer</string>
            <key>EnvironmentVariables</key>
            <dict>
                <key>RETROFS_DATA_PATH</key><string>/Library/Application Support/RetroServer</string>
                <key>HOME</key><string>/Library/Application Support/RetroServer</string>
                <key>DOTNET_BUNDLE_EXTRACT_BASE_DIR</key><string>/Library/Application Support/RetroServer/.net</string>
            </dict>
            <key>RunAtLoad</key><true/>
            <key>KeepAlive</key><dict><key>SuccessfulExit</key><false/></dict>
            <key>ThrottleInterval</key><integer>10</integer>
            <key>ExitTimeOut</key><integer>30</integer>
            <key>StandardErrorPath</key><string>/Library/Application Support/RetroServer/service-errors.log</string>
        </dict>
        </plist>

        """;

    /// <summary>
    /// Installs or updates the service and starts it.
    /// </summary>
    /// <returns>
    /// Process exit code: 0 on success.
    /// </returns>
    public static int Install()
    {
        MakeAccount();
        ServiceInstaller.Tool(Launchctl, true, "bootout", "system/" + Label);

        string program = ServiceInstaller.CopyProgram(ProgramFolder);
        const UnixFileMode everyoneRuns = UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute
            | UnixFileMode.GroupRead | UnixFileMode.GroupExecute | UnixFileMode.OtherRead | UnixFileMode.OtherExecute;
        File.SetUnixFileMode(ProgramFolder, everyoneRuns);
        File.SetUnixFileMode(program, everyoneRuns);
        ServiceInstaller.MustRun("/usr/sbin/chown", "-R", "root:wheel", ProgramFolder);

        // The mark of a download travels with the copy, and launchd does not run a marked program.
        ServiceInstaller.Tool("/usr/bin/xattr", true, "-d", "com.apple.quarantine", program);

        Directory.CreateDirectory(DataFolder);
        ServiceInstaller.MustRun("/usr/sbin/chown", "-R", Account + ":" + Account, DataFolder);
        File.SetUnixFileMode(DataFolder, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);

        File.WriteAllText(PlistFile, Plist.Replace("\r\n", "\n"));
        ServiceInstaller.MustRun("/usr/sbin/chown", "root:wheel", PlistFile);
        File.SetUnixFileMode(PlistFile, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.GroupRead | UnixFileMode.OtherRead);

        ServiceInstaller.MustRun(Launchctl, "enable", "system/" + Label);
        ServiceInstaller.MustRun(Launchctl, "bootstrap", "system", PlistFile);
        Console.WriteLine($"Service {Label}: account {Account}, program in {ProgramFolder}, settings and users in {DataFolder}.");
        return ServiceInstaller.WaitForAnswer($"sudo cat \"{DataFolder}/service-errors.log\"");
    }

    /// <summary>
    /// Stops and removes the service. The data and the account stay.
    /// </summary>
    /// <returns>
    /// Process exit code: 0 on success.
    /// </returns>
    public static int Uninstall()
    {
        if (!File.Exists(PlistFile))
        {
            Console.Error.WriteLine("The service is not installed.");
            return 1;
        }

        ServiceInstaller.Tool(Launchctl, true, "bootout", "system/" + Label);
        File.Delete(PlistFile);
        ServiceInstaller.RemoveProgram(ProgramFolder);
        Console.WriteLine($"Service removed. Settings, users and files are still in {DataFolder}, with the account {Account}.");
        return 0;
    }

    /// <summary>
    /// Makes the account and its group, hidden and with no password and no shell, unless they are there.
    /// </summary>
    private static void MakeAccount()
    {
        if (ServiceInstaller.Tool(Dscl, true, ".", "-read", "/Users/" + Account, "UniqueID").Code == 0)
        {
            return;
        }

        string number = FreeNumber().ToString(CultureInfo.InvariantCulture);
        string group = "/Groups/" + Account;
        string user = "/Users/" + Account;
        ServiceInstaller.MustRun(Dscl, ".", "-create", group);
        ServiceInstaller.MustRun(Dscl, ".", "-create", group, "PrimaryGroupID", number);
        ServiceInstaller.MustRun(Dscl, ".", "-create", group, "Password", "*");
        ServiceInstaller.MustRun(Dscl, ".", "-create", user);
        ServiceInstaller.MustRun(Dscl, ".", "-create", user, "UniqueID", number);
        ServiceInstaller.MustRun(Dscl, ".", "-create", user, "PrimaryGroupID", number);
        ServiceInstaller.MustRun(Dscl, ".", "-create", user, "RealName", "RetroServer");
        ServiceInstaller.MustRun(Dscl, ".", "-create", user, "NFSHomeDirectory", "/var/empty");
        ServiceInstaller.MustRun(Dscl, ".", "-create", user, "UserShell", "/usr/bin/false");
        ServiceInstaller.MustRun(Dscl, ".", "-create", user, "Password", "*");
        ServiceInstaller.MustRun(Dscl, ".", "-create", user, "IsHidden", "1");
    }

    /// <summary>
    /// Finds a number that neither a user nor a group has, in the range macOS keeps for service accounts.
    /// </summary>
    /// <returns>
    /// The number.
    /// </returns>
    private static int FreeNumber()
    {
        HashSet<int> taken = new HashSet<int>();
        string[] lists = { ServiceInstaller.Tool(Dscl, false, ".", "-list", "/Users", "UniqueID").Output, ServiceInstaller.Tool(Dscl, false, ".", "-list", "/Groups", "PrimaryGroupID").Output };
        for (int l = 0; l < lists.Length; l++)
        {
            string[] lines = lists[l].Split('\n', StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < lines.Length; i++)
            {
                int space = lines[i].LastIndexOf(' ');
                if (int.TryParse(lines[i].AsSpan(space + 1).Trim(), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int used))
                {
                    taken.Add(used);
                }
            }
        }

        for (int number = 399; number >= 300; number--)
        {
            if (!taken.Contains(number))
            {
                return number;
            }
        }

        throw new InvalidOperationException("no free account number from 300 to 399.");
    }
}
