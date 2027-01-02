//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs
// RetroFS -- Accessing yesterday's data with today's standards
//

using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Text;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.NUnit;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using RetroAdmin.Desktop.Services.ServerControl;
using RetroAdmin.Desktop.ViewModels;
using RetroAdmin.Desktop.Views;
using RetroFrame.Avalonia.Themes;
using RetroIO.Management.Contracts;

namespace RetroAdmin.Desktop.Tests;

/// <summary>
/// Makes the pictures on the front page of the repository: the whole RetroAdmin window, used against a real RetroServer.
/// </summary>
/// <remarks>
/// <para>
/// Every step is a real one: the window is pressed where a person would press it, the server answers, and the test checks
/// with the server that it happened before the next picture is taken. The window is never on a desktop.
/// </para>
/// <para>
/// Each film is a folder of pictures under <c>front-page</c> in the test's work folder, with a file <c>steps.txt</c>: one
/// line per picture with the picture, the form window in front of it (or -), how long it is shown in milliseconds, and
/// where the mouse is (or -1,-1). <c>eng/make_front_page_pictures.py</c> puts them together.
/// </para>
/// </remarks>
[TestFixture]
[NonParallelizable]
[Category("Integration")]
[Category("ProcessSpawn")]
public class FrontPagePictureTests
{
    private const double Slow = 30;

    // The folder shown as the one served over TNFS.
    private const string Folder = @"D:\RetroDisks";

    private LiveServer _server = null!;
    private string _themeBefore = string.Empty;
    private string _film = string.Empty;
    private int _number;

    [OneTimeSetUp]
    public async Task StartServer()
    {
        // One floppy image in the folder served over TNFS, for the machine that reads it below.
        _server = await LiveServer.StartAsync(data =>
        {
            string folder = Path.Combine(data, "tnfs");
            Directory.CreateDirectory(folder);
            File.WriteAllBytes(Path.Combine(folder, "GAMES.ATR"), new byte[92176]);
        });
    }

    [OneTimeTearDown]
    public async Task StopServer()
    {
        if (_server != null)
        {
            await _server.DisposeAsync();
        }
    }

    [SetUp]
    public void KeepTheTheme() => _themeBefore = ThemeManager.Instance.SavedChoice;

    /// <summary>
    /// A service is switched on, the server starts it, its page appears in the side panel, and it is switched off again.
    /// Then most of them are on, for the picture of the overview.
    /// </summary>
    [AvaloniaTest]
    [Order(1)]
    public async Task Services_OnAndOff()
    {
        await using ManagementConnection oracle = await _server.OracleAsync();
        await using ManagementConnection connection = _server.NewConnection();
        (MainWindow window, MainWindowViewModel shell) = await OpenAsync(connection);
        try
        {
            LiveServerWindowTests.ClickSide(window, "Modules");
            ModulesView page = await LiveServerWindowTests.OnScreen<ModulesView>(window);

            // TNFS runs in this test server with its saved switch off: saved on first, so that the film starts tidy.
            await SwitchAsync(page, oracle, true, ("TNFS", "tnfs"));

            // Cancel clears the line of that save.
            LiveUi.Press(LiveUi.ButtonWith(page, "Cancel"));
            await Settle(window);
            StartFilm("services");
            Keep(window, 1400);
            await FilmSwitchAsync(window, page, oracle, "Econet", "econet", true);
            await FilmSwitchAsync(window, page, oracle, "XMSG hub", "xmsghub", true);
            await FilmSwitchAsync(window, page, oracle, "Econet", "econet", false);
            Keep(window, 2000);

            await SwitchAsync(page, oracle, true, ("Econet", "econet"), ("DriveWire", "drivewire"), ("XMSG node", "xmsgnode"), ("X.25 switch", "x25switch"));
            await ReadAFloppyOverTnfsAsync(_server.Ports.Tnfs);
            LiveServerWindowTests.ClickSide(window, "Overview");
            DashboardView overview = await LiveServerWindowTests.OnScreen<DashboardView>(window);
            await LiveUi.WaitUntil(() => LiveUi.Shows(overview, "6 of 8 modules running"), Slow, "six modules to run", () => LiveUi.TextOf(overview));
            await LiveUi.WaitUntil(() => SomeRequests(overview), Slow, "the overview to count the requests",
                () => LiveUi.TextOf(overview));
            await Settle(window);
            StartFilm("overview");
            Keep(window, 2000);
        }
        finally
        {
            Close(window, shell);
        }
    }

