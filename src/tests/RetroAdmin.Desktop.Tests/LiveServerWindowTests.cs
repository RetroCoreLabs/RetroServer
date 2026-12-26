//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs
// RetroFS -- Accessing yesterday's data with today's standards
//

using System.Net.Sockets;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Headless.NUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using RetroAdmin.Desktop.Services.ServerControl;
using RetroAdmin.Desktop.ViewModels;
using RetroAdmin.Desktop.Views;
using RetroFrame.Avalonia.Controls;
using RetroIO.Management.Contracts;

namespace RetroAdmin.Desktop.Tests;

/// <summary>
/// RetroAdmin's real windows (sign-in, main window, every page) against a real RetroServer, checked the way a person
/// checks them: what the screen shows, what can be pressed, and what the server says afterwards.
/// </summary>
/// <remarks>
/// <para>
/// Ronny, 2026-12-25: the X.25 switch could not be switched on in RetroAdmin, and he had to find it by hand. The tests
/// that existed then checked view models and bindings against no server at all, so a switch the server refused looked
/// fine. These tests sign in through the sign-in window, press the buttons on the pages, and ask the server (with a
/// second, separate connection) whether what the page claims is true.
/// </para>
/// <para>
/// One server for the whole fixture (<see cref="LiveServer"/>: its own data folder under the temp folder and its own
/// ports). The tests run in order because each leaves the server in the state the next starts from (all modules off
/// but TNFS, then the X.25 switch on with two ports). Pictures of every page go to live-pages under the test output.
/// </para>
/// </remarks>
[TestFixture]
[NonParallelizable]
[Category("Integration")]
[Category("ProcessSpawn")]
public class LiveServerWindowTests
{
    // How long the server may take to start or stop a module, or a page to show what it read.
    private const double Slow = 30;

    // The modules in the Modules page's order: the row's name on screen, its key, and the server's name for it (null
    // for the COSMOS file server, which runs inside the XMSG node and has no protocol server of its own).
    private static readonly (string Name, string Key, string? Server)[] Modules =
    {
        ("TNFS", ModulesViewModel.Tnfs, "tnfs"),
        ("Econet", ModulesViewModel.Econet, "econet"),
        ("DriveWire", ModulesViewModel.DriveWire, "drivewire"),
        ("XMSG hub", ModulesViewModel.XmsgHub, "xmsghub"),
        ("XMSG node", ModulesViewModel.XmsgNode, "xmsgnode"),
        ("COSMOS file server", ModulesViewModel.CosmosFileServer, null),
        ("Dial-up", ModulesViewModel.DialUp, "dialup"),
        ("X.25 switch", ModulesViewModel.X25Switch, "x25switch"),
    };

    private LiveServer _server = null!;

    [OneTimeSetUp]
    public async Task StartServer()
    {
        _server = await LiveServer.StartAsync();
        TestContext.Out.WriteLine("RetroServer pid " + _server.ProcessId + ", data folder " + _server.DataPath);
    }

    [OneTimeTearDown]
    public async Task StopServer()
    {
        if (_server != null)
        {
            TestContext.Out.WriteLine("Server output:\n" + _server.Log());
            await _server.DisposeAsync();
        }
    }

    /// <summary>
    /// Sign in through the sign-in window; the Overview then shows a card for every module, and each card says what
    /// the server says: TNFS running (it was started on), every other module off.
    /// </summary>
    [AvaloniaTest]
    [Order(1)]
    public async Task SignIn_ThenOverview_ShowsEveryModuleWithItsRealState()
    {
        using UiProblemLog problems = new UiProblemLog();
        await using ManagementConnection oracle = await _server.OracleAsync();
        await using ManagementConnection connection = _server.NewConnection();
        (MainWindow window, MainWindowViewModel shell) = await SignInAsync(connection);
        try
        {
            ClickSide(window, "Overview");
            DashboardView overview = await OnScreen<DashboardView>(window);
            for (int i = 0; i < Modules.Length; i++)
            {
                (string name, string key, string? server) = Modules[i];
                string expected = "Off";
                if (server != null)
                {
                    ProtocolServerStateDto state = await LiveServer.StateOfAsync(oracle, server);
                    expected = state.Enabled
                        ? (state.Running ? "Running" : "On, but not running (restart RetroServer?)")
                        : (state.Running ? OverviewCard.RunningThoughOffText : "Off");
                }

                await LiveUi.WaitUntil(() => CardState(overview, key) == expected, Slow,
                    "the Overview card of " + name + " to say " + expected + ", as the server says",
                    () => "it says: " + CardState(overview, key));
            }

            // TNFS was switched on for this run only (--Tnfs:Enabled=true): it runs with its saved switch off. The card
            // said "Off" for it until 2026-12-25.
            ProtocolServerStateDto tnfs = await LiveServer.StateOfAsync(oracle, "tnfs");
            Assert.That(tnfs.Running && !tnfs.Enabled, Is.True, "the test needs TNFS running with its saved switch off");
            Assert.That(CardState(overview, ModulesViewModel.Tnfs), Is.EqualTo(OverviewCard.RunningThoughOffText));
            Assert.That(LiveUi.Shows(overview, "1 of 8 modules running"), Is.True, "the summary line counts the running module:\n" + LiveUi.TextOf(overview));
            LiveUi.Picture(window, "01-overview");
            Assert.That(problems.Problems(), Is.Empty, "Avalonia reported problems");
        }
        finally
        {
            Close(window, shell);
        }
    }

