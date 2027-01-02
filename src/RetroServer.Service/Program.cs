//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen 
// RetroCore Labs — https://github.com/RetroCoreLabs
// RetroFS -- Accessing yesterday's data with today's standards"
//

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Hosting.WindowsServices;
using Microsoft.Extensions.Configuration.Json;
using Microsoft.Extensions.Logging;
using OpenTelemetry.Exporter;
using OpenTelemetry.Logs;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using RetroIO.Protocols.Econet.FileServer.Users;
using RetroIO.Protocols.Econet.Server;
using RetroIO.Protocols.Tnfs.Server;
using RetroIO.Server;
using RetroIO.Server.Hosting;
using RetroIO.Server.Hosting.Configuration;
using RetroIO.Storage.Utilities;

namespace RetroServer.Service;

public class Program
{
    public static async Task<int> Main(string[] args)
    {
        if (WantsHelp(args))
        {
            PrintHelp();
            return 0;
        }

        // --version: which build this is, and nothing else started (the same rule as --help).
        if (WantsVersion(args))
        {
            Console.WriteLine(BuildIdentity.Describe());
            return 0;
        }

        if (TryGetServiceCommand(args, out string command))
        {
            return ServiceInstaller.Run(command);
        }

        // The settings that RetroAdmin saves in appsettings.json belong to the data folder, like every other setting. They
        // were written in the folder the server was started from: another start folder gave other settings, and a service
        // may not write beside its program.
        string dataFolder = PathHelper.GetRetroFSPath();
        Directory.CreateDirectory(dataFolder);
        BringSettings(dataFolder);

        WebApplicationBuilder builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            Args = args,
            ContentRootPath = dataFolder,
        });

        // No-op when launched from a console; wires up the Service Control Manager lifetime when
        // the SCM started us. One binary, both roles, decided at runtime -- there is no flag and
        // no second executable.
        builder.Host.UseWindowsService();

        // The settings file beside the program, at the lowest priority (the one in the data folder, the
        // environment and the command line all still win). Without it, starting the program from any
        // other folder loses the file, and with it the log levels: 16,035 log lines in 45 seconds
        // instead of 135.
        JsonConfigurationSource besideProgram = new JsonConfigurationSource
        {
            Path = Path.Combine(AppContext.BaseDirectory, "appsettings.json"),
            Optional = true,
            ReloadOnChange = true
        };
        besideProgram.ResolveFileProvider();
        builder.Configuration.Sources.Insert(0, besideProgram);

        builder.Configuration.AddJsonFile("appsettings.json", optional: true, reloadOnChange: true);
        string[] managementUrls = ResolveManagementUrls(builder.Configuration);
        bool standardAddresses = managementUrls.Length == 0;
        string? noCertificate = null;
        if (standardAddresses)
        {
            // Nobody named an address: the plain one always, and the secure one when this computer has a certificate.
            // Kestrel is asked, not the certificate store: only Kestrel knows which certificate it takes. A computer
            // without the .NET SDK has none, and the server used to stop there. Both addresses are for this computer only.
            managementUrls = new[] { DefaultHttpUrl };
            builder.WebHost.ConfigureKestrel(kestrel =>
            {
                kestrel.ListenLocalhost(DefaultHttpPort);
                try
                {
                    kestrel.ListenLocalhost(DefaultHttpsPort, listen => listen.UseHttps());
                    managementUrls = new[] { DefaultHttpUrl, DefaultHttpsUrl };
                }
                catch (InvalidOperationException ex)
                {
                    noCertificate = ex.Message;
                }
            });
        }
        else
        {
            builder.WebHost.UseUrls(managementUrls);
        }

        builder.Logging.AddConsole();

        // C7: when the start fails, the host's own "Hosting failed to start" line carries the whole stack trace. On a
        // console that is replaced by the plain message below (ManagementStartFailure), so the host's category is kept
        // off the console there. A Windows service has no console; its log keeps everything. Protocol servers that fail
        // are logged by their switch under their own category, so nothing else is lost on the console.
        if (!WindowsServiceHelpers.IsWindowsService())
        {
            builder.Logging.AddFilter<Microsoft.Extensions.Logging.Console.ConsoleLoggerProvider>(
                "Microsoft.Extensions.Hosting.Internal.Host", LogLevel.None);
        }
        builder.Logging.SetMinimumLevel(LogLevel.Debug);

        // Banners write to the console, which a service does not have.
        RetroServerOptions options = new RetroServerOptions
        {
            PrintBanners = !WindowsServiceHelpers.IsWindowsService()
        };

        // The management API's own settings. Today's values stay the defaults: the Swagger page on,
        // 1000 log lines kept. A value that is not understood is reported and the default kept.
        string? swagger = builder.Configuration["Management:Swagger"];
        if (!string.IsNullOrEmpty(swagger))
        {
            if (bool.TryParse(swagger, out bool swaggerOn))
            {
                options.EnableSwagger = swaggerOn;
            }
            else
            {
                Console.WriteLine($"Management:Swagger '{swagger}' is not true or false; the Swagger page stays on.");
            }
        }

        string? logLines = builder.Configuration["Management:LogLines"];
        if (!string.IsNullOrEmpty(logLines))
        {
            if (int.TryParse(logLines, out int kept) && kept > 0)
            {
                options.MaxLogEntries = kept;
            }
            else
            {
                Console.WriteLine($"Management:LogLines '{logLines}' is not a number above 0; {options.MaxLogEntries} lines are kept.");
            }
        }

        builder.Services.AddRetroServer(builder.Configuration, builder.Logging, options);

        AddOpenTelemetryExport(builder);

        WebApplication app = builder.Build();

        // Authentication and authorization, before anything is dispatched.
        app.UseRetroServer(options);

        app.MapRetroServer(options);

        // Health check for a container or a service monitor: "OK" once the host is up, no login
        // needed and nothing about the server given away (docs/DOCKER.md).
        app.MapGet("/health", () => "OK").AllowAnonymous();

        // Which build this is, the same line as --version, so RetroAdmin's sign-in window can show
        // the server's version before anyone has signed in. It names the
        // version and commit and nothing else - no configuration, users or paths.
        app.MapGet("/version", () => BuildIdentity.Describe()).AllowAnonymous();

        await RetroIdpBootstrap.InitializeAsync(app.Services);
        await EconetUserBootstrap.EnsureProfilesAsync(app.Services.GetRequiredService<RetroIO.Identity.IRetroIDP>());

        // Which build is running, in the log as well, since a service has no console for the banner.
        app.Logger.LogInformation("{Build}", BuildIdentity.Describe());

        // A management port another program holds, or an https address with no certificate,
        // used to end the server with a stack trace. Now the user gets one message that names the address and the
        // reason, and the program ends with its own exit code. A protocol server that cannot start (a taken TNFS,
        // Econet or DriveWire port) does not get here: only that server is marked failed and the rest runs.
        try
        {
            await app.StartAsync();
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            string message = ManagementStartFailure.Describe(ex, managementUrls);
            // On a console it is written once, plainly; a Windows service has no console, so it goes to the log.
            if (options.PrintBanners)
            {
                Console.Error.WriteLine(message);
            }
            else
            {
                app.Logger.LogCritical("{Message}", message);
            }

            return ManagementStartFailure.ExitCode;
        }

        if (noCertificate != null)
        {
            app.Logger.LogInformation(
                "No secure address ({Url}): this computer has no certificate for it. {Plain} is in use. {Reason}",
                DefaultHttpsUrl, DefaultHttpUrl, noCertificate);
        }

        if (options.PrintBanners)
        {
            ConsoleBox.Top();
            ConsoleBox.Title("RetroFS Management API");
            ConsoleBox.Divider();
            ConsoleBox.LabelValue("  Build:             ", BuildIdentity.Short);
            for (int i = 0; i < managementUrls.Length; i++)
            {
                ConsoleBox.LabelValue($"  URL {i + 1}:             ", managementUrls[i]);
            }

            ConsoleBox.LabelValue("  Swagger UI:        ", managementUrls[^1] + "/swagger");

            // Warn, never block: a built-in account that still takes the public
            // default password is named here for as long as it does.
            string[] open = await RetroIdpBootstrap.AccountsWithDefaultPasswordAsync(
                app.Services.GetRequiredService<RetroIO.Identity.IRetroIDP>());
            for (int i = 0; i < open.Length; i++)
            {
                ConsoleBox.LabelValue("  WARNING:           ", open[i] + " still has the default password");
            }

            ConsoleBox.Bottom();
        }

        await app.WaitForShutdownAsync();
        return 0;
    }

    /// <summary>
    /// Gives a data folder without an appsettings.json the one in use until now.
    /// </summary>
    /// <param name="dataFolder">
    /// The data folder.
    /// </param>
    /// <remarks>
    /// The start folder first, then the program's own: the order in which the two used to win.
    /// </remarks>
    private static void BringSettings(string dataFolder)
    {
        string target = Path.Combine(dataFolder, "appsettings.json");
        string[] sources = { Environment.CurrentDirectory, AppContext.BaseDirectory };
        for (int i = 0; i < sources.Length && !File.Exists(target); i++)
        {
            string source = Path.Combine(sources[i], "appsettings.json");
            if (File.Exists(source))
            {
                File.Copy(source, target);
            }
        }
    }

    /// <summary>
    /// Port of the plain management address, used when no address is configured. On macOS, 5000 belongs to AirPlay.
    /// </summary>
    private static readonly int DefaultHttpPort = OperatingSystem.IsMacOS() ? 5050 : 5000;

    /// <summary>
    /// Port of the secure management address, used when no address is configured and there is a certificate.
    /// </summary>
    private const int DefaultHttpsPort = 5001;

    /// <summary>
    /// The plain management address, for this computer only.
    /// </summary>
    internal static readonly string DefaultHttpUrl = "http://localhost:" + DefaultHttpPort;

    /// <summary>
    /// The secure management address, for this computer only.
    /// </summary>
    private const string DefaultHttpsUrl = "https://localhost:5001";

    /// <summary>
    /// Configuration key that overrides those addresses.
    /// </summary>
    /// <remarks>
    /// Pass <c>--Management:Urls=http://localhost:5100;https://localhost:5101</c> to move the
    /// management API off the standard ports. Needed because they were fixed constants: a second
    /// RetroServer could not run alongside the first, which made any test that spawns one
    /// intermittently fail against a developer's own running instance.
    /// </remarks>
    private const string ManagementUrlsKey = "Management:Urls";

    /// <summary>
    /// Resolves the addresses to bind, honouring the configuration override.
    /// </summary>
    /// <param name="configuration">
    /// Host configuration.
    /// </param>
    /// <returns>
    /// Addresses to bind; empty when none is configured, and the standard ones are used.
    /// </returns>
    private static string[] ResolveManagementUrls(IConfiguration configuration)
    {
        string? configured = configuration[ManagementUrlsKey];

        if (string.IsNullOrWhiteSpace(configured)) return Array.Empty<string>();

        return configured.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
    }

    /// <summary>
    /// Recognises the service registration switches.
    /// </summary>
    /// <param name="args">
    /// Raw command line arguments.
    /// </param>
    /// <param name="command">
    /// Set to "install" or "uninstall" when one was given.
    /// </param>
    /// <returns>
    /// True when the command line asks to register or remove the service.
    /// </returns>
    private static bool TryGetServiceCommand(string[] args, out string command)
    {
        command = string.Empty;

        for (int i = 0; i < args.Length; i++)
        {
            if (string.Equals(args[i], "--install", StringComparison.OrdinalIgnoreCase))
            {
                command = "install";
                return true;
            }

            if (string.Equals(args[i], "--uninstall", StringComparison.OrdinalIgnoreCase))
            {
                command = "uninstall";
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// True when the command line asks for the build identity rather than a server run.
    /// </summary>
    /// <param name="args">
    /// Raw command line arguments.
    /// </param>
    /// <returns>
    /// True for --version.
    /// </returns>
    private static bool WantsVersion(string[] args)
    {
        for (int i = 0; i < args.Length; i++)
        {
            if (string.Equals(args[i], "--version", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// True when the command line asks for usage text rather than a server run.
    /// </summary>
    /// <param name="args">
    /// Raw command line arguments.
    /// </param>
    /// <returns>
    /// True if usage was requested.
    /// </returns>
    /// <remarks>
    /// Accepts the three spellings people actually type. Checked before the host is built so
    /// --help never has to start listeners, touch the config files or create the data directory
    /// just to print text.
    /// </remarks>
    private static bool WantsHelp(string[] args)
    {
        for (int i = 0; i < args.Length; i++)
        {
            string a = args[i];

            if (string.Equals(a, "--help", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(a, "-h", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(a, "/?", StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Sends every part's metrics and log to an OpenTelemetry collector, when one is configured.
    /// </summary>
    /// <param name="builder">
    /// The host builder.
    /// </param>
    /// <remarks>
    /// Off unless <c>Telemetry:OtlpEndpoint</c> is set to the collector's OTLP/HTTP address (for
    /// example <c>http://collector:4318</c>). The metrics are every RetroIO part's meter
    /// (<c>RetroIO.*</c>, the <c>RetroTelemetry</c> shape); the log is RetroServer's log, with the
    /// record attributes, which <c>RetroTelemetry</c> puts in a logger scope.
    /// </remarks>
    private static void AddOpenTelemetryExport(WebApplicationBuilder builder)
    {
        string? configured = builder.Configuration["Telemetry:OtlpEndpoint"];
        if (string.IsNullOrWhiteSpace(configured))
        {
            return;
        }

        if (!Uri.TryCreate(configured.TrimEnd('/') + "/", UriKind.Absolute, out Uri? baseAddress)
            || (baseAddress.Scheme != Uri.UriSchemeHttp && baseAddress.Scheme != Uri.UriSchemeHttps))
        {
            Console.WriteLine($"Telemetry:OtlpEndpoint '{configured}' is not an http or https address; nothing is exported.");
            return;
        }

        // How often the metrics are sent; 60 s is the OpenTelemetry default.
        int intervalSeconds = 60;
        string? interval = builder.Configuration["Telemetry:ExportIntervalSeconds"];
        if (!string.IsNullOrEmpty(interval) && (!int.TryParse(interval, out intervalSeconds) || intervalSeconds < 1))
        {
            Console.WriteLine($"Telemetry:ExportIntervalSeconds '{interval}' is not a number above 0; 60 is used.");
            intervalSeconds = 60;
        }

        // Over HTTP the exporter takes the full path of each signal when it is set in code.
        Uri metricsAddress = new Uri(baseAddress, "v1/metrics");
        Uri logsAddress = new Uri(baseAddress, "v1/logs");

        builder.Services.AddOpenTelemetry()
            .ConfigureResource(resource => resource.AddService("RetroServer"))
            .WithMetrics(metrics => metrics
                .AddMeter("RetroIO.*")
                .AddOtlpExporter((exporter, reader) =>
                {
                    exporter.Protocol = OtlpExportProtocol.HttpProtobuf;
                    exporter.Endpoint = metricsAddress;
                    reader.PeriodicExportingMetricReaderOptions.ExportIntervalMilliseconds = intervalSeconds * 1000;
                }));

        builder.Logging.AddOpenTelemetry(logging =>
        {
            logging.IncludeScopes = true;
            logging.AddOtlpExporter(exporter =>
            {
                exporter.Protocol = OtlpExportProtocol.HttpProtobuf;
                exporter.Endpoint = logsAddress;
            });
        });

        Console.WriteLine($"Telemetry: metrics and log go to the OpenTelemetry collector at {baseAddress}");
    }

    /// <summary>
    /// Writes the usage text.
    /// </summary>
    /// <remarks>
    /// Every switch listed here is one the server really reads. The Tnfs:, Econet:, DriveWire: and
    /// XmsgHub: keys are the exact set honoured by ProtocolConfigurationLoader.ApplyTnfsOverrides,
    /// ApplyEconetOverrides, ApplyDriveWireOverrides, ApplyXmsgHubOverrides, ApplyDialUpOverrides and ApplyX25SwitchOverrides, and
    /// the XmsgNode: keys those of ApplyXmsgNodeOverrides -- if a key is added
    /// there, add it here too, or the help lies. No key is written back into an existing file: each
    /// file is written only when it does not exist yet, and then with the keys given included.
    /// Every protocol's Enabled is false unless switched on (checked in RetroIO's *ServerConfiguration
    /// classes).
    /// </remarks>
    private static void PrintHelp()
    {
        Console.WriteLine("RetroServer -- TNFS, Econet, DriveWire, XMSG hub and node, dial-up and X.25 switch server for retro computers.");
        Console.WriteLine(BuildIdentity.Describe());
        Console.WriteLine();
        Console.WriteLine("USAGE");
        Console.WriteLine("  RetroServer [options]");
        Console.WriteLine();
        Console.WriteLine("  Run with no options to serve on the saved configuration. Settings are read");
        Console.WriteLine("  from the *-config.json files in the data directory (RetroAdmin edits them).");
        Console.WriteLine("  An option below overrides the saved value for this run only. It is written");
        Console.WriteLine("  into a file only when that file does not exist yet and is made now.");
        Console.WriteLine("  Every protocol is OFF until it is switched on (Enabled=true in its file, or the");
        Console.WriteLine("  --<Protocol>:Enabled=true option for one run).");
        Console.WriteLine();
        Console.WriteLine("OPTIONS");
        Console.WriteLine("  --help, -h, /?                  Show this text and exit.");
        Console.WriteLine("  --version                       Show the version, git commit, branch and build date, and exit.");
        Console.WriteLine("  --install                       Run as a service, with an account of its own and few rights. Needs an administrator.");
        Console.WriteLine("  --uninstall                     Remove the service again. Its settings and files stay.");
        Console.WriteLine();
        Console.WriteLine("  --Management:Urls=<url;url>     Management API addresses. (default http://localhost:5000, and https://localhost:5001 with a certificate)");
        Console.WriteLine("  --Management:Swagger=true|false The API description page /swagger. (default true)");
        Console.WriteLine("  --Management:LogLines=<n>       Log lines kept for RetroAdmin. (default 1000)");
        Console.WriteLine("  --Telemetry:ExportIntervalSeconds=<n> How often metrics are sent. (default 60)");
        Console.WriteLine("  --Telemetry:OtlpEndpoint=<url>  Send metrics and log to an OpenTelemetry collector (OTLP/HTTP, e.g. http://collector:4318). (default: off)");
        Console.WriteLine();
        Console.WriteLine("  --Tnfs:Enabled=true|false       TNFS on or off for this run.  (default false)");
        Console.WriteLine("  --Tnfs:RootDirectory=<path>     Directory served over TNFS.");
        Console.WriteLine("  --Tnfs:UdpPort=<port>           TNFS UDP port.               (default 16384)");
        Console.WriteLine("  --Tnfs:TcpPort=<port>           TNFS TCP port.               (default 16384)");
        Console.WriteLine("  --Tnfs:EnableUdp=true|false     TNFS over UDP on or off.     (default true)");
        Console.WriteLine("  --Tnfs:EnableTcp=true|false     TNFS over TCP on or off.     (default true)");
        Console.WriteLine("  --Tnfs:UdpBindAddresses=<a,b>   Addresses UDP listens on, comma separated. (default 0.0.0.0)");
        Console.WriteLine("  --Tnfs:TcpBindAddresses=<a,b>   Addresses TCP listens on, comma separated. (default 0.0.0.0)");
        Console.WriteLine("                                  127.0.0.1 keeps TNFS to this machine; ::1 and other IPv6 work too.");
        Console.WriteLine("  --Tnfs:AllowAnonymous=true|false Mounts with no user name.   (default true)");
        Console.WriteLine("  --Tnfs:AllowedAddresses=<r,r>   Client address ranges allowed, e.g. 192.168.1.0/24. (default all)");
        Console.WriteLine();
        Console.WriteLine("  --Econet:Enabled=true|false     Econet on or off for this run. (default false)");
        Console.WriteLine("  --Econet:RootDirectory=<path>   Directory served over Econet.");
        Console.WriteLine("  --Econet:UdpPort=<port>         Econet AUN UDP port.         (default 32768)");
        Console.WriteLine();
        Console.WriteLine("  DriveWire (CoCo and Dragon disks over TCP, as an emulator's Becker port connects).");
        Console.WriteLine("  Read from drivewire-config.json; these override it for this run only (the file");
        Console.WriteLine("  is written only when it does not exist yet).");
        Console.WriteLine("  --DriveWire:Enabled=<true|false>                   Run the DriveWire server. (default false)");
        Console.WriteLine("  --DriveWire:Port=<port>                            TCP port.            (default 65504)");
        Console.WriteLine("  --DriveWire:BindAddress=<address>                  Address to listen on. (default 127.0.0.1)");
        Console.WriteLine("  --DriveWire:TransactionTimeoutMilliseconds=<ms>    Byte time limit inside one request. (default 250)");
        Console.WriteLine("  --DriveWire:Drives:<n>:Path=<image>                Disk image served as drive n (0-255).");
        Console.WriteLine("  --DriveWire:Drives:<n>:ReadOnly=<true|false>       Refuse writes to drive n. (default false)");
        Console.WriteLine();
        Console.WriteLine("  XMSG Ethernet hub (a virtual Ethernet segment ND machines join over TCP, in RetroCore");
        Console.WriteLine("  with: device add ETH 0 --net=tcp:HOST:PORT). Read from xmsghub-config.json; these");
        Console.WriteLine("  override it for this run only (the file is written only when it does not exist yet).");
        Console.WriteLine("  --XmsgHub:Enabled=<true|false>              Run the hub.                 (default false)");
        Console.WriteLine("  --XmsgHub:Port=<port>                       TCP port machines join on.   (default 5010)");
        Console.WriteLine("  --XmsgHub:BindAddress=<address>             Address to listen on.        (default 127.0.0.1)");
        Console.WriteLine("  --XmsgHub:Uplink=<host:port[ tls|tls:PIN]> Also join another hub; tls for its TLS port. (default none)");
        Console.WriteLine("  --XmsgHub:UplinkLoginUser=<user>            Login on a TLS uplink (a user on the far server). (default none)");
        Console.WriteLine("  --XmsgHub:UplinkLoginPassword=<password>    Its password.                (default none)");
        Console.WriteLine("  --XmsgHub:TlsEnabled=<true|false>           Also listen on the TLS port; others must log in. (default false)");
        Console.WriteLine("  --XmsgHub:TlsPort=<port>                    The TLS port.                (default 5012)");
        Console.WriteLine("  --XmsgHub:TlsBindAddress=<address>          Address of the TLS port.     (default 127.0.0.1)");
        Console.WriteLine("  --XmsgHub:TlsCertificatePath=<file.pfx>     The hub's certificate with its key. (default none)");
        Console.WriteLine("  --XmsgHub:TlsCertificatePassword=<password> The certificate's password. (default none)");
        Console.WriteLine("  --XmsgHub:CaptureFile=<file.pcap>           Store every frame in a pcap. (default none)");
        Console.WriteLine("  --XmsgHub:FrameBufferSize=<n>               Recent frames kept for the admin UI. (default 4096)");
        Console.WriteLine("  --XmsgHub:LogBufferSize=<n>                 Recent log lines kept.       (default 1000)");
        Console.WriteLine("  --XmsgHub:StatusIntervalSeconds=<s>         Seconds between status lines. (default 10)");
        Console.WriteLine();
        Console.WriteLine("  Dial-up ISP (an emulated machine dials in with its modem: ATDT host:port. Each call gets");
        Console.WriteLine("  a text login; only users with the dial-up right get in, then SLIP onto one subnet with a");
        Console.WriteLine("  NAT to the internet; .2 on the subnet reaches this computer). Read from dialup-config.json;");
        Console.WriteLine("  these override it for this run only.");
        Console.WriteLine("  --DialUp:Enabled=<true|false>               Run the dial-up ISP.         (default false)");
        Console.WriteLine("  --DialUp:Port=<port>                        TCP port the modem dials.    (default 6400)");
        Console.WriteLine("  --DialUp:BindAddress=<address>              Address to listen on.        (default 127.0.0.1)");
        Console.WriteLine("  --DialUp:MaxCalls=<n>                       Most calls at once.          (default 32)");
        Console.WriteLine("  --DialUp:Network=<a.b.c.d>                  The callers' subnet.         (default 10.42.0.0)");
        Console.WriteLine("  --DialUp:PrefixLength=<n>                   Its prefix length, 8 to 29.  (default 24)");
        Console.WriteLine("  --DialUp:Greeting=<text>                    Shown before the login.      (default RetroServer ISP)");
        Console.WriteLine();
        Console.WriteLine("  X.25 switch (a copy of RetroX25's x25switch, with its telnet management console and");
        Console.WriteLine("  monitoring stream; ports, routes and users come from an x25switch configuration file). Read");
        Console.WriteLine("  from x25switch-config.json; these override it for this run only.");
        Console.WriteLine("  --X25Switch:Enabled=<true|false>            Run the switch.              (default false)");
        Console.WriteLine("  --X25Switch:ConfigFile=<file>               The x25switch configuration; relative to the data folder. (default none)");
        Console.WriteLine("  --X25Switch:BindAddress=<address>           Where the console and stream listen. (default 127.0.0.1)");
        Console.WriteLine();
        Console.WriteLine("  XMSG node (RetroServer as an XMSG machine: it joins the hub, and client and server");
        Console.WriteLine("  programs such as retro-chat and retro-chat-server connect to it). Read from");
        Console.WriteLine("  xmsgnode-config.json; these override it for this run only.");
        Console.WriteLine("  --XmsgNode:Enabled=<true|false>             Run the node.                (default false)");
        Console.WriteLine("  --XmsgNode:SystemNumber=<n>                 RetroServer's system number. (required)");
        Console.WriteLine("  --XmsgNode:PeerSystemNumber=<n>             The machine it is set up for; others may call too. (required)");
        Console.WriteLine("  --XmsgNode:EthernetEnabled=<true|false>     Use the Ethernet hub. (default on only when no link switch is given)");
        Console.WriteLine("  --XmsgNode:Ethernet=<spec>                  Segment to join.             (default tcp:127.0.0.1:5010)");
        Console.WriteLine("  --XmsgNode:HdlcTcpEnabled=<true|false>      Use an HDLC line over TCP.   (default false)");
        Console.WriteLine("  --XmsgNode:HdlcTcpMode=<tcp_client|tcp_server>  Connect out, or wait on 127.0.0.1. (default tcp_client)");
        Console.WriteLine("  --XmsgNode:HdlcHost=<host>                  Host to connect to (tcp_client). (default 127.0.0.1)");
        Console.WriteLine("  --XmsgNode:HdlcPort=<port>                  Port to connect to or wait on. (default 10362)");
        Console.WriteLine("  --XmsgNode:HdlcMaxLines=<n>                 Machines that may call at once (tcp_server), 1-256. (default 16)");
        Console.WriteLine("  --XmsgNode:HdlcIdleSeconds=<n>              Seconds a caller has to bring its link up, 1-3600. (default 60)");
        Console.WriteLine("  --XmsgNode:HdlcLinks=<list>                 More HDLC lines over TCP, any number at once:");
        Console.WriteLine("                                              'in 100, out 103 10.0.0.5:10362' - 100 dials in to HdlcPort,");
        Console.WriteLine("                                              we dial 103. End an entry with plain (default), tls, or");
        Console.WriteLine("                                              tls:PIN (dial-out: the far certificate's SHA-256). (default none)");
        Console.WriteLine("  --XmsgNode:HdlcBindAddress=<address>        Address the HDLC listener waits on; not 127.0.0.1 only with tls lines. (default 127.0.0.1)");
        Console.WriteLine("  --XmsgNode:HdlcLoginUser=<name>             User this node logs in as on its tls dial-out lines. (default none)");
        Console.WriteLine("  --XmsgNode:HdlcLoginPassword=<password>     That user's password.");
        Console.WriteLine("  --XmsgNode:TlsCertificatePath=<file.pfx>    The node's TLS certificate with its key. (default none)");
        Console.WriteLine("  --XmsgNode:TlsCertificatePassword=<password> The certificate file's password.");
        Console.WriteLine("  --XmsgNode:HdlcSerialEnabled=<true|false>   Use an HDLC line on a serial port. (default false)");
        Console.WriteLine("  --XmsgNode:SerialPort=<name>                Serial port, such as COM3 (8N1).");
        Console.WriteLine("  --XmsgNode:SerialSpeed=<bits per second>    9600 to 921600.              (default 115200)");
        Console.WriteLine("  --XmsgNode:ReachedThrough=<m:n,...>         Machines reached through a neighbour, such as 102:100. (default none)");
        Console.WriteLine("  --XmsgNode:FrameLogEnabled=<true|false>     Log every raw frame on every link. (default false)");
        Console.WriteLine("  --XmsgNode:FrameLogPath=<file>              Where the frame log goes.");
        Console.WriteLine("  --XmsgNode:FrameLogMaxBytes=<n>             Size before the log starts a new file. (default 10485760)");
        Console.WriteLine("  --XmsgNode:FrameLogFiles=<n>                Old frame log files kept.    (default 3)");
        Console.WriteLine("  --XmsgNode:ProgramBindAddress=<address>     Address programs connect to; not 127.0.0.1 only with TLS. (default 127.0.0.1)");
        Console.WriteLine("  --XmsgNode:ProgramTlsEnabled=<true|false>   TLS on the program port; programs on other computers log in. (default false)");
        Console.WriteLine("  --XmsgNode:ProgramPort=<port>               Port programs connect to.    (default 5011)");
        Console.WriteLine("  --XmsgNode:ProgramToken=<secret>            Secret programs must send.   (default none = insecure)");
        Console.WriteLine("  --XmsgNode:ProgramLogMinimum=<level>        Lowest program log level kept. (default Information)");
        Console.WriteLine("  --XmsgNode:Motd=<text>                      Middle line of the TAD login banner.");
        Console.WriteLine("  --XmsgNode:FileServerEnabled=<true|false>   Serve files as *FA-SERVER (the COSMOS file server). (default false)");
        Console.WriteLine("  --XmsgNode:FileServerProvider=<native|tnfs> Kind of storage the files are in.");
        Console.WriteLine("  --XmsgNode:FileServerUri=<folder|tnfs://host:port/path>  Where the files are.");
        Console.WriteLine("  --XmsgNode:FileServerMountRef=<volume id>   Serve a volume from mounts.json instead of the two above.");
        Console.WriteLine();
        Console.WriteLine("ENVIRONMENT");
        Console.WriteLine($"  {PathHelper.DataPathEnvironmentVariable,-30}  Overrides the data directory holding the");
        Console.WriteLine($"  {string.Empty,-30}  configuration, identity store and logs.");
        Console.WriteLine();
        Console.WriteLine("DATA DIRECTORY");
        Console.WriteLine($"  {PathHelper.GetRetroFSPath()}");
        Console.WriteLine();
        Console.WriteLine("EXAMPLES");
        Console.WriteLine("  RetroServer");
        Console.WriteLine("  RetroServer --Tnfs:UdpPort=16385 --Tnfs:RootDirectory=D:\\disks");
        Console.WriteLine("  RetroServer --Econet:UdpPort=32768");
        Console.WriteLine("  RetroServer --DriveWire:Drives:0:Path=D:\\disks\\NOS9_6809_L1_v030300_coco1_becker.dsk");
        Console.WriteLine("  RetroServer --XmsgHub:Enabled=true --XmsgHub:CaptureFile=run.pcap");
        Console.WriteLine("  RetroServer --XmsgHub:Enabled=true --XmsgNode:Enabled=true --XmsgNode:SystemNumber=19998 --XmsgNode:PeerSystemNumber=102");
    }
}