    /// <summary>
    /// The settings of a running service: a value is changed and saved, and the server has it.
    /// </summary>
    [AvaloniaTest]
    [Order(2)]
    public async Task Services_Settings()
    {
        await using ManagementConnection oracle = await _server.OracleAsync();
        await using ManagementConnection connection = _server.NewConnection();
        (MainWindow window, MainWindowViewModel shell) = await OpenAsync(connection);
        try
        {
            LiveServerWindowTests.ClickSide(window, MainWindowViewModel.ModuleTab + ModulesViewModel.Tnfs);
            await LiveServerWindowTests.OpenModuleView(window, "Settings");
            SettingsView tnfs = await LiveServerWindowTests.OnScreen<SettingsView>(window);
            SettingsViewModel model = (SettingsViewModel)tnfs.DataContext!;
            await LiveUi.WaitUntil(() => model.TnfsRootDirectory.Length > 0, Slow, "the TNFS settings to load");

            // The folder a person would give, in place of this test's own temporary one. Saving it makes no folder.
            model.TnfsRootDirectory = Folder;
            await Settle(window);
            StartFilm("settings");
            Keep(window, 1800);
            TextBox addresses = BoxBound(tnfs, () => model.TnfsAllowedAddresses, text => model.TnfsAllowedAddresses = text);
            addresses.BringIntoView();
            await Settle(window);
            await FilmTypeAsync(window, null, addresses, "192.168.1.0/24");
            await FilmPressAsync(window, null, CheckStarting(tnfs, "Allow mounts without a user name"), 900);
            await FilmPressAsync(window, null, LiveUi.ButtonWith(tnfs, "Save Settings"), 0);
            await LiveUi.WaitUntil(() => model.StatusMessage.Contains("aved", StringComparison.Ordinal), Slow, "the page to say it saved", () => model.StatusMessage);
            TextWith(tnfs, model.StatusMessage).BringIntoView();
            await Settle(window);
            Keep(window, 1800);
            ApiResponse<TnfsSettingsDto>? saved = await oracle.Api.GetTnfsSettingsAsync();
            Assert.That(saved!.Data!.RootPath, Is.EqualTo(Folder), "the server has the folder");
            Assert.That(model.TnfsAllowAnonymous, Is.False);

            // Another service: its settings, and what it is doing now.
            Control hub = SideItem(window, MainWindowViewModel.ModuleTab + ModulesViewModel.XmsgHub);
            await FilmPressAsync(window, null, hub, 0);
            await LiveServerWindowTests.OpenModuleView(window, "Settings");
            await Settle(window);
            Keep(window, 1800);
            await FilmPressAsync(window, null, TabNamed(await LiveServerWindowTests.OnScreen<ModulePageView>(window), "Monitor"), 2500);
        }
        finally
        {
            Close(window, shell);
        }
    }