    /// <summary>
    /// The Modules page, for every module: switch it on and Save, then the server runs it, the side panel has its entry
    /// and the Overview card says Running; switch it off and Save, and all three go back. A module that cannot start
    /// must show the server's reason on screen; a save that says nothing is a failure.
    /// </summary>
    [AvaloniaTest]
    [Order(2)]
    public async Task ModulesPage_EveryModule_OnAndOff_IsWhatTheServerDoes()
    {
        using UiProblemLog problems = new UiProblemLog();
        await using ManagementConnection oracle = await _server.OracleAsync();
        await using ManagementConnection connection = _server.NewConnection();
        (MainWindow window, MainWindowViewModel shell) = await SignInAsync(connection);
        List<string> couldNotStart = new List<string>();
        try
        {
            // Every module as a fresh install has it: nothing is set through the API first (RetroServer BUGS B1 was a
            // fresh node that could not be switched on). Each one is switched on, off and on again on a server that is
            // already running, and each time the system's own socket table must agree (ModulePorts): on is a port
            // really listened on, off is the port really closed again.
            for (int i = 0; i < Modules.Length; i++)
            {
                (string name, string key, string? server) = Modules[i];
                if (key == ModulesViewModel.CosmosFileServer)
                {
                    continue;
                }

                ProtocolServerStateDto first = await LiveServer.StateOfAsync(oracle, server!);
                bool startsOn = first.Enabled;
                await ExpectServing(key, first.Running);
                if (first.Running && !first.Enabled)
                {
                    // Run for this test only with its saved switch off (TNFS, --Tnfs:Enabled=true): its switch is saved on
                    // first, so the cycle below starts from a module that is on in every sense.
                    Assert.That(await SwitchAsync(window, oracle, name, key, server, true, couldNotStart), Is.True, name + " saved on");
                    startsOn = true;
                }
                bool[] steps = { !startsOn, startsOn, !startsOn, startsOn };
                for (int s = 0; s < steps.Length; s++)
                {
                    bool did = await SwitchAsync(window, oracle, name, key, server, steps[s], couldNotStart);
                    if (steps[s] && !did)
                    {
                        // Not started, with the server's reason on screen (in couldNotStart): the rest of this module
                        // cannot be checked.
                        break;
                    }

                    await ExpectServing(key, steps[s]);
                }
            }

            // The COSMOS file server runs inside the XMSG node. Switched on alone while the node is off, the page switches
            // the node on too, the file server answers with its packs, and the "ND disk packs" page lists them.
            Assert.That((await LiveServer.StateOfAsync(oracle, "xmsgnode")).Enabled, Is.False, "the node is off before the file server is switched on");
            await SwitchAsync(window, oracle, "COSMOS file server", ModulesViewModel.CosmosFileServer, null, true, couldNotStart);
            await ExpectServing(ModulesViewModel.XmsgNode, true);
            await ExpectPacks(window, oracle, true);
            await SwitchAsync(window, oracle, "COSMOS file server", ModulesViewModel.CosmosFileServer, null, false, couldNotStart);
            await ExpectPacks(window, oracle, false);
            await SwitchAsync(window, oracle, "COSMOS file server", ModulesViewModel.CosmosFileServer, null, true, couldNotStart);
            await ExpectPacks(window, oracle, true);

            // The node cannot be switched off under a file server that stays on: the page says why and sends nothing.
            ClickSide(window, "Modules");
            ModulesView modules = await OnScreen<ModulesView>(window);
            LiveUi.Press(ToggleOf(modules, "XMSG node"));
            LiveUi.Press(LiveUi.ButtonWith(modules, "Save"));
            AppFrame frame = window.FindControl<AppFrame>("Frame")!;
            await LiveUi.WaitUntil(() => !string.IsNullOrEmpty(frame.ErrorMessage), Slow, "the page to refuse switching the node off under the file server");
            Assert.That(frame.ErrorMessage, Does.Contain("runs inside the XMSG node"), "the reason in plain words");
            Assert.That((await LiveServer.StateOfAsync(oracle, "xmsgnode")).Running, Is.True, "the refused save left the node running");
            ButtonPress(modules, "Cancel");

            // File server off, then the node off: both really stop; the node on again leaves the file server off.
            await SwitchAsync(window, oracle, "COSMOS file server", ModulesViewModel.CosmosFileServer, null, false, couldNotStart);
            await ExpectPacks(window, oracle, false);
            await SwitchAsync(window, oracle, "XMSG node", ModulesViewModel.XmsgNode, "xmsgnode", false, couldNotStart);
            await ExpectServing(ModulesViewModel.XmsgNode, false);
            await SwitchAsync(window, oracle, "XMSG node", ModulesViewModel.XmsgNode, "xmsgnode", true, couldNotStart);
            await ExpectServing(ModulesViewModel.XmsgNode, true);
            await ExpectPacks(window, oracle, false);
            await SwitchAsync(window, oracle, "XMSG node", ModulesViewModel.XmsgNode, "xmsgnode", false, couldNotStart);

            Assert.That(problems.Problems(), Is.Empty, "Avalonia reported problems");
            Assert.That(couldNotStart, Is.Empty, "modules that did not start here (the page showed the server's reason)");
        }
        finally
        {
            Close(window, shell);
        }
    }

