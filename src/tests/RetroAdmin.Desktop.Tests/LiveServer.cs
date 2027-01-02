//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs
// RetroFS -- Accessing yesterday's data with today's standards
//

using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Net.Sockets;
using RetroAdmin.Desktop.Services.ServerControl;
using RetroIO.Management.Contracts;

namespace RetroAdmin.Desktop.Tests;

/// <summary>
/// A real RetroServer, the exe built with these tests, run as a child process with its own data folder under the temp
/// folder and its own ports, for the tests that drive RetroAdmin's real windows against it.
/// </summary>
/// <remarks>
/// <para>
/// Every port the server can open is chosen here: the system hands out a free one (port 0) and the server is told to use
/// it. A port of a developer's running server (5000, 5001, 5010, 5011, 9000, 16384 and the other defaults) is never used,
/// because those defaults are all replaced on the command line, and the X.25 switch's own file is written here with a
/// free console port (its starter file would take 9000).
/// </para>
/// <para>
/// The X.25 switch's file is put in the data folder under the name the server gives a switch switched on with no file
/// (x25switch.conf), and no file is named on the command line. So switching the switch on goes through the same path as
/// a fresh install: the server picks that name itself.
/// </para>
/// </remarks>
public sealed class LiveServer : IAsyncDisposable
{
    /// <summary>
    /// The account RetroIdpBootstrap makes on a fresh data folder.
    /// </summary>
    public const string AdminUser = "admin";

    /// <summary>
    /// That account's password on a fresh install.
    /// </summary>
    public const string AdminPassword = "retroadmin";

    /// <summary>
    /// Line the server logs once its HTTP side is up.
    /// </summary>
    private const string ReadyMarker = "Application started";

    // Ports a developer's own RetroServer may hold on this computer: never handed to the test server, even if the system
    // offers one of them as free.
    private static readonly int[] Forbidden = { 5000, 5001, 5010, 5011, 5012, 6400, 9000, 16384, 32768, 65504, 10362 };

    private readonly Process _process;
    private readonly List<string> _log = new List<string>();
    private readonly object _logLock = new object();

    private LiveServer(Process process, string dataPath, string apiAddress, int xotCallerPort, int xotCalleePort, ModulePorts ports)
    {
        _process = process;
        DataPath = dataPath;
        ApiAddress = apiAddress;
        XotCallerPort = xotCallerPort;
        XotCalleePort = xotCalleePort;
        Ports = ports;
    }

    /// <summary>
    /// Gets the port each module was told to listen on, so a test can ask the system whether it really does.
    /// </summary>
    public ModulePorts Ports { get; }

    /// <summary>
    /// Gets the server's data folder, under the temp folder.
    /// </summary>
    public string DataPath { get; }

    /// <summary>
    /// Gets the HTTPS address of the management API.
    /// </summary>
    public string ApiAddress { get; }

    /// <summary>
    /// Gets the TCP port of the X.25 switch's first port (port.0, an XOT line the switch listens on), in its file from the start.
    /// </summary>
    public int XotCallerPort { get; }

    /// <summary>
    /// Gets a free TCP port for the second X.25 port, which a test adds on the Settings page.
    /// </summary>
    public int XotCalleePort { get; }

    /// <summary>
    /// Gets the process id of the server, the one process these tests start and stop.
    /// </summary>
    public int ProcessId => _process.Id;

    /// <summary>
    /// Starts the server and waits until its HTTP side answers.
    /// </summary>
    /// <returns>
    /// The running server.
    /// </returns>
    public static Task<LiveServer> StartAsync()
    {
        return StartAsync(null);
    }