    /// <summary>
    /// A group is made and given rights, a user is made and put in the group, and the user's own rights are shown.
    /// </summary>
    [AvaloniaTest]
    [Order(3)]
    public async Task UsersAndGroups()
    {
        await using ManagementConnection oracle = await _server.OracleAsync();
        await using ManagementConnection connection = _server.NewConnection();
        (MainWindow window, MainWindowViewModel shell) = await OpenAsync(connection);
        try
        {
            LiveServerWindowTests.ClickSide(window, "Users");
            UsersView page = await LiveServerWindowTests.OnScreen<UsersView>(window);
            UsersViewModel model = (UsersViewModel)page.DataContext!;
            await LiveUi.WaitUntil(() => model.Users.Count > 0, Slow, "the users to load");

            // Some users and groups are there already, as on a server in use.
            await LiveServerWindowTests.OpenSectionTab(page, "Groups");
            await NewGroupAsync(page, "bbc-micro");
            await NewGroupAsync(page, "atari");
            await LiveServerWindowTests.OpenSectionTab(page, "Users");
            await NewUserAsync(page, model, "olav", "Olav", "bbc-micro");
            await NewUserAsync(page, model, "kari", "Kari", "atari");
            await Settle(window);

            StartFilm("users");
            Control groupsTab = TabNamed(page, "Groups");
            await FilmPressAsync(window, null, groupsTab, 1200);
            await FilmPressAsync(window, null, LiveUi.ButtonWith(page, "Create group..."), 900);
            FormWindow form = await OpenForm("Create a group");
            await FilmTypeAsync(window, form, Named<TextBox>(form, "NewGroupName"), "norsk-data");
            Keep(window, form, LiveUi.ButtonWith(form, "Create group"), 700);
            await form.PressMainAsync();
            Assert.That(form.Problem, Is.Empty, "the server refused the group");
            await LiveUi.WaitUntil(() => model.Groups.Count > 0 && GroupAt(model, "norsk-data") >= 0, Slow, "the group to be in the list");
            await Settle(window);
            Keep(window, 900);

            // The group's rights: the file server and the console of the Norsk Data node.
            DataGrid groups = GridWith(page, "Group Name");
            for (int right = 0; right < 2; right++)
            {
                CheckBox box = RightBox(groups, "norsk-data", right);
                await FilmPressAsync(window, null, box, 700);
                Assert.That(box.IsChecked, Is.True, "the right is ticked");
            }

            await FilmPressAsync(window, null, TabNamed(page, "Users"), 900);
            await FilmPressAsync(window, null, LiveUi.ButtonWith(page, "Create user..."), 900);
            form = await OpenForm("Create a user");
            await FilmTypeAsync(window, form, Named<TextBox>(form, "NewUserName"), "astrid");
            await FilmTypeAsync(window, form, Named<TextBox>(form, "NewUserPassword"), "nord-100");
            await FilmTypeAsync(window, form, BoxWith(form, "Display name"), "Astrid");
            await FilmPressAsync(window, form, CheckWith(form, "norsk-data"), 700);
            Keep(window, form, LiveUi.ButtonWith(form, "Create user"), 800);
            await form.PressMainAsync();
            Assert.That(form.Problem, Is.Empty, "the server refused the user");
            await LiveUi.WaitUntil(() => UserAt(model, "astrid") >= 0, Slow, "the user to be in the list");
            await Settle(window);
            Keep(window, 900);
            model.SelectedUser = model.Users[UserAt(model, "astrid")];
            await Settle(window);
            Keep(window, 2500);

            ApiResponse<UserListResponse>? all = await oracle.Api.GetUsersAsync();
            bool found = false;
            for (int i = 0; i < all!.Data!.Users.Count; i++)
            {
                found |= all.Data.Users[i].Username == "astrid";
            }

            Assert.That(found, Is.True, "the server has the user astrid");
        }
        finally
        {
            Close(window, shell);
        }
    }