    /// <summary>
    /// The X.25 switch Settings page opens with its controls on screen and filled from the server. A port and a route
    /// are added there and saved; the restart question is answered; then the server's file has them and the running
    /// switch has the new port, so it really restarted.
    /// </summary>
    [AvaloniaTest]
    [Order(3)]
    public async Task X25Settings_AddAPort_Save_Restart_TheSwitchHasIt()
    {
        using UiProblemLog problems = new UiProblemLog();
        await using ManagementConnection oracle = await _server.OracleAsync();
        await using ManagementConnection connection = _server.NewConnection();
        (MainWindow window, MainWindowViewModel shell) = await SignInAsync(connection);
        try
        {
            // Switched on from the Modules page, as a person does on a fresh install.
            if (!(await LiveServer.StateOfAsync(oracle, "x25switch")).Running)
            {
                bool on = await SwitchAsync(window, oracle, "X.25 switch", ModulesViewModel.X25Switch, "x25switch", true, new List<string>());
                Assert.That(on, Is.True, "the X.25 switch did not start");
            }

            ApiResponse<X25SwitchSettingsDto>? settings = await oracle.Api.GetX25SwitchSettingsAsync();
            Assert.That(settings?.Data, Is.Not.Null);
            ClickSide(window, "Module.X25Switch");
            await OpenModuleView(window, "Settings");
            X25SwitchSettingsView page = await OnScreen<X25SwitchSettingsView>(window);

            // Filled from the server: the file name and address boxes, the state line and the file's sections.
            TextBox file = BoxAfter(page, "Configuration file");
            TextBox bind = BoxAfter(page, "Listen address");
            await LiveUi.WaitUntil(() => file.Text == settings!.Data!.ConfigFile && bind.Text == settings.Data.BindAddress, Slow,
                "the Settings page to show the server's file name and listen address (" + settings!.Data!.ConfigFile + ", " + settings.Data.BindAddress + ")",
                () => "it shows: " + file.Text + ", " + bind.Text);
            Assert.That(file.IsEffectivelyVisible && file.IsEffectivelyEnabled, Is.True, "the file box can be typed in");
            Assert.That(LiveUi.Shows(page, "Running."), Is.True, "the state line says the switch runs:\n" + LiveUi.TextOf(page));
            Expander ports = null!;
            await LiveUi.WaitUntil(() => (ports = ExpanderOf(page, "Ports")!) != null, Slow, "the Ports section of the switch's file to show");
            Expander routes = ExpanderOf(page, "Routes")!;
            Assert.That(routes, Is.Not.Null, "the Routes section shows");
            ports.IsExpanded = true;
            routes.IsExpanded = true;
            Dispatcher.UIThread.RunJobs();
            Assert.That(ListLabels(ports), Does.Contain("port.0  caller"), "the port already in the file is listed");
            LiveUi.Picture(window, "03-x25-settings-before");

            // A second port: the line the called computer will be on.
            LiveUi.Press(LiveUi.ButtonWith(ports, "Add"));
            Assert.That(ListLabels(ports), Does.Contain("port.1"), "Add put a new port in the list");
            BoxAfter(ports, "Name").Text = "callee";
            BoxAfter(ports, "Host").Text = "127.0.0.1";
            BoxAfter(ports, "TCP port").Text = _server.XotCalleePort.ToString(System.Globalization.CultureInfo.InvariantCulture);
            Assert.That(ChoiceAfter(ports, "Type").SelectedItem, Is.EqualTo("access"), "a new port starts as an access port");

            // A route that sends every call to that port.
            LiveUi.Press(LiveUi.ButtonWith(routes, "Add"));
            ChoiceAfter(routes, "Default").SelectedItem = "yes";
            BoxAfter(routes, "Port").Text = "callee";
            Dispatcher.UIThread.RunJobs();

            LiveUi.Press(LiveUi.ButtonWith(page, "Save file"));
            DialogWindow ask = null!;
            await LiveUi.WaitUntil(() => (ask = OpenDialog("Restart the X.25 switch?")!) != null, Slow,
                "the question whether to restart the switch", () => LiveUi.TextOf(page));
            Assert.That(ask.ButtonWords, Does.Contain("Restart now"));
            ask.Press("Restart now");
            await LiveUi.WaitUntil(() => LiveUi.Shows(page, "The switch has restarted."), Slow,
                "the page to say the switch has restarted", () => LiveUi.TextOf(page));

            // The server's file has the port and the route, and the running switch has two ports now.
            ApiResponse<X25SwitchConfigDto>? config = await oracle.Api.GetX25SwitchConfigAsync();
            Assert.That(config?.Data, Is.Not.Null);
            Assert.That(ValueOf(config!.Data!, "port.1", "port"), Is.EqualTo(_server.XotCalleePort.ToString(System.Globalization.CultureInfo.InvariantCulture)));
            Assert.That(ValueOf(config.Data, "port.1", "name"), Is.EqualTo("callee"));
            Assert.That(ValueOf(config.Data, "route.0", "port"), Is.EqualTo("callee"));
            Assert.That(config.Data.RestartRequired, Is.False, "after the restart the switch runs what is saved");
            ApiResponse<X25SwitchLiveDto>? live = await oracle.Api.GetX25SwitchLiveAsync(0);
            Assert.That(live?.Data?.Running, Is.True);
            Assert.That(live!.Data!.Ports.Count, Is.EqualTo(2), "the restarted switch has the new port");
            Assert.That(live.Data.Ports[1].Name, Is.EqualTo("callee"));
            LiveUi.Picture(window, "03-x25-settings-after");
            Assert.That(problems.Problems(), Is.Empty, "Avalonia reported problems");
        }
        finally
        {
            Close(window, shell);
        }
    }

