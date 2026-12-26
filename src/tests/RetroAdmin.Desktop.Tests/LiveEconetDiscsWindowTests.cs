//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs
// RetroFS -- Accessing yesterday's data with today's standards
//

using Avalonia.Controls;
using Avalonia.Headless.NUnit;
using Avalonia.Threading;
using RetroAdmin.Desktop.Services.ServerControl;
using RetroAdmin.Desktop.ViewModels;
using RetroAdmin.Desktop.Views;
using RetroFrame.Avalonia.Controls;
using RetroIO.Management.Contracts;

namespace RetroAdmin.Desktop.Tests;

/// <summary>
/// The Econet discs on the Econet Settings page, driven in RetroAdmin's real windows against a real RetroServer: a grid of
/// discs with their state, a bad disc shown on its row with the reason, the default disc picked from a list, and Add,
/// Edit and Remove through forms with Cancel.
/// </summary>
/// <remarks>
/// Ronny, 2026-12-26: a mistake in the disc settings must never stop RetroServer, and the discs must be a proper settings
/// window like the Mounted volumes page, with every disc problem shown clearly on the row of the disc that failed. The
/// server here starts with one good disc (WORK) and one whose folder does not exist (GAMES).
/// </remarks>
[TestFixture]
[NonParallelizable]
[Category("Integration")]
[Category("ProcessSpawn")]
public class LiveEconetDiscsWindowTests
{
    private const double Slow = 30;

    private LiveServer _server = null!;
    private string _work = null!;
    private string _spare = null!;