    /// <summary>
    /// The folders every user sees: a home folder each, one for all, and one more by name, saved on the server.
    /// </summary>
    [AvaloniaTest]
    [Order(4)]
    public async Task WhoSeesWhat()
    {
        await using ManagementConnection connection = _server.NewConnection();
        (MainWindow window, MainWindowViewModel shell) = await OpenAsync(connection);
        try
        {
            LiveServerWindowTests.ClickSide(window, "StorageFolders");
            StorageFoldersView page = await LiveServerWindowTests.OnScreen<StorageFoldersView>(window);
            StorageFoldersViewModel model = (StorageFoldersViewModel)page.DataContext!;
            await LiveUi.WaitUntil(() => model.HasStorage, Slow, "the storages to load", () => LiveUi.TextOf(page));
            model.HomeFolderPattern = "home/{user}";
            model.PublicFolder = "public";
            LiveUi.Press(LiveUi.ButtonWith(page, "+ Add a folder"));
            model.MappedFolders[^1].Name = "games";
            model.MappedFolders[^1].Path = "shared/games";
            LiveUi.Press(LiveUi.ButtonWith(page, "Save"));
            await LiveUi.WaitUntil(() => model.SettingsMessage.Contains("aved", StringComparison.Ordinal), Slow, "the page to say it saved",
                () => LiveUi.TextOf(window));

            // From the home folder down.
            ScrollViewer scroll = LiveUi.All<ScrollViewer>(page)[0];
            TextBox home = BoxShowing(page, "home/{user}");
            scroll.Offset = new Vector(0, scroll.Offset.Y + home.TranslatePoint(default, scroll)!.Value.Y - 165);
            await Settle(window);
            Assert.That(home.TranslatePoint(default, scroll)!.Value.Y, Is.InRange(0, 200), "the home folder is in the upper part of the picture");
            StartFilm("folders");
            Keep(window, 2000);
        }
        finally
        {
            Close(window, shell);
        }
    }

    /// <summary>
    /// A floppy is found in the Norsk Data software archive by name and offered to the Norsk Data machines.
    /// </summary>
    [AvaloniaTest]
    [Order(5)]
    [Explicit("Reads the Norsk Data software archive on the internet")]
    public async Task DiskPacks_FromTheArchive()
    {
        await using ManagementConnection oracle = await _server.OracleAsync();
        await using ManagementConnection connection = _server.NewConnection();
        (MainWindow window, MainWindowViewModel shell) = await OpenAsync(connection);
        try
        {
            LiveServerWindowTests.ClickSide(window, "Modules");
            ModulesView modules = await LiveServerWindowTests.OnScreen<ModulesView>(window);
            await SwitchAsync(modules, oracle, true, ("TNFS", "tnfs"), ("XMSG hub", "xmsghub"), ("XMSG node", "xmsgnode"));
            LiveUi.Press(ToggleNamed(modules, "COSMOS file server"));
            LiveUi.Press(LiveUi.ButtonWith(modules, "Save"));
            await LiveUi.WaitUntil(() => LiveUi.Shows(modules, "Saved."), Slow, "the page to say it saved", () => LiveUi.TextOf(modules));

            LiveServerWindowTests.ClickSide(window, "CosmosPacks");
            CosmosPacksView page = await LiveServerWindowTests.OnScreen<CosmosPacksView>(window);
            CosmosPacksViewModel model = (CosmosPacksViewModel)page.DataContext!;
            await LiveUi.WaitUntil(() => model.Packs.Count > 0, Slow, "the packs to load", () => LiveUi.TextOf(page));

            // The Source column holds this computer's own temporary folder, which is nobody else's business.
            DataGrid packs = LiveUi.All<DataGrid>(page)[0];
            for (int i = 0; i < packs.Columns.Count; i++)
            {
                packs.Columns[i].IsVisible = (string)packs.Columns[i].Header! != "Source";
            }

            TextBox search = BoxBound(page, () => model.SearchText, text => model.SearchText = text);
            search.BringIntoView();
            await Settle(window);
            StartFilm("packs");
            Keep(window, 1400);
            await FilmTypeAsync(window, null, search, "COBOL");
            await FilmPressAsync(window, null, LiveUi.ButtonWith(page, "Search"), 0);
            await LiveUi.WaitUntil(() => model.SearchResults.Count > 0, Slow, "the archive to answer", () => LiveUi.TextOf(page));
            await Settle(window);
            Keep(window, 1400);
            model.SelectedImage = model.SearchResults[0];
            await Settle(window);
            Keep(window, 900);
            int before = model.Packs.Count;
            await FilmPressAsync(window, null, LiveUi.ButtonWith(page, "Mount"), 0);
            await LiveUi.WaitUntil(() => model.Packs.Count > before, 2 * Slow, "the floppy to be mounted", () => LiveUi.TextOf(page));
            packs.BringIntoView();
            await Settle(window);
            Keep(window, 2500);
        }
        finally
        {
            Close(window, shell);
        }
    }