    /// <summary>
    /// The X.25 switch Monitor page shows the ports the server's live view has, and keeps up: a computer that connects to
    /// a port shows as connected, a call made through the switch shows in Calls up now, and goes when it is cleared.
    /// </summary>
    [AvaloniaTest]
    [Order(4)]
    public async Task X25Monitor_ShowsThePorts_AndACallMadeThroughTheSwitch()
    {
        using UiProblemLog problems = new UiProblemLog();
        await using ManagementConnection oracle = await _server.OracleAsync();
        ApiResponse<X25SwitchLiveDto>? live = await oracle.Api.GetX25SwitchLiveAsync(0);
        Assert.That(live?.Data?.Running, Is.True, "this test runs after the Settings test left the switch running");
        Assert.That(live!.Data!.Ports.Count, Is.EqualTo(2), "this test runs after the Settings test added the second port");
        await using ManagementConnection connection = _server.NewConnection();
        (MainWindow window, MainWindowViewModel shell) = await SignInAsync(connection);
        try
        {
            ClickSide(window, "Module.X25Switch");
            await OpenModuleView(window, "Monitor");
            X25SwitchMonitorView page = await OnScreen<X25SwitchMonitorView>(window);
            DataGrid[] grids = Grids(page);
            DataGrid portGrid = grids[0];
            DataGrid callGrid = grids[1];
            await LiveUi.WaitUntil(() => RowTexts(portGrid).Count == 2, Slow, "the Ports table to show the switch's two ports",
                () => string.Join("\n", RowTexts(portGrid)));
            List<string> rows = RowTexts(portGrid);
            Assert.That(rows[0], Does.Contain("caller"));
            Assert.That(rows[1], Does.Contain("callee"));
            Assert.That(LiveUi.Shows(page, "RetroServer (DNIC"), Is.True, "the state line names the running switch:\n" + LiveUi.TextOf(page));

            // The called computer connects first: a listening XOT port puts an incoming call only on a connection that
            // is already there.
            using TcpClient callee = new TcpClient();
            await callee.ConnectAsync("127.0.0.1", _server.XotCalleePort);
            await LiveUi.WaitUntil(() => PortConnected(portGrid, 1), Slow, "the Ports table to show the callee's port connected",
                () => string.Join("\n", RowTexts(portGrid)));

            using TcpClient caller = new TcpClient();
            await caller.ConnectAsync("127.0.0.1", _server.XotCallerPort);
            NetworkStream calling = caller.GetStream();
            NetworkStream called = callee.GetStream();

            // CALL REQUEST on channel 1 (X.25 5.2.1): called 2222, calling 1111, no facilities.
            await Xot.SendAsync(calling, new byte[] { 0x10, 0x01, 0x0B, 0x44, 0x22, 0x22, 0x11, 0x11, 0x00 });
            byte[] incoming = await Xot.ReceiveAsync(called);
            Assert.That(incoming[2], Is.EqualTo(0x0B), "the callee gets an INCOMING CALL");

            // CALL ACCEPTED on the channel the switch chose.
            await Xot.SendAsync(called, new byte[] { incoming[0], incoming[1], 0x0F });
            byte[] connected = await Xot.ReceiveAsync(calling);
            Assert.That(connected[2], Is.EqualTo(0x0F), "the caller gets CALL CONNECTED");

            await LiveUi.WaitUntil(() => RowTexts(callGrid).Count == 1, Slow, "Calls up now to show the call",
                () => string.Join("\n", RowTexts(callGrid)));
            Assert.That(RowTexts(callGrid)[0], Does.Contain("1111").And.Contain("2222"), "the call's addresses are shown");
            LiveUi.Picture(window, "04-x25-monitor-call-up");

            // CLEAR REQUEST from the caller, cause 0: the call goes from the page.
            await Xot.SendAsync(calling, new byte[] { 0x10, 0x01, 0x13, 0x00, 0x00 });
            byte[] confirm = await Xot.ReceiveAsync(calling);
            Assert.That(confirm[2], Is.EqualTo(0x17), "the caller gets CLEAR CONFIRMATION");
            await LiveUi.WaitUntil(() => RowTexts(callGrid).Count == 0, Slow, "Calls up now to be empty after the clear",
                () => string.Join("\n", RowTexts(callGrid)));
            Assert.That(problems.Problems(), Is.Empty, "Avalonia reported problems");
        }
        finally
        {
            Close(window, shell);
        }
    }

