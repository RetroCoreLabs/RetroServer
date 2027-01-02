//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2027 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs
// RetroFS -- Accessing yesterday's data with today's standards
//

using System;
using System.IO;
using System.Runtime.Versioning;
using System.Security.AccessControl;
using System.Security.Principal;
using Microsoft.Win32;

namespace RetroServer.Service;

/// <summary>
/// Registers and removes the RetroServer Windows service.
/// </summary>
/// <remarks>
/// The registration itself is done by <c>sc.exe</c>. RUNNING as a service needs none of this: the same
/// executable detects the Service Control Manager by itself. Only registration needs a command.
///
/// Without an account of its own a service runs as LocalSystem, which may do everything on the computer. This one runs as
/// the virtual account <c>NT SERVICE\RetroServer</c>: Windows makes it with the service, it has no password, nobody can
/// log in to it, and it is a member of no administrators.
/// </remarks>
[SupportedOSPlatform("windows")]
public static class WindowsServiceInstaller
{
    /// <summary>
    /// Name the service is registered under.
    /// </summary>
    public const string ServiceName = "RetroServer";

    /// <summary>
    /// Name shown in the Services console.
    /// </summary>
    private const string DisplayName = "RetroServer";

    /// <summary>
    /// Description shown in the Services console.
    /// </summary>
    private const string Description =
        "Serves files and networks to retro computers, and hosts the management API that RetroAdmin uses.";

    /// <summary>
    /// The account the service runs as.
    /// </summary>
    private const string Account = @"NT SERVICE\" + ServiceName;

    /// <summary>
    /// sc.exe's answer for a service that does not exist.
    /// </summary>
    private const int DoesNotExist = 1060;

    private static string Sc => Path.Combine(Environment.SystemDirectory, "sc.exe");

    private static string ProgramFolder =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), ServiceName);

    private static string DataFolder =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), ServiceName);

    /// <summary>
    /// Installs or updates the service, set to start with the computer, and starts it.
    /// </summary>
    /// <returns>
    /// Process exit code: 0 on success.
    /// </returns>
    internal static int Install()
    {
        CheckDataFolder();
        bool exists = ServiceInstaller.Tool(Sc, true, "query", ServiceName).Code != DoesNotExist;
        if (exists)
        {
            ServiceInstaller.Tool(Sc, true, "stop", ServiceName);
        }

        string program = ServiceInstaller.CopyProgram(ProgramFolder);

        // sc.exe is picky: "binPath=" and its value are two arguments, and the path has to keep its own quotes,
        // or Windows tries C:\Program.exe first. An earlier installation is changed the same way: it may run as LocalSystem.
        ServiceInstaller.MustRun(Sc, exists ? "config" : "create", ServiceName, "binPath=", "\"" + program + "\"",
            "start=", "auto", "obj=", Account, "DisplayName=", DisplayName);
        ServiceInstaller.MustRun(Sc, "description", ServiceName, Description);

        // Windows gives every service account the right to act as a user who connects to it, a known way up to full rights.
        // The server needs only the one every account has: to reach a folder through the folders above it.
        ServiceInstaller.MustRun(Sc, "privs", ServiceName, "SeChangeNotifyPrivilege");
        ServiceInstaller.MustRun(Sc, "failure", ServiceName, "reset=", "86400", "actions=", "restart/10000/restart/60000/restart/300000");

        MakeDataFolder();
        using (RegistryKey key = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\" + ServiceName, true)
            ?? throw new InvalidOperationException("the service was not registered."))
        {
            // The program unpacks its own libraries on a start. In the common TEMP folder another user could put some there first.
            key.SetValue("Environment", new[]
            {
                "RETROFS_DATA_PATH=" + DataFolder,
                "DOTNET_BUNDLE_EXTRACT_BASE_DIR=" + Path.Combine(DataFolder, ".net"),
            }, RegistryValueKind.MultiString);
        }

        ServiceInstaller.MustRun(Sc, "start", ServiceName);
        Console.WriteLine($"Service {ServiceName}: account {Account}, program in {ProgramFolder}, settings and users in {DataFolder}.");
        return ServiceInstaller.WaitForAnswer("Event Viewer, Windows Logs, Application");
    }

    /// <summary>
    /// Stops the service if it is running, then removes the registration. The data stays.
    /// </summary>
    /// <returns>
    /// Process exit code.
    /// </returns>
    internal static int Uninstall()
    {
        // Stopping first is best effort: a service that is already stopped makes sc return a
        // non-zero code, and that is not a failure of the uninstall.
        ServiceInstaller.Tool(Sc, true, "stop", ServiceName);
        (int code, string output) = ServiceInstaller.Tool(Sc, true, "delete", ServiceName);
        if (code == DoesNotExist)
        {
            Console.Error.WriteLine("The service is not installed.");
            return 1;
        }

        if (code != 0)
        {
            Console.Error.WriteLine(output.Trim());
            return code;
        }

        ServiceInstaller.RemoveProgram(ProgramFolder);
        Console.WriteLine($"Service '{ServiceName}' removed. Settings, users and files are still in {DataFolder}.");
        return 0;
    }

    /// <summary>
    /// Refuses a data folder that an ordinary user made or turned into a link.
    /// </summary>
    /// <remarks>
    /// Everybody may make folders in ProgramData. Somebody who made this one first would own it, and with it the server's
    /// users and passwords.
    /// </remarks>
    private static void CheckDataFolder()
    {
        DirectoryInfo folder = new DirectoryInfo(DataFolder);
        if (!folder.Exists)
        {
            return;
        }

        IdentityReference? owner = folder.GetAccessControl(AccessControlSections.Owner).GetOwner(typeof(SecurityIdentifier));
        bool ours = Administrators.Equals(owner) || LocalSystem.Equals(owner);
        if (!ours || (folder.Attributes & FileAttributes.ReparsePoint) != 0)
        {
            throw new InvalidOperationException(
                $"{DataFolder} is there already, and an administrator did not make it. Look at what is in it, and move it away first.");
        }
    }

    /// <summary>
    /// Makes the data folder: the service may write in it, administrators may too, and nobody else may look.
    /// </summary>
    private static void MakeDataFolder()
    {
        DirectorySecurity security = new DirectorySecurity();
        security.SetOwner(Administrators);
        security.SetAccessRuleProtection(true, false);
        Allow(security, LocalSystem, FileSystemRights.FullControl);
        Allow(security, Administrators, FileSystemRights.FullControl);
        Allow(security, new NTAccount("NT SERVICE", ServiceName).Translate(typeof(SecurityIdentifier)), FileSystemRights.Modify);

        DirectoryInfo folder = new DirectoryInfo(DataFolder);
        if (folder.Exists)
        {
            folder.SetAccessControl(security);
        }
        else
        {
            folder.Create(security);
        }
    }

    private static void Allow(DirectorySecurity security, IdentityReference who, FileSystemRights rights) =>
        security.AddAccessRule(new FileSystemAccessRule(who, rights,
            InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit, PropagationFlags.None, AccessControlType.Allow));

    private static SecurityIdentifier Administrators => new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null);

    private static SecurityIdentifier LocalSystem => new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null);
}