    private static TextBox BoxShowing(Control page, string text)
    {
        List<TextBox> all = LiveUi.All<TextBox>(page);
        for (int i = 0; i < all.Count; i++)
        {
            if (all[i].Text == text)
            {
                return all[i];
            }
        }

        Assert.Fail("no box shows " + text);
        return null!;
    }

    private static async Task<(MainWindow Window, MainWindowViewModel Shell)> OpenAsync(ManagementConnection connection)
    {
        (MainWindow window, MainWindowViewModel shell) = await LiveServerWindowTests.SignInAsync(connection);
        ThemeManager.Instance.Apply("RetroDark", persist: false);
        window.Width = 1280;
        window.Height = 860;
        await Settle(window);
        return (window, shell);
    }

    private void Close(MainWindow window, MainWindowViewModel shell)
    {
        LiveServerWindowTests.Close(window, shell);
        ThemeManager.Instance.Initialize(Application.Current!, _themeBefore, null);
    }

    // Lets the page finish what it reads from the server and what it animates (a switch slides for a moment), then draws.
    private static async Task Settle(Window window)
    {
        for (int i = 0; i < 12; i++)
        {
            await Task.Delay(40);
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            Dispatcher.UIThread.RunJobs();
        }

        Assert.That(window.IsVisible, Is.True);
    }

    // Switches modules with the page's own switches and Save, with no pictures, and waits for the server.
    private static async Task SwitchAsync(ModulesView page, ManagementConnection oracle, bool on, params (string Name, string Server)[] modules)
    {
        for (int i = 0; i < modules.Length; i++)
        {
            ToggleSwitch toggle = ToggleNamed(page, modules[i].Name);
            await LiveUi.WaitUntil(() => toggle.IsEffectivelyEnabled, Slow, "the switch of " + modules[i].Name);
            if (toggle.IsChecked != on)
            {
                LiveUi.Press(toggle);
            }
        }

        LiveUi.Press(LiveUi.ButtonWith(page, "Save"));
        for (int i = 0; i < modules.Length; i++)
        {
            await ServerRuns(oracle, modules[i].Server, on);
        }

        await LiveUi.WaitUntil(() => LiveUi.Shows(page, "Saved."), Slow, "the page to say it saved", () => LiveUi.TextOf(page));
    }

    private async Task FilmSwitchAsync(MainWindow window, ModulesView page, ManagementConnection oracle, string name, string server, bool on)
    {
        await FilmPressAsync(window, null, ToggleNamed(page, name), 900);
        await FilmPressAsync(window, null, LiveUi.ButtonWith(page, "Save"), 0);
        await ServerRuns(oracle, server, on);
        await LiveUi.WaitUntil(() => LiveUi.Shows(page, "Saved."), Slow, "the page to say it saved");
        await Settle(window);
        Keep(window, null, LiveUi.ButtonWith(page, "Save"), 1600);
    }

    // Asks the server until the module runs (or has stopped). Awaited, never blocked on: the answer comes back on the
    // window's own thread.
    private static async Task ServerRuns(ManagementConnection oracle, string server, bool on)
    {
        DateTime end = DateTime.UtcNow.AddSeconds(Slow);
        while ((await LiveServer.StateOfAsync(oracle, server)).Running != on)
        {
            Assert.That(DateTime.UtcNow, Is.LessThan(end), server + (on ? " did not start" : " did not stop"));
            await Task.Delay(50);
        }
    }

    // One picture with the mouse on the control, the press, and one picture of what came of it (none when shown is 0).
    private async Task FilmPressAsync(MainWindow window, FormWindow? form, Control control, int shown)
    {
        control.BringIntoView();
        await Settle(window);
        Keep(window, form, control, 600);
        LiveUi.Press(control);
        await Settle(window);
        if (shown > 0)
        {
            bool stillThere = form == null || form.IsVisible;
            Keep(window, stillThere ? form : null, control.IsEffectivelyVisible ? control : null, shown);
        }
    }