    /// <summary>
    /// With every module the server can run switched on, every page in the side panel opens without an exception, an
    /// error strip or a binding problem, and draws something; a picture of each is saved.
    /// </summary>
    /// <remarks>
    /// Red on 2026-12-25 on one page: "ND disk packs" says the file server is off, because RetroIO makes the pack list
    /// only when RetroServer starts (RetroIO src/BUGS.md, the RetroServerComposition row).
    /// </remarks>
    [AvaloniaTest]
    [Order(5)]
    public async Task EverySidePanelPage_Opens_AndDraws()
    {
        using UiProblemLog problems = new UiProblemLog();
        List<string> thrown = new List<string>();
        DispatcherUnhandledExceptionEventHandler onThrow = (_, e) => thrown.Add(e.Exception.ToString());
        Dispatcher.UIThread.UnhandledException += onThrow;
        await using ManagementConnection oracle = await _server.OracleAsync();
        await using ManagementConnection connection = _server.NewConnection();
        (MainWindow window, MainWindowViewModel shell) = await SignInAsync(connection);
        try
        {
            // Every module on, so every page has a place in the side panel, from the Modules page alone as on a fresh
            // install (until RetroServer BUGS B1 was fixed, the node's numbers had to be set through the API first).
            List<string> couldNotStart = new List<string>();
            for (int i = 0; i < Modules.Length; i++)
            {
                (string name, string key, string? server) = Modules[i];
                bool on = server == null
                    ? ((await oracle.Api.GetXmsgNodeSettingsAsync())?.Data?.FileServerEnabled == true)
                    : (await LiveServer.StateOfAsync(oracle, server)).Enabled;
                if (!on)
                {
                    await SwitchAsync(window, oracle, name, key, server, true, couldNotStart);
                }
            }

            Assert.That(couldNotStart, Is.Empty, "every module starts");
            List<SideNavItem> items = LiveUi.All<SideNavItem>(window);
            List<string> wrong = new List<string>();
            int n = 0;
            for (int i = 0; i < items.Count; i++)
            {
                SideNavItem item = items[i];
                if (!item.IsEffectivelyVisible)
                {
                    continue;
                }

                n++;
                problems.Clear();
                thrown.Clear();
                ClickSide(window, item.Key);
                await LiveUi.WaitUntil(() => !shell.PageBusy, Slow, item.Key + " to finish reading from the server");
                Dispatcher.UIThread.RunJobs();

                // Every page is visited and drawn; what is wrong on each is collected and reported together at the end,
                // so one bad page does not hide the next.
                AppFrame frame = window.FindControl<AppFrame>("Frame")!;
                if (!string.IsNullOrEmpty(frame.ErrorMessage))
                {
                    wrong.Add(item.Key + ": the red error strip says: " + frame.ErrorMessage);
                }

                LiveUi.Picture(window, "05-" + n.ToString("00", System.Globalization.CultureInfo.InvariantCulture) + "-" + item.Key);
                List<string> logged = problems.Problems();
                for (int p = 0; p < logged.Count; p++)
                {
                    // A binding that breaks as the page before was taken off screen is logged here too.
                    wrong.Add(item.Key + " (or the page before it, as it closed): Avalonia logged: " + logged[p]);
                }

                for (int p = 0; p < thrown.Count; p++)
                {
                    wrong.Add(item.Key + ": an exception reached the UI thread: " + thrown[p]);
                }
            }

            Assert.That(n, Is.GreaterThanOrEqualTo(20), "the side panel shows the server pages and every module's entry");
            Assert.That(wrong, Is.Empty, "pages with problems");
        }
        finally
        {
            Dispatcher.UIThread.UnhandledException -= onThrow;
            Close(window, shell);
        }
    }

    // Signs in through the real sign-in window, as a person does, then opens the main window the way the program does.
    internal static async Task<(MainWindow Window, MainWindowViewModel Shell)> SignInAsync(ManagementConnection connection)
    {
        LoginViewModel login = new LoginViewModel(connection);
        LoginWindow signIn = new LoginWindow { DataContext = login };
        bool connected = false;
        login.Connected += () => connected = true;
        signIn.Show();
        try
        {
            TextBox password = signIn.FindControl<TextBox>("PasswordBox")!;
            TextBox user = signIn.FindControl<TextBox>("UserBox")!;
            await LiveUi.WaitUntil(() => password.IsEffectivelyVisible, Slow, "the sign-in window to find the server and ask for the password",
                () => LiveUi.TextOf(signIn));
            Assert.That(user.Text, Is.EqualTo(LiveServer.AdminUser));
            password.Text = LiveServer.AdminPassword;
            Button signInButton = signIn.FindControl<Button>("SignInButton")!;
            await LiveUi.WaitUntil(() => signInButton.IsEffectivelyEnabled, Slow, "the Sign in button to be ready");
            LiveUi.Press(signInButton);
            await LiveUi.WaitUntil(() => connected, Slow, "the sign-in to succeed", () => LiveUi.TextOf(signIn));
        }
        finally
        {
            signIn.Close();
        }

        MainWindowViewModel shell = new MainWindowViewModel(connection);

        // The side panel knows the modules once the Modules page has read the switches from the server; the shell says
        // so with this event. Pressing Save before that would send nothing.
        bool read = false;
        shell.AllowedPagesChanged += _ => read = true;
        MainWindow window = new MainWindow { DataContext = shell, Width = 1400, Height = 900 };
        window.Show();
        await LiveUi.WaitUntil(() => read, Slow, "the Modules page to read the switches from the server",
            () => "error strip: " + window.FindControl<AppFrame>("Frame")!.ErrorMessage);
        return (window, shell);
    }

    internal static void Close(MainWindow window, MainWindowViewModel shell)
    {
        window.Close();
        shell.Dispose();
        Dispatcher.UIThread.RunJobs();
    }