    [OneTimeSetUp]
    public async Task StartServer()
    {
        _server = await LiveServer.StartAsync(data =>
        {
            _work = Path.Combine(data, "disc-work");
            _spare = Path.Combine(data, "disc-spare");
            Directory.CreateDirectory(_work);
            Directory.CreateDirectory(_spare);
            string missing = Path.Combine(data, "no-such-folder");
            File.WriteAllText(Path.Combine(data, "econet-config.json"),
                "{\"Enabled\":true,\"DiscName\":\"WORK\",\"Discs\":["
                + "{\"Index\":0,\"AcornName\":\"WORK\",\"Provider\":\"native\",\"Uri\":" + Json(_work) + "},"
                + "{\"Index\":1,\"AcornName\":\"GAMES\",\"Provider\":\"native\",\"Uri\":" + Json(missing) + "}]}");
        });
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
    /// The grid lists both discs; GAMES says on its row that its folder does not exist; the default disc is picked from a
    /// list of the discs; Add makes a disc through a form (Cancel first, then Create), Edit renames it, and Remove takes it
    /// out, each saved on the server.
    /// </summary>
    [AvaloniaTest]
    public async Task EconetDiscs_GridShowsTheBadDiscWithTheReason_AndAddEditRemoveWork()
    {
        await using ManagementConnection oracle = await _server.OracleAsync();
        await using ManagementConnection connection = _server.NewConnection();
        (MainWindow window, MainWindowViewModel shell) = await LiveServerWindowTests.SignInAsync(connection);
        try
        {
            LiveServerWindowTests.ClickSide(window, "Module." + ModulesViewModel.Econet);
            await LiveServerWindowTests.OpenModuleView(window, "Settings");
            SettingsView page = await LiveServerWindowTests.OnScreen<SettingsView>(window);
            DataGrid grid = Named<DataGrid>(page, "EconetDiscsGrid");
            await LiveUi.WaitUntil(() => RowWith(grid, "GAMES") != null && RowWith(grid, "WORK") != null, Slow,
                "the disc grid to list WORK and GAMES", () => LiveUi.TextOf(grid));

            // The bad disc says why on its own row; the good one is served.
            Assert.That(RowWith(grid, "GAMES"), Does.Contain("Problem").And.Contain("no-such-folder"), "the GAMES row names the missing folder");
            Assert.That(RowWith(grid, "WORK"), Does.Contain("Open").And.Contain("Yes"), "WORK is served and is the default");

            // The default disc is a list of the discs, not a box to type in.
            ComboBox defaultDisc = Named<ComboBox>(page, "EconetDefaultDisc");
            Assert.That(defaultDisc.IsEffectivelyVisible, Is.True, "the default disc is picked from a list");
            Assert.That(Named<TextBox>(page, "EconetDefaultDiscText").IsEffectivelyVisible, Is.False, "no box to type a default disc in");
            Assert.That(defaultDisc.SelectedItem, Is.EqualTo("WORK"));
            Assert.That(defaultDisc.ItemCount, Is.EqualTo(2), "the list holds the two discs");

            // Add, Cancel first: nothing is saved.
            LiveUi.Press(LiveUi.ButtonWith(page, "Add disc..."));
            FormWindow add = await OpenForm("Add an Econet disc");
            Assert.That(LiveUi.ButtonWith(add, "Cancel"), Is.Not.Null);
            LiveUi.Press(LiveUi.ButtonWith(add, "Cancel"));
            await LiveUi.WaitUntil(() => !IsOpen("Add an Econet disc"), Slow, "the form to close on Cancel");
            Assert.That(await DiscCount(oracle), Is.EqualTo(2), "Cancel saved nothing");

            // Add for real: a folder disc.
            LiveUi.Press(LiveUi.ButtonWith(page, "Add disc..."));
            add = await OpenForm("Add an Econet disc");
            Named<TextBox>(add, "DiscName").Text = "SPARE";
            ComboBox kind = Named<ComboBox>(add, "DiscKind");
            kind.SelectedIndex = 1;
            Dispatcher.UIThread.RunJobs();
            Named<TextBox>(add, "DiscAddress").Text = _spare;
            await add.PressMainAsync();
            await LiveUi.WaitUntil(() => RowWith(grid, "SPARE") != null, Slow, "the grid to list SPARE", () => add.Problem + "\n" + LiveUi.TextOf(grid));
            EconetDiscDto? spare = await Disc(oracle, "SPARE");
            Assert.That(spare, Is.Not.Null, "the server has the new disc");
            Assert.That(spare!.Provider == "native" && spare.Uri == _spare && spare.Index == 2, Is.True, "saved as typed");
            Assert.That(RowWith(grid, "SPARE"), Does.Contain("Not opened"), "a new disc is used at the next start");

            // Edit: rename it.
            SelectRow(page, "SPARE");
            LiveUi.Press(LiveUi.ButtonWith(page, "Edit disc..."));
            FormWindow edit = await OpenForm("Change the disc SPARE");
            Assert.That(Named<TextBox>(edit, "DiscAddress").Text, Is.EqualTo(_spare), "the form starts filled in");
            Named<TextBox>(edit, "DiscName").Text = "EXTRA";
            await edit.PressMainAsync();
            await LiveUi.WaitUntil(() => RowWith(grid, "EXTRA") != null, Slow, "the grid to show the new name", () => edit.Problem + "\n" + LiveUi.TextOf(grid));
            Assert.That(await Disc(oracle, "EXTRA"), Is.Not.Null, "the server has the new name");

            // Remove it.
            SelectRow(page, "EXTRA");
            LiveUi.Press(LiveUi.ButtonWith(page, "Remove disc..."));
            DialogWindow ask = await OpenQuestion("Remove the disc EXTRA?");
            Assert.That(ask.Press("Remove"), Is.True);
            await LiveUi.WaitUntil(() => RowWith(grid, "EXTRA") == null, Slow, "the grid to drop EXTRA", () => LiveUi.TextOf(grid));
            Assert.That(await Disc(oracle, "EXTRA"), Is.Null, "the server no longer has EXTRA");
            Assert.That(RowWith(grid, "GAMES"), Does.Contain("no-such-folder"), "the bad disc still says why");
            LiveUi.Picture(window, "econet-discs");
        }
        finally
        {
            LiveServerWindowTests.Close(window, shell);
        }
    }

    /// <summary>
    /// The Modules page restarts one module after asking: Cancel does nothing, Restart stops and starts Econet with the
    /// settings saved now and the row says Running. With a default disc saved whose folder is missing, the restart
    /// fails, the row says Failed with the reason, and RetroServer keeps running; the good default saved again and a
    /// restart bring Econet back.
    /// </summary>
    [AvaloniaTest]
    public async Task ModulesPage_RestartAsksFirst_AndShowsRunningOrTheReasonItFailed()
    {
        await using ManagementConnection oracle = await _server.OracleAsync();
        await using ManagementConnection connection = _server.NewConnection();
        (MainWindow window, MainWindowViewModel shell) = await LiveServerWindowTests.SignInAsync(connection);
        try
        {
            LiveServerWindowTests.ClickSide(window, "Modules");
            ModulesView modules = await LiveServerWindowTests.OnScreen<ModulesView>(window);
            Button restart = null!;
            await LiveUi.WaitUntil(() => (restart = RestartButton(modules, "Econet")!) != null && restart.IsEffectivelyVisible, Slow,
                "the Restart button of Econet", () => LiveUi.TextOf(modules));

            // Cancel: nothing is restarted.
            string startedBefore = (await LiveServer.StateOfAsync(oracle, "econet")).State;
            LiveUi.Press(restart);
            DialogWindow ask = await OpenQuestion("Restart Econet now?");
            ask.Press("Cancel");
            await LiveUi.WaitUntil(() => !IsOpen("Restart Econet now?"), Slow, "the question to close on Cancel");
            Assert.That(LiveUi.Shows(modules, "Econet restarted."), Is.False, "Cancel restarted nothing");
            Assert.That((await LiveServer.StateOfAsync(oracle, "econet")).State, Is.EqualTo(startedBefore));

            // A default disc whose folder is missing, saved, then Restart: Econet fails and the row says why.
            ApiResponse<EconetSettingsDto>? saved = await oracle.Api.UpdateEconetSettingsAsync(new UpdateEconetSettingsRequest { DiscName = "GAMES" });
            Assert.That(saved?.Success, Is.True, saved?.Error?.Message);
            LiveUi.Press(restart);
            (await OpenQuestion("Restart Econet now?")).Press("Restart");
            await LiveUi.WaitUntil(() => LiveUi.Shows(modules, "Econet did not start again"), Slow,
                "the page to say Econet did not start again", () => LiveUi.TextOf(modules));
            Assert.That(LiveUi.Shows(modules, "Failed: "), Is.True, "the row shows Failed with the reason");
            Assert.That(LiveUi.TextOf(modules), Does.Contain("GAMES"), "the reason names the disc");
            ProtocolServerStateDto failed = await LiveServer.StateOfAsync(oracle, "econet");
            Assert.That(failed.State, Is.EqualTo("Failed"));
            Assert.That(System.Diagnostics.Process.GetProcessById(_server.ProcessId).HasExited, Is.False, "RetroServer keeps running");

            // The good default saved again: Restart brings Econet back, and the row says Running.
            saved = await oracle.Api.UpdateEconetSettingsAsync(new UpdateEconetSettingsRequest { DiscName = "WORK" });
            Assert.That(saved?.Success, Is.True, saved?.Error?.Message);
            LiveUi.Press(restart);
            (await OpenQuestion("Restart Econet now?")).Press("Restart");
            await LiveUi.WaitUntil(() => LiveUi.Shows(modules, "Econet restarted."), Slow,
                "the page to say Econet restarted", () => LiveUi.TextOf(modules));
            Assert.That(LiveUi.Shows(modules, "Running"), Is.True, "the row says Running");
            Assert.That((await LiveServer.StateOfAsync(oracle, "econet")).State, Is.EqualTo("Running"));
        }
        finally
        {
            LiveServerWindowTests.Close(window, shell);
        }
    }

    // The Restart button on a module's row, found by the name it is announced with.
    private static Button? RestartButton(ModulesView modules, string name)
    {
        List<Button> buttons = LiveUi.All<Button>(modules);
        for (int i = 0; i < buttons.Count; i++)
        {
            if (Avalonia.Automation.AutomationProperties.GetName(buttons[i]) == "Restart " + name)
            {
                return buttons[i];
            }
        }

        return null;
    }
    private static string Json(string text)
    {
        return System.Text.Json.JsonSerializer.Serialize(text);
    }

    private static async Task<int> DiscCount(ManagementConnection oracle)
    {
        ApiResponse<EconetSettingsDto>? settings = await oracle.Api.GetEconetSettingsAsync();
        return settings?.Data?.Discs.Count ?? -1;
    }

    private static async Task<EconetDiscDto?> Disc(ManagementConnection oracle, string name)
    {
        ApiResponse<EconetSettingsDto>? settings = await oracle.Api.GetEconetSettingsAsync();
        List<EconetDiscDto> discs = settings?.Data?.Discs ?? new List<EconetDiscDto>();
        for (int i = 0; i < discs.Count; i++)
        {
            if (discs[i].AcornName == name)
            {
                return discs[i];
            }
        }

        return null;
    }

    // The text of the grid row of the disc, or null when there is none.
    private static string? RowWith(DataGrid grid, string name)
    {
        Dispatcher.UIThread.RunJobs();
        List<DataGridRow> rows = LiveUi.All<DataGridRow>(grid);
        for (int i = 0; i < rows.Count; i++)
        {
            // The grid keeps row objects for reuse; one that is not on screen is not a row.
            if (rows[i].IsEffectivelyVisible && rows[i].DataContext is EconetDiscRow row && row.Name == name)
            {
                return LiveUi.TextOf(rows[i]).Replace('\n', '|');
            }
        }

        return null;
    }

    // Picks a row, as a click on it does.
    private static void SelectRow(SettingsView page, string name)
    {
        SettingsViewModel model = (SettingsViewModel)page.DataContext!;
        for (int i = 0; i < model.EconetDiscRows.Count; i++)
        {
            if (model.EconetDiscRows[i].Name == name)
            {
                Named<DataGrid>(page, "EconetDiscsGrid").SelectedItem = model.EconetDiscRows[i];
                Dispatcher.UIThread.RunJobs();
                return;
            }
        }

        Assert.Fail("no disc row " + name);
    }

    private static T Named<T>(Avalonia.Visual root, string name)
        where T : Control
    {
        List<T> all = LiveUi.All<T>(root);
        for (int i = 0; i < all.Count; i++)
        {
            if (all[i].Name == name)
            {
                return all[i];
            }
        }

        Assert.Fail("no " + name + " on screen\n" + LiveUi.TextOf(root));
        return null!;
    }

    private static bool IsOpen(string heading)
    {
        for (int i = 0; i < FormWindow.Open.Count; i++)
        {
            if (FormWindow.Open[i].Heading == heading)
            {
                return true;
            }
        }

        return false;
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

    private static async Task<DialogWindow> OpenQuestion(string heading)
    {
        DialogWindow? found = null;
        await LiveUi.WaitUntil(() =>
        {
            for (int i = 0; i < Dialogs.Open.Count; i++)
            {
                if (Dialogs.Open[i].Heading == heading)
                {
                    found = Dialogs.Open[i];
                    return true;
                }
            }

            return false;
        }, Slow, "the question \"" + heading + "\" to open");
        return found!;
    }
}