    // Types into a box a few letters at a time.
    private async Task FilmTypeAsync(MainWindow window, FormWindow? form, TextBox box, string text)
    {
        box.Focus();
        for (int n = 3; n < text.Length + 3; n += 3)
        {
            box.Text = text.Substring(0, Math.Min(n, text.Length));
            box.CaretIndex = box.Text.Length;
            await Settle(window);
            Keep(window, form, null, 180);
        }
    }

    // What a machine with a TNFS network adapter does: mounts the server, lists the disk's folder and reads a floppy image
    // in pieces of 512 bytes. Every reply must say that it worked.
    private static async Task ReadAFloppyOverTnfsAsync(int port)
    {
        using UdpClient machine = new UdpClient();
        machine.Connect(IPAddress.Loopback, port);
        byte[] session = new byte[2];
        byte sequence = 0;

        async Task<byte[]> Ask(byte command, params byte[] more)
        {
            byte[] packet = new byte[4 + more.Length];
            packet[0] = session[0];
            packet[1] = session[1];
            packet[2] = sequence++;
            packet[3] = command;
            more.CopyTo(packet, 4);
            await machine.SendAsync(packet);
            using CancellationTokenSource late = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            byte[] reply = (await machine.ReceiveAsync(late.Token)).Buffer;
            Assert.That(reply[3], Is.EqualTo(command), "the reply is to this command");
            return reply;
        }

        // Mount: version 1.2, the folder "/", no user and no password.
        byte[] mounted = await Ask(0x00, 2, 1, (byte)'/', 0, 0, 0);
        Assert.That(mounted[4], Is.Zero, "the mount");
        session[0] = mounted[0];
        session[1] = mounted[1];

        byte[] folder = await Ask(0x10, (byte)'/', 0);
        Assert.That(folder[4], Is.Zero, "the folder");
        bool listed = false;
        while (true)
        {
            byte[] entry = await Ask(0x11, folder[5]);
            if (entry[4] != 0)
            {
                break;
            }

            listed |= Encoding.ASCII.GetString(entry, 5, entry.Length - 5).StartsWith("GAMES.ATR", StringComparison.Ordinal);
        }

        Assert.That(listed, Is.True, "the floppy image is listed");
        byte[] name = Encoding.ASCII.GetBytes("/GAMES.ATR");
        byte[] open = new byte[4 + name.Length + 1];
        open[0] = 1;
        name.CopyTo(open, 4);
        byte[] file = await Ask(0x29, open);
        Assert.That(file[4], Is.Zero, "the file");
        int read = 0;
        while (true)
        {
            byte[] piece = await Ask(0x21, file[5], 0, 2);
            if (piece[4] != 0)
            {
                break;
            }

            read += piece[5] | (piece[6] << 8);
        }

        Assert.That(read, Is.EqualTo(92176), "the whole floppy was read");
    }

    private async Task NewGroupAsync(UsersView page, string name)
    {
        LiveUi.Press(LiveUi.ButtonWith(page, "Create group..."));
        FormWindow form = await OpenForm("Create a group");
        Named<TextBox>(form, "NewGroupName").Text = name;
        await form.PressMainAsync();
        Assert.That(form.Problem, Is.Empty, "the server refused the group " + name);
        UsersViewModel model = (UsersViewModel)page.DataContext!;
        await LiveUi.WaitUntil(() => GroupAt(model, name) >= 0, Slow, "the group " + name);
    }

    private async Task NewUserAsync(UsersView page, UsersViewModel model, string name, string shown, string group)
    {
        LiveUi.Press(LiveUi.ButtonWith(page, "Create user..."));
        FormWindow form = await OpenForm("Create a user");
        Named<TextBox>(form, "NewUserName").Text = name;
        Named<TextBox>(form, "NewUserPassword").Text = name + "-pass1";
        BoxWith(form, "Display name").Text = shown;
        CheckWith(form, group).IsChecked = true;
        await form.PressMainAsync();
        Assert.That(form.Problem, Is.Empty, "the server refused the user " + name);
        await LiveUi.WaitUntil(() => UserAt(model, name) >= 0, Slow, "the user " + name);
    }