    // Switches one module on the Modules page and checks the server, the side panel and the Overview. Returns false
    // (with the module in couldNotStart) when it did not start and the page showed the server's reason.
    private async Task<bool> SwitchAsync(MainWindow window, ManagementConnection oracle, string name, string key, string? server, bool on, List<string> couldNotStart)
    {
        ClickSide(window, "Modules");
        ModulesView modules = await OnScreen<ModulesView>(window);
        ToggleSwitch toggle = ToggleOf(modules, name);
        await LiveUi.WaitUntil(() => toggle.IsEffectivelyEnabled, Slow, "the switch of " + name + " to be usable");
        if (toggle.IsChecked == on)
        {
            return on;
        }

        LiveUi.Press(toggle);
        Assert.That(toggle.IsChecked, Is.EqualTo(on), name + ": the click moved the switch");
        Assert.That(LiveUi.Shows(modules, "changed"), Is.True, name + ": the page marks the switch changed");
        AppFrame frame = window.FindControl<AppFrame>("Frame")!;
        LiveUi.Press(LiveUi.ButtonWith(modules, "Save"));
        await LiveUi.WaitUntil(
            () => LiveUi.Shows(modules, "Saved. Each module is started or stopped now.") || !string.IsNullOrEmpty(frame.ErrorMessage),
            Slow, name + ": the page to say it saved, or why not", () => LiveUi.TextOf(window));
        string error = frame.ErrorMessage ?? string.Empty;
        if (error.Length != 0)
        {
            // Not started: the page must give the server's reason, not only the module's name.
            Assert.That(on, Is.True, name + ": switching off failed: " + error);
            Assert.That(error, Does.Contain(name), "the error names the module");
            Assert.That(error.Length, Is.GreaterThan(name.Length + 12), name + ": the error gives a reason");
            Assert.That(LiveUi.Shows(window, error), Is.True, name + ": the reason is on screen");
            if (server != null)
            {
                ProtocolServerStateDto state = await LiveServer.StateOfAsync(oracle, server);
                Assert.That(state.Running, Is.False, name + ": the page said it did not start, but the server runs it");
            }

            couldNotStart.Add(error);
            TestContext.Out.WriteLine("Did not start: " + error);
            ButtonPress(modules, "Cancel");
            return false;
        }

        // The server does what the page said.
        if (server != null)
        {
            ProtocolServerStateDto state = await LiveServer.StateOfAsync(oracle, server);
            Assert.That(state.Enabled, Is.EqualTo(on), name + ": the server's saved switch");
            Assert.That(state.Running, Is.EqualTo(on), name + ": the server " + (on ? "does not run it after it was switched on" : "still runs it after it was switched off") + " " + state.FailureReason
                + "\nThe server's log, last lines:\n" + Tail(_server.Log(), 40));
        }
        else
        {
            ApiResponse<XmsgNodeSettingsDto>? node = await oracle.Api.GetXmsgNodeSettingsAsync();
            Assert.That(node?.Data?.FileServerEnabled, Is.EqualTo(on), name + ": the server's saved switch");
            Assert.That((await LiveServer.StateOfAsync(oracle, "xmsgnode")).Running, Is.True, name + ": the XMSG node it runs in");
        }

        // The side panel and the Overview follow.
        await LiveUi.WaitUntil(() => IsShown(window, ModuleTabKey(key)) == on, Slow,
            name + ": the side panel entry to " + (on ? "appear" : "go"));
        ClickSide(window, "Overview");
        DashboardView overview = await OnScreen<DashboardView>(window);
        string expected = !on ? "Off" : key == ModulesViewModel.CosmosFileServer ? "Running, inside the XMSG node" : "Running";
        await LiveUi.WaitUntil(() => CardState(overview, key) == expected, Slow, name + ": the Overview card to say " + expected,
            () => "it says: " + CardState(overview, key));
        return on;
    }

    // Waits until the module's ports are all listened on (on) or all closed (off), as the system's socket table says.
    private async Task ExpectServing(string key, bool on)
    {
        string? words = null;
        await LiveUi.WaitUntil(() =>
        {
            words = _server.Ports.Check(key, out bool open, out bool closed);
            return words == null || (on ? open : closed);
        }, Slow, key + (on ? " to really listen on its ports" : " to really close its ports"), () => (words ?? "no ports") + "\nThe server's log, last lines:\n" + Tail(_server.Log(), 40));
    }

    // The last lines of a long text.
    private static string Tail(string text, int lines)
    {
        int at = text.Length;
        for (int n = 0; n < lines && at > 0; n++)
        {
            at = text.LastIndexOf('\n', at - 1);
            if (at < 0)
            {
                return text;
            }
        }

        return text.Substring(at + 1);
    }

    // Waits until the COSMOS file server's packs are there (on) or gone (off), both in the server's pack list and on the
    // "ND disk packs" page.
    private static async Task ExpectPacks(MainWindow window, ManagementConnection oracle, bool on)
    {
        string said = string.Empty;
        await LiveUi.WaitUntil(() =>
        {
            ApiResponse<List<CosmosPackDto>>? packs = oracle.Api.GetCosmosPacksAsync().GetAwaiter().GetResult();
            int count = packs is { Success: true, Data: not null } ? packs.Data.Count : 0;
            said = packs?.Success == true ? count + " packs" : "refused: " + packs?.Error?.Message;
            return on ? count > 0 : count == 0;
        }, Slow, "the server's pack list to " + (on ? "have the file server's packs" : "be empty"), () => said);

        ClickSide(window, "CosmosPacks");
        CosmosPacksView page = await OnScreen<CosmosPacksView>(window);
        CosmosPacksViewModel model = (CosmosPacksViewModel)page.DataContext!;
        await LiveUi.WaitUntil(() => on ? model.Packs.Count > 0 : model.Packs.Count == 0, Slow,
            "the ND disk packs page to " + (on ? "list the packs" : "list none"), () => model.Packs.Count + " listed\n" + LiveUi.TextOf(page));
    }


