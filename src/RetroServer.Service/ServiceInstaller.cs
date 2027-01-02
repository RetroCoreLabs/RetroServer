//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2027 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs
// RetroFS -- Accessing yesterday's data with today's standards
//

using System;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Reflection;
using System.Threading;

namespace RetroServer.Service;

/// <summary>
/// <c>RetroServer --install</c> and <c>--uninstall</c>: runs the server as a service on Windows, Linux and macOS.
/// </summary>
/// <remarks>
/// The same four rules on every system:
/// <list type="bullet">
/// <item><description>The INSTALLING person is an administrator; the SERVICE never is. It gets an account of its own that
/// nobody can log in to.</description></item>
/// <item><description>The program is copied to a folder only an administrator may change. A service that runs from the
/// folder a download was unpacked in runs whatever somebody puts there next.</description></item>
/// <item><description>The account may write in one folder, its data folder, and nobody else may read it: the users and their
/// password hashes are in there.</description></item>
/// <item><description>Installing again updates the program and keeps the data. Uninstalling keeps the data too.</description></item>
/// </list>
/// </remarks>
internal static class ServiceInstaller
{
    /// <summary>
    /// The settings file that is shipped beside the program.
    /// </summary>
    private const string SettingsFile = "appsettings.json";

    /// <summary>
    /// Runs an install or uninstall command.
    /// </summary>
    /// <param name="command">
    /// Either "install" or "uninstall".
    /// </param>
    /// <returns>
    /// Process exit code: 0 on success.
    /// </returns>
    public static int Run(string command)
    {
        bool install = string.Equals(command, "install", StringComparison.OrdinalIgnoreCase);
        if (!Environment.IsPrivilegedProcess)
        {
            Console.Error.WriteLine(OperatingSystem.IsWindows()
                ? $"Only an administrator can do this. Open a terminal with \"Run as administrator\" and run: RetroServer.exe --{command}"
                : $"Only an administrator can do this: sudo ./RetroServer --{command}");
            Console.Error.WriteLine("The service itself does not run as an administrator.");
            return 1;
        }

        try
        {
            if (OperatingSystem.IsWindows())
            {
                return install ? WindowsServiceInstaller.Install() : WindowsServiceInstaller.Uninstall();
            }

            if (OperatingSystem.IsLinux())
            {
                return install ? LinuxServiceInstaller.Install() : LinuxServiceInstaller.Uninstall();
            }

            if (OperatingSystem.IsMacOS())
            {
                return install ? MacServiceInstaller.Install() : MacServiceInstaller.Uninstall();
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            Console.Error.WriteLine("Stopped: " + ex.Message);
            return 1;
        }

        Console.Error.WriteLine("This system has no service installer.");
        return 1;
    }

    /// <summary>
    /// Copies the program to the folder the service runs it from.
    /// </summary>
    /// <param name="folder">
    /// The folder. Its parent must be one only an administrator may change.
    /// </param>
    /// <returns>
    /// Full path of the program in that folder.
    /// </returns>
    public static string CopyProgram(string folder)
    {
        string source = Path.GetDirectoryName(Environment.ProcessPath!)!;
        string program = Path.Combine(folder, Path.GetFileName(Environment.ProcessPath!));
        if (string.Equals(Path.GetFullPath(source), Path.GetFullPath(folder), StringComparison.OrdinalIgnoreCase))
        {
            return program;
        }

        Directory.CreateDirectory(folder);

        // A release is one file with its settings file beside it. A build from the source is a folder full of files, and all
        // of them are the program; the host program carries no location for its own code only when it is one file.
#pragma warning disable IL3000 // An empty location is the answer that is looked for here.
        bool oneFile = string.IsNullOrEmpty(Assembly.GetExecutingAssembly().Location);
#pragma warning restore IL3000
        if (!oneFile)
        {
            throw new InvalidOperationException(
                "this is a build of many files. Install the single file that build.ps1 makes, or a release.");
        }

        CopyOver(Environment.ProcessPath!, program);
        string settings = Path.Combine(source, SettingsFile);
        if (File.Exists(settings))
        {
            CopyOver(settings, Path.Combine(folder, SettingsFile));
        }

        return program;
    }

    /// <summary>
    /// Removes the program folder that <see cref="CopyProgram"/> filled, unless this very program runs from it.
    /// </summary>
    /// <param name="folder">
    /// The program folder.
    /// </param>
    public static void RemoveProgram(string folder)
    {
        string program = Path.Combine(folder, Path.GetFileName(Environment.ProcessPath!));
        if (string.Equals(Path.GetFullPath(program), Path.GetFullPath(Environment.ProcessPath!), StringComparison.OrdinalIgnoreCase))
        {
            Console.WriteLine($"The program is still in {folder}: a program cannot delete itself.");
            return;
        }

        WhenFree(() => File.Delete(program));
        File.Delete(Path.Combine(folder, SettingsFile));

        // Only an empty folder goes: anything else in it is not ours.
        if (Directory.Exists(folder) && Directory.GetFileSystemEntries(folder).Length == 0)
        {
            Directory.Delete(folder);
        }
    }

    /// <summary>
    /// Runs a tool of the operating system and waits for it.
    /// </summary>
    /// <param name="tool">
    /// Full path of the tool. Never a bare name: a name is looked for beside the program first, and this runs as an
    /// administrator in a folder anybody may have put files in.
    /// </param>
    /// <param name="quiet">
    /// True when a failure is expected now and then, and its text only confuses.
    /// </param>
    /// <param name="arguments">
    /// The arguments, one by one.
    /// </param>
    /// <returns>
    /// The exit code and what the tool wrote.
    /// </returns>
    public static (int Code, string Output) Tool(string tool, bool quiet, params string[] arguments)
    {
        ProcessStartInfo start = new ProcessStartInfo
        {
            FileName = tool,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        for (int i = 0; i < arguments.Length; i++)
        {
            start.ArgumentList.Add(arguments[i]);
        }

        using Process process = Process.Start(start) ?? throw new InvalidOperationException("could not start " + tool);
        System.Threading.Tasks.Task<string> errors = process.StandardError.ReadToEndAsync();
        string output = process.StandardOutput.ReadToEnd() + errors.Result;
        process.WaitForExit();
        if (process.ExitCode != 0 && !quiet)
        {
            Console.Error.WriteLine($"{tool} {string.Join(' ', arguments)}: exit code {process.ExitCode}");
            Console.Error.WriteLine(output.Trim());
        }

        return (process.ExitCode, output);
    }

    /// <summary>
    /// As <see cref="Tool"/>, but a failure ends the installation.
    /// </summary>
    /// <param name="tool">
    /// Full path of the tool.
    /// </param>
    /// <param name="arguments">
    /// The arguments, one by one.
    /// </param>
    public static void MustRun(string tool, params string[] arguments)
    {
        if (Tool(tool, false, arguments).Code != 0)
        {
            throw new InvalidOperationException(Path.GetFileName(tool) + " failed, see above.");
        }
    }

    /// <summary>
    /// Finds a tool of a Unix system in the folders that only root can change.
    /// </summary>
    /// <param name="name">
    /// The tool's name.
    /// </param>
    /// <returns>
    /// Its full path, or null when this system does not have it.
    /// </returns>
    public static string? FindUnixTool(string name)
    {
        string[] folders = { "/usr/sbin", "/usr/bin", "/sbin", "/bin" };
        for (int i = 0; i < folders.Length; i++)
        {
            string path = Path.Combine(folders[i], name);
            if (File.Exists(path))
            {
                return path;
            }
        }

        return null;
    }

    /// <summary>
    /// Waits until the started service answers, and says how it went.
    /// </summary>
    /// <param name="logHint">
    /// Where to look when it does not answer.
    /// </param>
    /// <returns>
    /// Process exit code: 0 when the server answers.
    /// </returns>
    public static int WaitForAnswer(string logHint)
    {
        string url = Program.DefaultHttpUrl + "/health";
        using HttpClient client = new HttpClient { Timeout = TimeSpan.FromSeconds(3) };
        DateTime end = DateTime.UtcNow.AddSeconds(60);
        while (DateTime.UtcNow < end)
        {
            try
            {
                if (client.GetStringAsync(url).GetAwaiter().GetResult() == "OK")
                {
                    Console.WriteLine($"The service runs, and starts with the computer. RetroAdmin finds it at {Program.DefaultHttpUrl}");
                    return 0;
                }
            }
            catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException)
            {
                // Not up yet; asked again until the time is over.
            }

            Thread.Sleep(500);
        }

        Console.Error.WriteLine($"The service is installed, but nothing answers at {Program.DefaultHttpUrl}.");
        Console.Error.WriteLine("That is right if its settings name another address. Otherwise look here: " + logHint);
        return 2;
    }

    /// <summary>
    /// Copies a file over another one that a stopping service may still hold.
    /// </summary>
    /// <param name="from">
    /// The file to copy.
    /// </param>
    /// <param name="to">
    /// The file to replace.
    /// </param>
    private static void CopyOver(string from, string to)
    {
        // Beside it first, then moved into place: a program that runs is never written into.
        string fresh = to + ".new";
        File.Copy(from, fresh, true);
        WhenFree(() => File.Move(fresh, to, true));
    }

    /// <summary>
    /// Does something with a file that the service, or a virus scanner, may hold for a moment.
    /// </summary>
    /// <param name="action">
    /// What to do.
    /// </param>
    private static void WhenFree(Action action)
    {
        DateTime end = DateTime.UtcNow.AddSeconds(40);
        while (true)
        {
            try
            {
                action();
                return;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException && DateTime.UtcNow < end)
            {
                Thread.Sleep(200);
            }
        }
    }
}
