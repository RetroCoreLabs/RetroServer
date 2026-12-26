//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs
// RetroFS -- Accessing yesterday's data with today's standards
//

using Avalonia.Controls;
using Avalonia.Headless.NUnit;
using RetroAdmin.Desktop.Services.ServerControl;
using RetroAdmin.Desktop.ViewModels;
using RetroAdmin.Desktop.Views;
using RetroIO.Management.Contracts;

namespace RetroAdmin.Desktop.Tests;

/// <summary>
/// How pages are laid out, driven in RetroAdmin's real windows against a real RetroServer: the XMSG hub's Monitor and
/// Settings tabs.
/// </summary>
/// <remarks>
/// Ronny, 2026-12-26: the XMSG hub had one combined page, unlike Dial-up and the X.25 switch, which have a Monitor and
/// a Settings page.
/// </remarks>
[TestFixture]
[NonParallelizable]
[Category("Integration")]
[Category("ProcessSpawn")]
public class LivePageLayoutWindowTests
{
    private const double Slow = 30;

    private LiveServer _server = null!;

    [OneTimeSetUp]
    public async Task StartServer()
    {
        // The hub on, so its module page is in the side panel.
        _server = await LiveServer.StartAsync(data =>
            File.WriteAllText(Path.Combine(data, "xmsghub-config.json"), "{\"Enabled\":true}"));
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
    /// The XMSG hub's module page has a Monitor tab with the live views (members, log, frames) and no settings, and a
    /// Settings tab with every setting, whose Save reaches the server.
    /// </summary>
    [AvaloniaTest]
    public async Task XmsgHub_HasAMonitorAndASettingsTab()
    {
        await using ManagementConnection oracle = await _server.OracleAsync();
        await using ManagementConnection connection = _server.NewConnection();
        (MainWindow window, MainWindowViewModel shell) = await LiveServerWindowTests.SignInAsync(connection);
        try
        {
            LiveServerWindowTests.ClickSide(window, MainWindowViewModel.ModuleTab + ModulesViewModel.XmsgHub);
            ModulePageView module = await LiveServerWindowTests.OnScreen<ModulePageView>(window);
            ModulePageViewModel model = (ModulePageViewModel)module.DataContext!;
            Assert.That(model.Views.Count, Is.EqualTo(2), "the hub has two tabs");
            Assert.That(model.Views[0].Title + "," + model.Views[1].Title, Is.EqualTo("Monitor,Settings"));

            // Monitor: the live views, no settings.
            await LiveServerWindowTests.OpenModuleView(window, "Monitor");
            XmsgHubView monitor = await LiveServerWindowTests.OnScreen<XmsgHubView>(window);
            Assert.That(LiveUi.All<DataGrid>(monitor).Count, Is.EqualTo(3), "members, log and frames:\n" + LiveUi.TextOf(monitor));
            Assert.That(LiveUi.Shows(monitor, "State"), Is.True);
            Assert.That(LiveUi.Shows(monitor, "TCP port"), Is.False, "no settings on the Monitor tab");

            // Settings: every field, and Save reaches the server.
            await LiveServerWindowTests.OpenModuleView(window, "Settings");
            XmsgHubSettingsView settings = await LiveServerWindowTests.OnScreen<XmsgHubSettingsView>(window);
            string[] fields = { "TCP port", "Listen address", "Join another hub", "Capture file (pcap)", "Frames kept", "Log lines kept",
                "Status line every (s)", "Uplink login user", "Uplink login password", "TLS port", "TLS certificate" };
            for (int i = 0; i < fields.Length; i++)
            {
                Assert.That(LiveUi.Shows(settings, fields[i]), Is.True, "the Settings tab has " + fields[i]);
            }

            XmsgHubSettingsViewModel page = (XmsgHubSettingsViewModel)settings.DataContext!;
            await LiveUi.WaitUntil(() => page.Port.Length > 0 && page.FrameBufferSize.Length > 0, Slow, "the settings to load");
            page.FrameBufferSize = "1234";
            LiveUi.Press(LiveUi.ButtonWith(settings, "Save"));
            await LiveUi.WaitUntil(() => FramesKept(oracle) == 1234, Slow, "the server to keep 1234 frames", () => page.SettingsMessage);
        }
        finally
        {
            LiveServerWindowTests.Close(window, shell);
        }
    }

    /// <summary>
    /// Users and Groups: a Users tab and a Groups tab; no new-user fields on the page; "Create user..." and "Create
    /// group..." open a form with Cancel and the create button, and what it makes is on the server; and in a short
    /// window the page scrolls.
    /// </summary>
    [AvaloniaTest]
    public async Task UsersAndGroups_TabsFormsAndScrolling()
    {
        await using ManagementConnection oracle = await _server.OracleAsync();
        await using ManagementConnection connection = _server.NewConnection();
        (MainWindow window, MainWindowViewModel shell) = await LiveServerWindowTests.SignInAsync(connection);
        try
        {
            LiveServerWindowTests.ClickSide(window, "Users");
            UsersView page = await LiveServerWindowTests.OnScreen<UsersView>(window);
            UsersViewModel model = (UsersViewModel)page.DataContext!;
            Assert.That(model.Sections.Items.Count, Is.EqualTo(2));
            Assert.That(model.Sections.Items[0].Title + "," + model.Sections.Items[1].Title, Is.EqualTo("Users,Groups"));
            Assert.That(LiveUi.Shows(page, "Create New User"), Is.False, "no fixed new-user panel");
            Assert.That(LiveUi.Shows(page, "Create New Group"), Is.False, "no fixed new-group panel");

            // Create a user through the form.
            LiveUi.Press(LiveUi.ButtonWith(page, "Create user..."));
            FormWindow form = await OpenForm("Create a user");
            Assert.That(LiveUi.ButtonWith(form, "Cancel"), Is.Not.Null);
            Assert.That(LiveUi.ButtonWith(form, "Create user"), Is.Not.Null);
            Named<TextBox>(form, "NewUserName").Text = "bob";
            Named<TextBox>(form, "NewUserPassword").Text = "bobpass1";
            await form.PressMainAsync();
            Assert.That(form.Problem, Is.Empty, "the server refused the user");
            await LiveUi.WaitUntil(() => HasUser(oracle, "bob"), Slow, "the server to have the user bob");

            // Cancel makes nothing.
            LiveUi.Press(LiveUi.ButtonWith(page, "Create user..."));
            form = await OpenForm("Create a user");
            Named<TextBox>(form, "NewUserName").Text = "carol";
            form.PressCancel();
            Assert.That(HasUser(oracle, "carol"), Is.False, "Cancel made no user");

            // Groups tab, and a group through the form.
            await LiveServerWindowTests.OpenSectionTab(page, "Groups");
            await LiveUi.WaitUntil(() => model.Sections.Current == "groups", Slow, "the Groups tab to open");
            LiveUi.Press(LiveUi.ButtonWith(page, "Create group..."));
            form = await OpenForm("Create a group");
            Assert.That(LiveUi.ButtonWith(form, "Create group"), Is.Not.Null);
            Named<TextBox>(form, "NewGroupName").Text = "PLANC";
            await form.PressMainAsync();
            Assert.That(form.Problem, Is.Empty, "the server refused the group");
            await LiveUi.WaitUntil(() => HasGroup(oracle, "PLANC"), Slow, "the server to have the group PLANC");

            // A short window: the Users tab with a user chosen is taller than the window, and the page scrolls.
            await LiveServerWindowTests.OpenSectionTab(page, "Users");
            await LiveUi.WaitUntil(() => model.Users.Count > 0, Slow, "the users to load");
            model.SelectedUser = model.Users[0];
            window.Height = 500;
            ScrollViewer body = page.FindControl<ScrollViewer>("Body")!;
            await LiveUi.WaitUntil(() => body.Extent.Height > body.Viewport.Height + 1 && body.Viewport.Height > 0, Slow,
                "the Users tab to be taller than a short window", () => "extent " + body.Extent.Height + ", viewport " + body.Viewport.Height);
            body.Offset = new Avalonia.Vector(0, body.Extent.Height);
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            Assert.That(body.Offset.Y, Is.GreaterThan(0), "the page scrolled");
        }
        finally
        {
            LiveServerWindowTests.Close(window, shell);
        }
    }

    /// <summary>
    /// Every data grid on every page the side panel opens lets columns be resized and sorted and scrolls when it does
    /// not fit; and a click on a header really sorts (the users grid by user name, then the other way).
    /// </summary>
    [AvaloniaTest]
    public async Task EveryDataGrid_ResizesSortsAndScrolls()
    {
        await using ManagementConnection connection = _server.NewConnection();
        (MainWindow window, MainWindowViewModel shell) = await LiveServerWindowTests.SignInAsync(connection);
        try
        {
            string[] pages = { "Users", "Firewall", "Security", "StorageFolders", "FileRights", "Startup", "CosmosPacks", "Mounts",
                "Volumes", "Telemetry", "Logs", MainWindowViewModel.ModuleTab + ModulesViewModel.XmsgHub };
            List<string> wrong = new List<string>();
            int grids = 0;
            for (int p = 0; p < pages.Length; p++)
            {
                LiveServerWindowTests.ClickSide(window, pages[p]);
                Avalonia.Threading.Dispatcher.UIThread.RunJobs();
                string page = pages[p];
                await LiveUi.WaitUntil(() => (window.DataContext as MainWindowViewModel)?.CurrentPage != null, Slow, page + " to open");
                List<DataGrid> all = LiveUi.All<DataGrid>(window);
                for (int i = 0; i < all.Count; i++)
                {
                    DataGrid grid = all[i];
                    grids++;
                    if (!grid.CanUserResizeColumns || !grid.CanUserSortColumns
                        || grid.HorizontalScrollBarVisibility != Avalonia.Controls.Primitives.ScrollBarVisibility.Auto
                        || grid.VerticalScrollBarVisibility != Avalonia.Controls.Primitives.ScrollBarVisibility.Auto)
                    {
                        wrong.Add(page + ": a grid (" + grid.Name + ") does not resize, sort and scroll");
                    }

                    for (int c = 0; c < grid.Columns.Count; c++)
                    {
                        DataGridColumn column = grid.Columns[c];
                        if (!column.CanUserResize || (column is DataGridTextColumn && !column.CanUserSort))
                        {
                            wrong.Add(page + ": column " + column.Header + " cannot be resized or sorted");
                        }
                    }
                }
            }

            Assert.That(wrong, Is.Empty, string.Join("\n", wrong));
            Assert.That(grids, Is.GreaterThan(5), "the pages showed their grids");

            // A click on the header sorts.
            LiveServerWindowTests.ClickSide(window, "Users");
            UsersView users = await LiveServerWindowTests.OnScreen<UsersView>(window);
            UsersViewModel model = (UsersViewModel)users.DataContext!;
            await LiveUi.WaitUntil(() => model.Users.Count >= 2, Slow, "two users or more");
            DataGrid usersGrid = LiveUi.All<DataGrid>(users)[0];
            LiveUi.Press(Header(usersGrid, "Username"));
            await LiveUi.WaitUntil(() => IsSorted(RowNames(usersGrid), 1), Slow, "the users sorted A to Z", () => string.Join(",", RowNames(usersGrid)));
            LiveUi.Press(Header(usersGrid, "Username"));
            await LiveUi.WaitUntil(() => IsSorted(RowNames(usersGrid), -1), Slow, "the users sorted Z to A", () => string.Join(",", RowNames(usersGrid)));
        }
        finally
        {
            LiveServerWindowTests.Close(window, shell);
        }
    }

    private static Control Header(DataGrid grid, string text)
    {
        List<DataGridColumnHeader> headers = LiveUi.All<DataGridColumnHeader>(grid);
        for (int i = 0; i < headers.Count; i++)
        {
            if (Equals(headers[i].Content, text))
            {
                return headers[i];
            }
        }

        Assert.Fail("no header " + text);
        return null!;
    }

    // The user names in the rows as drawn, top to bottom.
    private static List<string> RowNames(DataGrid grid)
    {
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        List<DataGridRow> rows = LiveUi.All<DataGridRow>(grid);
        List<(double Y, string Name)> found = new List<(double Y, string Name)>();
        for (int i = 0; i < rows.Count; i++)
        {
            if (rows[i].IsEffectivelyVisible && rows[i].DataContext is RetroAdmin.Desktop.Services.UserInfo user)
            {
                found.Add((rows[i].Bounds.Y, user.Username));
            }
        }

        found.Sort((a, b) => a.Y.CompareTo(b.Y));
        List<string> names = new List<string>(found.Count);
        for (int i = 0; i < found.Count; i++)
        {
            names.Add(found[i].Name);
        }

        return names;
    }

    private static bool IsSorted(List<string> names, int direction)
    {
        if (names.Count < 2)
        {
            return false;
        }

        for (int i = 1; i < names.Count; i++)
        {
            if (string.Compare(names[i - 1], names[i], StringComparison.CurrentCultureIgnoreCase) * direction > 0)
            {
                return false;
            }
        }

        return true;
    }

    private static bool HasUser(ManagementConnection oracle, string name)
    {
        ApiResponse<UserListResponse>? users = oracle.Api.GetUsersAsync().GetAwaiter().GetResult();
        if (users is not { Success: true, Data: not null })
        {
            return false;
        }

        for (int i = 0; i < users.Data.Users.Count; i++)
        {
            if (string.Equals(users.Data.Users[i].Username, name, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    private static bool HasGroup(ManagementConnection oracle, string name)
    {
        ApiResponse<GroupListResponse>? groups = oracle.Api.GetGroupsAsync().GetAwaiter().GetResult();
        if (groups is not { Success: true, Data: not null })
        {
            return false;
        }

        for (int i = 0; i < groups.Data.Groups.Count; i++)
        {
            if (string.Equals(groups.Data.Groups[i].GroupName, name, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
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

        Assert.Fail("the form has no " + name + "\n" + LiveUi.TextOf(window));
        return null!;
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

    private static int FramesKept(ManagementConnection oracle)
    {
        ApiResponse<XmsgHubSettingsDto>? settings = oracle.Api.GetXmsgHubSettingsAsync().GetAwaiter().GetResult();
        return settings is { Success: true, Data: not null } ? settings.Data.FrameBufferSize : -1;
    }
}