    /// <summary>
    /// Starts the server with settings files written into its data folder first, and waits until its HTTP side answers.
    /// </summary>
    /// <param name="prepare">
    /// Writes files into the data folder before the server starts; null for none.
    /// </param>
    /// <returns>
    /// The running server.
    /// </returns>
    public static async Task<LiveServer> StartAsync(Action<string>? prepare)
    {
        string data = Path.Combine(Path.GetTempPath(), "retroadmin-live-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(data);
        prepare?.Invoke(data);
        Directory.CreateDirectory(Path.Combine(data, "tnfs"));
        Directory.CreateDirectory(Path.Combine(data, "econet"));
        Directory.CreateDirectory(Path.Combine(data, "cosmos"));

        HashSet<int> taken = new HashSet<int>();
        int http = FreePort(taken, false);
        int https = FreePort(taken, false);
        int tnfs = FreePort(taken, true);
        int econet = FreePort(taken, true);
        int driveWire = FreePort(taken, false);
        int hub = FreePort(taken, false);
        int hubTls = FreePort(taken, false);
        int dialUp = FreePort(taken, false);
        int program = FreePort(taken, false);
        int hdlc = FreePort(taken, false);
        int console = FreePort(taken, false);
        int xotCaller = FreePort(taken, false);
        int xotCallee = FreePort(taken, false);

        // The switch's file: its console on a free port, and one XOT line it listens on. Ports added later come from
        // the Settings page.
        File.WriteAllLines(Path.Combine(data, "x25switch.conf"), new[]
        {
            "[switch]",
            "name = RetroServer",
            "mgmt_port = " + Num(console),
            "[port.0]",
            "name = caller",
            "type = access",
            "transport = xot",
            "host = 127.0.0.1",
            "port = " + Num(xotCaller),
        });

        string exe = FindServerExe();
        string apiAddress = "https://localhost:" + Num(https);
        ProcessStartInfo start = new ProcessStartInfo
        {
            FileName = exe,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,

            // The server reads appsettings.json from the folder it is started in, and saves the storage settings there.
            // Started in the tests' own folder, it kept what one run had saved for the next.
            WorkingDirectory = data,
        };
        File.Copy(Path.Combine(Path.GetDirectoryName(exe)!, "appsettings.json"), Path.Combine(data, "appsettings.json"));
        string[] args =
        {
            "--Management:Urls=http://localhost:" + Num(http) + ";" + apiAddress,
            "--Tnfs:Enabled=true",
            "--Tnfs:UdpPort=" + Num(tnfs), "--Tnfs:TcpPort=" + Num(tnfs),
            "--Tnfs:UdpBindAddresses=127.0.0.1", "--Tnfs:TcpBindAddresses=127.0.0.1",
            "--Tnfs:RootDirectory=" + Path.Combine(data, "tnfs"),
            "--Econet:UdpPort=" + Num(econet),
            "--Econet:RootDirectory=" + Path.Combine(data, "econet"),
            "--DriveWire:Port=" + Num(driveWire), "--DriveWire:BindAddress=127.0.0.1",
            "--XmsgHub:Port=" + Num(hub), "--XmsgHub:BindAddress=127.0.0.1",
            "--XmsgHub:TlsPort=" + Num(hubTls), "--XmsgHub:TlsBindAddress=127.0.0.1",
            "--DialUp:Port=" + Num(dialUp), "--DialUp:BindAddress=127.0.0.1",
            "--XmsgNode:Ethernet=tcp:127.0.0.1:" + Num(hub),
            "--XmsgNode:ProgramPort=" + Num(program), "--XmsgNode:ProgramBindAddress=127.0.0.1",
            "--XmsgNode:HdlcPort=" + Num(hdlc), "--XmsgNode:HdlcBindAddress=127.0.0.1",
            "--X25Switch:BindAddress=127.0.0.1",
        };
        for (int i = 0; i < args.Length; i++)
        {
            start.ArgumentList.Add(args[i]);
        }

        // Its own data folder, set on the child only: never the developer's real RetroFS folder.
        start.Environment["RETROFS_DATA_PATH"] = data;

        Process process = new Process { StartInfo = start };
        ModulePorts ports = new ModulePorts(tnfs, econet, driveWire, hub, dialUp, program, xotCaller);
        LiveServer server = new LiveServer(process, data, apiAddress, xotCaller, xotCallee, ports);
        TaskCompletionSource ready = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        process.OutputDataReceived += (_, e) => server.OnLine(e.Data, ready);
        process.ErrorDataReceived += (_, e) => server.OnLine(e.Data, ready);
        process.Start();
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();

        // Wait on the server's own line, with a deadline; never a fixed sleep.
        Task done = await Task.WhenAny(ready.Task, Task.Delay(TimeSpan.FromSeconds(90)));
        if (done != ready.Task)
        {
            string log = server.Log();
            await server.DisposeAsync();
            throw new TimeoutException("RetroServer did not log \"" + ReadyMarker + "\" within 90 seconds. Its output:\n" + log);
        }

        return server;
    }

    /// <summary>
    /// Makes a connection to this server, not signed in, as RetroAdmin's sign-in window gets it.
    /// </summary>
    /// <returns>
    /// The connection.
    /// </returns>
    public ManagementConnection NewConnection()
    {
        return new ManagementConnection(new ServerConnectionSettings
        {
            Mode = ServerConnectionMode.Remote,
            Address = ApiAddress,

            // The server shows the ASP.NET Core development certificate; this flag exists for that case.
            AllowUntrustedCertificate = true,
        });
    }

    /// <summary>
    /// Makes a signed-in connection the tests use to ask the server what is true, beside the window under test.
    /// </summary>
    /// <returns>
    /// The signed-in connection.
    /// </returns>
    public async Task<ManagementConnection> OracleAsync()
    {
        ManagementConnection connection = NewConnection();
        ConnectionResult result = await connection.ConnectAsync(AdminUser, AdminPassword);
        Assert.That(result.Connected, Is.True, "the test's own sign-in failed: " + result.Message);
        return connection;
    }

    /// <summary>
    /// Asks the server which protocol servers run now.
    /// </summary>
    /// <param name="oracle">
    /// A signed-in connection.
    /// </param>
    /// <param name="name">
    /// The protocol's short name (tnfs, econet, drivewire, xmsghub, xmsgnode, dialup, x25switch).
    /// </param>
    /// <returns>
    /// The protocol's state as the server reports it.
    /// </returns>
    public static async Task<ProtocolServerStateDto> StateOfAsync(ManagementConnection oracle, string name)
    {
        ApiResponse<List<ProtocolServerStateDto>>? all = await oracle.Api.GetProtocolServersAsync();
        Assert.That(all is { Success: true, Data: not null }, Is.True, "the server did not list its protocol servers: " + all?.Error?.Message);
        List<ProtocolServerStateDto> list = all!.Data!;
        for (int i = 0; i < list.Count; i++)
        {
            if (list[i].Name == name)
            {
                return list[i];
            }
        }

        Assert.Fail("the server does not list a protocol server called " + name);
        return null!;
    }

    /// <summary>
    /// Gets everything the server has written so far, for a failure message.
    /// </summary>
    /// <returns>
    /// The lines, one per row.
    /// </returns>
    public string Log()
    {
        lock (_logLock)
        {
            return string.Join("\n", _log);
        }
    }

    /// <summary>
    /// Stops the server (by its own process id, with the processes it started) and deletes its data folder.
    /// </summary>
    /// <returns>
    /// A task that completes when the server is gone.
    /// </returns>
    public async ValueTask DisposeAsync()
    {
        try
        {
            if (!_process.HasExited)
            {
                _process.Kill(entireProcessTree: true);
                await _process.WaitForExitAsync(new CancellationTokenSource(TimeSpan.FromSeconds(15)).Token);
            }
        }
        finally
        {
            _process.Dispose();
        }

        // The server may hold its log file for a moment after it ends (and a virus scanner may too): try for two
        // seconds, then say so in the test output rather than hide it.
        for (int attempt = 0; attempt < 100; attempt++)
        {
            try
            {
                if (Directory.Exists(DataPath))
                {
                    Directory.Delete(DataPath, true);
                }

                return;
            }
            catch (IOException) when (attempt < 99)
            {
                await Task.Delay(20);
            }
            catch (IOException ex)
            {
                TestContext.Out.WriteLine("Could not delete " + DataPath + ": " + ex.Message);
            }
        }
    }

    private void OnLine(string? line, TaskCompletionSource ready)
    {
        if (string.IsNullOrEmpty(line))
        {
            return;
        }

        lock (_logLock)
        {
            _log.Add(line);
        }

        if (line.Contains(ReadyMarker, StringComparison.Ordinal))
        {
            ready.TrySetResult();
        }
    }

    private static string Num(int n) => n.ToString(CultureInfo.InvariantCulture);

    // The RetroServer exe of the same build type as these tests, under src/RetroServer.Service/bin.
    private static string FindServerExe()
    {
#if DEBUG
        const string configuration = "Debug";
#else
        const string configuration = "Release";
#endif
        string dir = TestContext.CurrentContext.TestDirectory;
        while (!File.Exists(Path.Combine(dir, "RetroServer.slnx")) && Directory.GetParent(dir) != null)
        {
            dir = Directory.GetParent(dir)!.FullName;
        }

        // The framework folder is the one this test assembly was built for: the same Directory.Build.props sets both.
        string framework = Path.GetFileName(TestContext.CurrentContext.TestDirectory.TrimEnd(Path.DirectorySeparatorChar));
        string exe = Path.Combine(dir, "RetroServer.Service", "bin", configuration, framework, OperatingSystem.IsWindows() ? "RetroServer.exe" : "RetroServer");
        Assert.That(File.Exists(exe), Is.True, "RetroServer is not built at " + exe + ": build the solution first");
        return exe;
    }

    // A port the system says is free now, for TCP (and UDP too when asked), not one of a developer's own server.
    //
    // A port for both is asked of UDP first, then checked for TCP. Asked of TCP and checked
    // for UDP, a whole set-up fails now and then with "no free port found in 50 tries". Measured: Windows
    // hands out TCP ports one after another, one counter for every program on the PC (13162, 13163, ...), and it blocks
    // UDP in whole ranges of 100 (netsh int ipv4 show excludedportrange protocol=udp: 49152-52646 here). When the TCP
    // counter walked into such a range, every next pick failed the UDP check. UDP's own pick never gives a blocked
    // UDP port.
    private static int FreePort(HashSet<int> taken, bool udpToo)
    {
        for (int attempt = 0; attempt < 50; attempt++)
        {
            int port = udpToo ? UdpThenTcp() : TcpOnly();
            if (port == 0 || Array.IndexOf(Forbidden, port) >= 0 || !taken.Add(port))
            {
                continue;
            }

            return port;
        }

        throw new InvalidOperationException("no free port found in 50 tries");
    }

    private static int TcpOnly()
    {
        TcpListener listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        int port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        return port;
    }

    // A UDP port the system picks, that TCP can also listen on; 0 when TCP cannot.
    private static int UdpThenTcp()
    {
        using UdpClient udp = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0));
        int port = ((IPEndPoint)udp.Client.LocalEndPoint!).Port;
        TcpListener listener = new TcpListener(IPAddress.Loopback, port);
        try
        {
            listener.Start();
        }
        catch (SocketException)
        {
            return 0;
        }

        listener.Stop();
        return port;
    }
}