    private static void ButtonPress(Visual root, string words) => LiveUi.Press(LiveUi.ButtonWith(root, words));

    private static string ModuleTabKey(string key) => MainWindowViewModel.ModuleTab + key;

    // Picks a side panel entry, as a click on it does.
    internal static void ClickSide(Window window, string key)
    {
        List<SideNavItem> items = LiveUi.All<SideNavItem>(window);
        for (int i = 0; i < items.Count; i++)
        {
            if (items[i].Key == key)
            {
                Assert.That(items[i].IsEffectivelyVisible, Is.True, "the side panel entry " + key + " is not shown");
                LiveUi.Press(items[i]);
                return;
            }
        }

        Assert.Fail("no side panel entry " + key);
    }

    // Picks Monitor or Settings in a module's tab row.
    internal static async Task OpenModuleView(Window window, string title)
    {
        ModulePageView module = await OnScreen<ModulePageView>(window);
        List<Button> buttons = LiveUi.All<Button>(module);
        for (int i = 0; i < buttons.Count; i++)
        {
            if (AutomationProperties.GetName(buttons[i]) == title && buttons[i].IsEffectivelyVisible)
            {
                LiveUi.Press(buttons[i]);
                return;
            }
        }

        Assert.Fail("the module page has no " + title + " tab");
    }

    // Picks a tab in a Server page's tab row (SectionTabRow).
    internal static Task OpenSectionTab(Control page, string title)
    {
        List<Button> buttons = LiveUi.All<Button>(page);
        for (int i = 0; i < buttons.Count; i++)
        {
            if (AutomationProperties.GetName(buttons[i]) == title && buttons[i].IsEffectivelyVisible)
            {
                LiveUi.Press(buttons[i]);
                return Task.CompletedTask;
            }
        }

        Assert.Fail("the page has no " + title + " tab");
        return Task.CompletedTask;
    }
    // Waits for a page of this type to be on screen in the window.
    internal static async Task<T> OnScreen<T>(Window window)
        where T : Control
    {
        T? found = null;
        await LiveUi.WaitUntil(() =>
        {
            List<T> all = LiveUi.All<T>(window);
            for (int i = 0; i < all.Count; i++)
            {
                if (all[i].IsEffectivelyVisible)
                {
                    found = all[i];
                    return true;
                }
            }

            return false;
        }, Slow, typeof(T).Name + " to be on screen", () =>
        {
            string text = LiveUi.TextOf(window);
            return "page shown: " + ((window.DataContext as MainWindowViewModel)?.CurrentPage) + "\n" + (text.Length > 1500 ? text.Substring(0, 1500) : text);
        });
        return found!;
    }

    // True when the side panel entry with that key is visible, with every panel around it visible too.
    private static bool IsShown(Window window, string key)
    {
        List<SideNavItem> items = LiveUi.All<SideNavItem>(window);
        for (int i = 0; i < items.Count; i++)
        {
            if (items[i].Key == key)
            {
                return items[i].IsEffectivelyVisible;
            }
        }

        return false;
    }

    // The state line a module's Overview card shows (its first "help" text), or empty when there is no card.
    private static string CardState(DashboardView overview, string key)
    {
        List<ContentPresenter> cards = LiveUi.All<ContentPresenter>(overview);
        for (int i = 0; i < cards.Count; i++)
        {
            if (cards[i].DataContext is OverviewCard card && card.Module.Key == key && cards[i].Content == card)
            {
                List<TextBlock> texts = LiveUi.All<TextBlock>(cards[i]);
                for (int t = 0; t < texts.Count; t++)
                {
                    if (texts[t].Classes.Contains("help") && texts[t].IsEffectivelyVisible)
                    {
                        return texts[t].Text ?? string.Empty;
                    }
                }
            }
        }

        return string.Empty;
    }

    // The switch on the Modules page named for the module (its automation name).
    private static ToggleSwitch ToggleOf(ModulesView modules, string name)
    {
        List<ToggleSwitch> all = LiveUi.All<ToggleSwitch>(modules);
        for (int i = 0; i < all.Count; i++)
        {
            if (AutomationProperties.GetName(all[i]) == name)
            {
                return all[i];
            }
        }

        Assert.Fail("the Modules page has no switch for " + name);
        return null!;
    }

    // The visible text box beside a label (the label and the box share a grid row).
    private static TextBox BoxAfter(Visual root, string label)
    {
        Control? found = ControlBeside(root, label, typeof(TextBox));
        Assert.That(found, Is.Not.Null, "no text box beside " + label + "\n" + LiveUi.TextOf(root));
        return (TextBox)found!;
    }