    private void StartFilm(string name)
    {
        _film = Path.Combine(TestContext.CurrentContext.WorkDirectory, "front-page", name);
        if (Directory.Exists(_film))
        {
            Directory.Delete(_film, true);
        }

        Directory.CreateDirectory(_film);
        _number = 0;
    }

    private void Keep(Window window, int shown) => Keep(window, null, null, shown);

    private void Keep(Window window, Window? form, Control? mouseOn, int shown)
    {
        _number++;
        string name = _number.ToString("00", CultureInfo.InvariantCulture);
        Save(window, name + ".png");
        string front = "-";
        if (form != null)
        {
            front = name + "-form.png";
            Save(form, front);
        }

        Point at = new Point(-1, -1);
        if (mouseOn != null && TopLevel.GetTopLevel(mouseOn) is TopLevel top)
        {
            at = mouseOn.TranslatePoint(new Point(mouseOn.Bounds.Width / 2, mouseOn.Bounds.Height / 2), top) ?? at;
        }

        StringBuilder line = new StringBuilder();
        line.Append(name).Append(".png ").Append(front).Append(' ').Append(shown).Append(' ')
            .Append((int)at.X).Append(' ').Append((int)at.Y).Append('\n');
        File.AppendAllText(Path.Combine(_film, "steps.txt"), line.ToString());
    }

    private void Save(Window window, string file)
    {
        AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        Dispatcher.UIThread.RunJobs();
        using WriteableBitmap? frame = window.CaptureRenderedFrame();
        Assert.That(frame, Is.Not.Null, file + ": nothing was drawn");
        frame!.Save(Path.Combine(_film, file), PngBitmapEncoderOptions.Default);
    }

    private static ToggleSwitch ToggleNamed(Control page, string name)
    {
        List<ToggleSwitch> all = LiveUi.All<ToggleSwitch>(page);
        for (int i = 0; i < all.Count; i++)
        {
            if (AutomationProperties.GetName(all[i]) == name)
            {
                return all[i];
            }
        }

        Assert.Fail("no switch for " + name);
        return null!;
    }

    private static Button TabNamed(Control page, string title)
    {
        List<Button> all = LiveUi.All<Button>(page);
        for (int i = 0; i < all.Count; i++)
        {
            if (AutomationProperties.GetName(all[i]) == title && all[i].IsEffectivelyVisible)
            {
                return all[i];
            }
        }

        Assert.Fail("no tab " + title);
        return null!;
    }

    private static T Named<T>(Window window, string name)
        where T : Control
    {
        List<T> all = LiveUi.All<T>(window);
        for (int i = 0; i < all.Count; i++)
        {
            if (all[i].Name == name)
            {
                return all[i];
            }
        }

        Assert.Fail("the form has no " + name);
        return null!;
    }

    private static TextBox BoxWith(Window form, string placeholder)
    {
        List<TextBox> all = LiveUi.All<TextBox>(form);
        for (int i = 0; i < all.Count; i++)
        {
            if (all[i].PlaceholderText != null && all[i].PlaceholderText!.StartsWith(placeholder, StringComparison.Ordinal))
            {
                return all[i];
            }
        }

        Assert.Fail("the form has no box for " + placeholder);
        return null!;
    }

    private static CheckBox CheckWith(Window form, string words)
    {
        List<CheckBox> all = LiveUi.All<CheckBox>(form);
        for (int i = 0; i < all.Count; i++)
        {
            if (all[i].Content is string text && text == words)
            {
                return all[i];
            }
        }

        Assert.Fail("the form has no tick box " + words);
        return null!;
    }

    private static TextBlock TextWith(Control page, string words)
    {
        List<TextBlock> all = LiveUi.All<TextBlock>(page);
        for (int i = 0; i < all.Count; i++)
        {
            if (all[i].Text == words)
            {
                return all[i];
            }
        }

        Assert.Fail("the page does not show " + words);
        return null!;
    }