    private static ComboBox ChoiceAfter(Visual root, string label)
    {
        Control? found = ControlBeside(root, label, typeof(ComboBox));
        Assert.That(found, Is.Not.Null, "no choice beside " + label);
        return (ComboBox)found!;
    }

    private static Control? ControlBeside(Visual root, string label, Type type)
    {
        List<TextBlock> labels = LiveUi.All<TextBlock>(root);
        for (int i = 0; i < labels.Count; i++)
        {
            if (labels[i].Text != label || !labels[i].IsEffectivelyVisible || labels[i].Parent is not Grid grid)
            {
                continue;
            }

            int row = Grid.GetRow(labels[i]);
            for (int c = 0; c < grid.Children.Count; c++)
            {
                Control child = grid.Children[c];
                if (type.IsInstanceOfType(child) && child.IsEffectivelyVisible && Grid.GetRow(child) == row)
                {
                    return child;
                }
            }
        }

        return null;
    }

    private static Expander? ExpanderOf(Visual root, string header)
    {
        List<Expander> all = LiveUi.All<Expander>(root);
        for (int i = 0; i < all.Count; i++)
        {
            if (all[i].Header is string text && text == header)
            {
                return all[i];
            }
        }

        return null;
    }

    // The entries in a section's list, as shown.
    private static List<string> ListLabels(Visual root)
    {
        List<string> labels = new List<string>();
        List<ListBoxItem> items = LiveUi.All<ListBoxItem>(root);
        for (int i = 0; i < items.Count; i++)
        {
            labels.Add(LiveUi.TextOf(items[i]).Trim());
        }

        return labels;
    }

    private static DialogWindow? OpenDialog(string heading)
    {
        IReadOnlyList<DialogWindow> open = Dialogs.Open;
        for (int i = 0; i < open.Count; i++)
        {
            if (open[i].Heading == heading)
            {
                return open[i];
            }
        }

        return null;
    }

    private static DataGrid[] Grids(Visual page)
    {
        List<DataGrid> all = LiveUi.All<DataGrid>(page);
        Assert.That(all.Count, Is.EqualTo(3), "the monitor has three tables: ports, calls and the log");
        return all.ToArray();
    }

    // The text of each drawn row of a table, cells joined by a bar.
    private static List<string> RowTexts(DataGrid grid)
    {
        List<string> rows = new List<string>();
        List<DataGridRow> all = LiveUi.All<DataGridRow>(grid);
        for (int i = 0; i < all.Count; i++)
        {
            if (all[i].IsEffectivelyVisible)
            {
                rows.Add(LiveUi.TextOf(all[i]).Replace('\n', '|'));
            }
        }

        return rows;
    }

    // The Connected tick of a port's row in the Ports table.
    private static bool PortConnected(DataGrid grid, int row)
    {
        List<DataGridRow> all = LiveUi.All<DataGridRow>(grid);
        List<DataGridRow> shown = new List<DataGridRow>();
        for (int i = 0; i < all.Count; i++)
        {
            if (all[i].IsEffectivelyVisible)
            {
                shown.Add(all[i]);
            }
        }

        if (row >= shown.Count)
        {
            return false;
        }

        // Columns: Running, then Connected, are the two tick boxes.
        List<CheckBox> ticks = LiveUi.All<CheckBox>(shown[row]);
        return ticks.Count == 2 && ticks[1].IsChecked == true;
    }

    private static string? ValueOf(X25SwitchConfigDto config, string section, string key)
    {
        for (int i = 0; i < config.Sections.Count; i++)
        {
            if (config.Sections[i].Name != section)
            {
                continue;
            }

            List<X25ConfigValueDto> values = config.Sections[i].Values;
            for (int v = 0; v < values.Count; v++)
            {
                if (values[v].Key == key)
                {
                    return values[v].Value;
                }
            }
        }

        return null;
    }
}

/// <summary>
/// X.25 over TCP (XOT, RFC 1613) as a test computer speaks it: each packet goes with a four-octet header, a version of
/// zero and the packet's length (RFC 1613 section 3).
/// </summary>
internal static class Xot
{
    /// <summary>
    /// Sends one X.25 packet.
    /// </summary>
    /// <param name="stream">
    /// The TCP connection.
    /// </param>
    /// <param name="packet">
    /// The packet, from its first octet (GFI and channel group).
    /// </param>
    /// <returns>
    /// A task that completes when it is sent.
    /// </returns>
    public static async Task SendAsync(NetworkStream stream, byte[] packet)
    {
        byte[] frame = new byte[4 + packet.Length];
        frame[2] = (byte)(packet.Length >> 8);
        frame[3] = (byte)packet.Length;
        packet.CopyTo(frame, 4);
        await stream.WriteAsync(frame);
    }

    /// <summary>
    /// Reads one X.25 packet, waiting up to ten seconds.
    /// </summary>
    /// <param name="stream">
    /// The TCP connection.
    /// </param>
    /// <returns>
    /// The packet, from its first octet.
    /// </returns>
    public static async Task<byte[]> ReceiveAsync(NetworkStream stream)
    {
        using CancellationTokenSource limit = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        byte[] header = new byte[4];
        await stream.ReadExactlyAsync(header, limit.Token);
        Assert.That(header[0] | header[1], Is.EqualTo(0), "XOT version 0");
        byte[] packet = new byte[(header[2] << 8) | header[3]];
        await stream.ReadExactlyAsync(packet, limit.Token);
        return packet;
    }
}