    private static CheckBox CheckStarting(Control page, string words)
    {
        List<CheckBox> all = LiveUi.All<CheckBox>(page);
        for (int i = 0; i < all.Count; i++)
        {
            if (all[i].Content is string text && text.StartsWith(words, StringComparison.Ordinal))
            {
                return all[i];
            }
        }

        Assert.Fail("no tick box " + words);
        return null!;
    }

    // The box on screen that shows this value, found by giving the value a word no other box has.
    private static TextBox BoxBound(Control page, Func<string> read, Action<string> write)
    {
        string before = read();
        write("front-page-mark");
        Dispatcher.UIThread.RunJobs();
        List<TextBox> all = LiveUi.All<TextBox>(page);
        TextBox? found = null;
        for (int i = 0; i < all.Count; i++)
        {
            if (all[i].Text == "front-page-mark" && all[i].IsEffectivelyVisible)
            {
                found = all[i];
            }
        }

        write(before);
        Dispatcher.UIThread.RunJobs();
        Assert.That(found, Is.Not.Null, "the page has a box for the value");
        return found!;
    }

    private static Control SideItem(Window window, string key)
    {
        List<RetroFrame.Avalonia.Controls.SideNavItem> items = LiveUi.All<RetroFrame.Avalonia.Controls.SideNavItem>(window);
        for (int i = 0; i < items.Count; i++)
        {
            if (items[i].Key == key)
            {
                return items[i];
            }
        }

        Assert.Fail("no side panel entry " + key);
        return null!;
    }

    // True when a card counts requests that have been answered: a figure other than "0 requests".
    private static bool SomeRequests(Control overview)
    {
        List<TextBlock> all = LiveUi.All<TextBlock>(overview);
        for (int i = 0; i < all.Count; i++)
        {
            string text = all[i].Text ?? string.Empty;
            if (text.EndsWith(" requests", StringComparison.Ordinal) && text != "0 requests")
            {
                return true;
            }
        }

        return false;
    }

    private static DataGrid GridWith(Control page, string firstColumn)
    {
        List<DataGrid> all = LiveUi.All<DataGrid>(page);
        for (int i = 0; i < all.Count; i++)
        {
            if (all[i].IsEffectivelyVisible && all[i].Columns.Count > 0 && firstColumn.Equals(all[i].Columns[0].Header))
            {
                return all[i];
            }
        }

        Assert.Fail("no grid with the column " + firstColumn);
        return null!;
    }

    // The n-th tick box of the group's row, counted from the left.
    private static CheckBox RightBox(DataGrid grid, string group, int n)
    {
        List<DataGridRow> rows = LiveUi.All<DataGridRow>(grid);
        for (int i = 0; i < rows.Count; i++)
        {
            if (rows[i].IsEffectivelyVisible && LiveUi.Shows(rows[i], group))
            {
                return LiveUi.All<CheckBox>(rows[i])[n];
            }
        }

        Assert.Fail("no row for the group " + group);
        return null!;
    }

    private static int GroupAt(UsersViewModel model, string name)
    {
        for (int i = 0; i < model.Groups.Count; i++)
        {
            if (model.Groups[i].GroupName == name)
            {
                return i;
            }
        }

        return -1;
    }

    private static int UserAt(UsersViewModel model, string name)
    {
        for (int i = 0; i < model.Users.Count; i++)
        {
            if (model.Users[i].Username == name)
            {
                return i;
            }
        }

        return -1;
    }

    private static async Task<FormWindow> OpenForm(string heading)
    {
        FormWindow? found = null;
        await LiveUi.WaitUntil(() =>
        {
            for (int i = 0; i < FormWindow.Open.Count; i++)
            {
                if (FormWindow.Open[i].Heading == heading)
                {
                    found = FormWindow.Open[i];
                    return true;
                }
            }

            return false;
        }, Slow, "the form \"" + heading + "\" to open");
        return found!;
    }
}
