//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs
// RetroFS -- Accessing yesterday's data with today's standards
//

using System.Net;
using System.Net.Sockets;
using System.Text;
using Avalonia.Controls;
using Avalonia.Headless.NUnit;
using Avalonia.Threading;
using RetroAdmin.Desktop.Services.ServerControl;
using RetroAdmin.Desktop.ViewModels;
using RetroAdmin.Desktop.Views;
using RetroFrame.Avalonia.Controls;
using RetroIO.Management.Contracts;
using RetroIO.Protocols.Econet.Client;

namespace RetroAdmin.Desktop.Tests;

/// <summary>
/// The Storage pages ("Mounted volumes", "ND disk packs") driven in RetroAdmin's real windows against a real RetroServer
/// whose Econet disc and COSMOS file server are made from a mounted volume, checked through the protocols themselves.
/// </summary>
/// <remarks>
/// Each test adds, changes and removes
/// through the page's own buttons and forms, then reads a file through the Econet file server (a real AUN client over
/// UDP) and lists files through the COSMOS file server's packs, to see that the running servers use the change at once.
/// </remarks>
[TestFixture]
[NonParallelizable]
[Category("Integration")]
[Category("ProcessSpawn")]
public class LiveStorageWindowTests
{
    private const double Slow = 30;

    private LiveServer _server = null!;
    private string _first = null!;
    private string _second = null!;

    [OneTimeSetUp]
    public async Task StartServer()
    {
        _server = await LiveServer.StartAsync(data =>
        {
            // Two folders. A volume "work" starts on the first; the Econet disc 0 (WORK) and the COSMOS file server are
            // made from it. Each folder has one file at its top (what an Econet user sees) and one in the user SYSTEM's
            // folder (what the COSMOS file server's user SYSTEM sees).
            _first = Path.Combine(data, "vol-first");
            _second = Path.Combine(data, "vol-second");
            WriteVolume(_first, "FIRST");
            WriteVolume(_second, "SECOND");
            File.WriteAllText(Path.Combine(data, "mounts.json"),
                "{\"version\":1,\"mounts\":[{\"volumeId\":\"work\",\"providerType\":\"native\",\"sourceUri\":" + Json(_first) + "}]}");
            // DiscName names the one listed disc: with any other name the server does not start (RetroIO's
            // FileServerBootstrap.EnsureLayout with Discs).
            File.WriteAllText(Path.Combine(data, "econet-config.json"),
                "{\"Enabled\":true,\"DiscName\":\"WORK\",\"Discs\":[{\"Index\":0,\"AcornName\":\"WORK\",\"MountRef\":\"work\"}]}");
            File.WriteAllText(Path.Combine(data, "xmsgnode-config.json"),
                "{\"Enabled\":true,\"FileServerEnabled\":true,\"FileServerMountRef\":\"work\"}");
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
    /// The "Mounted volumes" page is a grid with the modules that use each volume; Add makes a new one through a form;
    /// Edit moves "work" to the other folder and the running Econet disc and COSMOS file server serve that folder at
    /// once; Remove of "work" is refused with the reason on screen; Remove of the new one takes it out everywhere.
    /// </summary>
    [AvaloniaTest]
    public async Task MountedVolumes_AddEditRemove_TheRunningServersFollowAtOnce()
    {
        await using ManagementConnection oracle = await _server.OracleAsync();
        await using ManagementConnection connection = _server.NewConnection();
        (MainWindow window, MainWindowViewModel shell) = await LiveServerWindowTests.SignInAsync(connection);
        try
        {
            // Both protocols serve the first folder.
            await LiveUi.WaitUntil(() => EconetRead("FIRST") == "first", Slow, "the Econet disc to serve the first folder", () => EconetRead("FIRST") ?? "nothing");
            await LiveUi.WaitUntil(() => CosmosHas(oracle, "FIRST"), Slow, "the COSMOS file server to serve the first folder", () => CosmosFiles(oracle));

            LiveServerWindowTests.ClickSide(window, "Mounts");
            MountsView page = await LiveServerWindowTests.OnScreen<MountsView>(window);
            DataGrid grid = LiveUi.All<DataGrid>(page).Count == 1 ? LiveUi.All<DataGrid>(page)[0] : null!;
            Assert.That(grid, Is.Not.Null, "the page shows one grid of volumes:\n" + LiveUi.TextOf(page));
            await LiveUi.WaitUntil(() => RowWith(grid, "work") != null, Slow, "the grid to list the volume work", () => LiveUi.TextOf(grid));
            string workRow = RowWith(grid, "work")!;
            Assert.That(workRow, Does.Contain("Econet disc 0 (WORK)").And.Contain("COSMOS file server"), "the Used by column");
            Assert.That(workRow, Does.Contain("Served now by"), "the State column");

            // Add: a form with Cancel and Create, no text box of lines.
            LiveUi.Press(LiveUi.ButtonWith(page, "Add volume..."));
            FormWindow add = await OpenForm("Add a volume");
            Assert.That(LiveUi.ButtonWith(add, "Cancel"), Is.Not.Null);
            Named<TextBox>(add, "VolumeName").Text = "spare";
            Named<TextBox>(add, "VolumeAddress").Text = _second;
            Named<CheckBox>(add, "VolumeReadOnly").IsChecked = true;
            await add.PressMainAsync();
            await LiveUi.WaitUntil(() => RowWith(grid, "spare") != null, Slow, "the grid to list the new volume", () => add.Problem + "\n" + LiveUi.TextOf(grid));
            MountDto? spare = await Volume(oracle, "spare");
            Assert.That(spare, Is.Not.Null, "the server has the new volume");
            Assert.That(spare!.IsReadOnly && spare.SourceUri == _second && spare.ProviderType == "native", Is.True, "saved as typed");
            Assert.That(RowWith(grid, "spare"), Does.Contain("Not served now").And.Contain("Nothing"));

            // Edit: "work" moves to the second folder; both running servers follow without a restart.
            SelectRow(page, "work");
            LiveUi.Press(LiveUi.ButtonWith(page, "Edit..."));
            FormWindow edit = await OpenForm("Change the volume work");
            Assert.That(Named<TextBox>(edit, "VolumeAddress").Text, Is.EqualTo(_first), "the form starts filled in");
            Named<TextBox>(edit, "VolumeAddress").Text = _second;
            await edit.PressMainAsync();
            Assert.That(edit.Problem, Is.Empty, "the save was refused");
            await LiveUi.WaitUntil(() => EconetRead("SECOND") == "second", Slow, "the Econet disc to serve the second folder at once", () => EconetRead("SECOND") ?? "nothing");
            Assert.That(EconetRead("FIRST"), Is.Null, "the first folder's file is gone from the Econet disc");
            await LiveUi.WaitUntil(() => CosmosHas(oracle, "SECOND") && !CosmosHas(oracle, "FIRST"), Slow, "the COSMOS file server to serve the second folder at once", () => CosmosFiles(oracle));

            // Remove "work": refused with the reason, which names the modules; the volume stays.
            AppFrame frame = window.FindControl<AppFrame>("Frame")!;
            SelectRow(page, "work");
            LiveUi.Press(LiveUi.ButtonWith(page, "Remove..."));
            DialogWindow ask = await OpenQuestion("Remove the volume work?");
            Assert.That(ask.Press("Remove"), Is.True);
            await LiveUi.WaitUntil(() => !string.IsNullOrEmpty(frame.ErrorMessage), Slow, "the page to say why work cannot be removed");
            Assert.That(frame.ErrorMessage, Does.Contain("cannot be removed").And.Contain("Econet disc 0 (WORK)").And.Contain("COSMOS file server"));
            Assert.That(await Volume(oracle, "work"), Is.Not.Null, "work is still there");
            Assert.That(EconetRead("SECOND"), Is.EqualTo("second"), "the Econet disc still serves it");

            // Remove "spare": gone from the grid and from the server.
            SelectRow(page, "spare");
            LiveUi.Press(LiveUi.ButtonWith(page, "Remove..."));
            ask = await OpenQuestion("Remove the volume spare?");
            Assert.That(ask.Press("Remove"), Is.True);
            await LiveUi.WaitUntil(() => RowWith(grid, "spare") == null, Slow, "the grid to drop spare", () => LiveUi.TextOf(grid));
            Assert.That(await Volume(oracle, "spare"), Is.Null, "the server no longer has spare");
            LiveUi.Picture(window, "storage-mounted-volumes");
        }
        finally
        {
            LiveServerWindowTests.Close(window, shell);
        }
    }

    /// <summary>
    /// The "ND disk packs" page is a grid; Add makes a folder pack and a disk image pack through the form, and the running
    /// COSMOS file server lists their files at once; Edit changes a pack's name; Remove takes both out of the file server.
    /// </summary>
    [AvaloniaTest]
    public async Task DiskPacks_AddEditRemove_TheFileServerFollowsAtOnce()
    {
        // A folder with one user SYSTEM and one file, and an empty floppy image with the user SYSTEM.
        string folder = Path.Combine(_server.DataPath, "pack-folder");
        Directory.CreateDirectory(Path.Combine(folder, "SYSTEM"));
        File.WriteAllText(Path.Combine(folder, "SYSTEM", "PACKFILE"), "pack");
        string image = Path.Combine(_server.DataPath, "pack-image.img");
        RetroIO.Storage.Ndfs.Creation.NdfsImageCreator.CreateImage(image, new RetroIO.Storage.Ndfs.Creation.NdfsImageCreationOptions
        {
            Template = RetroIO.Storage.Ndfs.Creation.NdfsImageTemplate.Floppy360KB,
            DirectoryName = "FLOPPY",
        });

        await using ManagementConnection oracle = await _server.OracleAsync();
        await using ManagementConnection connection = _server.NewConnection();
        (MainWindow window, MainWindowViewModel shell) = await LiveServerWindowTests.SignInAsync(connection);
        try
        {
            LiveServerWindowTests.ClickSide(window, "CosmosPacks");
            CosmosPacksView page = await LiveServerWindowTests.OnScreen<CosmosPacksView>(window);
            Assert.That(LiveUi.All<DataGrid>(page).Count, Is.EqualTo(1), "the page shows one grid of packs:\n" + LiveUi.TextOf(page));
            DataGrid grid = LiveUi.All<DataGrid>(page)[0];
            await LiveUi.WaitUntil(() => PackRowWith(grid, "PACK-ONE") != null, Slow, "the grid to list PACK-ONE", () => LiveUi.TextOf(grid));
            Assert.That(PackRowWith(grid, "PACK-ONE"), Does.Contain("Default"), "the Default column");
            Assert.That(LivePageLayoutWindowTests.CutHeadings(grid), Is.Empty, "headings cut short");

            // Add a folder pack.
            LiveUi.Press(LiveUi.ButtonWith(page, "Add pack..."));
            FormWindow add = await OpenForm("Add a disk pack");
            Assert.That(LiveUi.ButtonWith(add, "Cancel"), Is.Not.Null);
            Named<RadioButton>(add, "PackFromFolder").IsChecked = true;
            Named<TextBox>(add, "PackPath").Text = folder;
            Named<TextBox>(add, "PackName").Text = "fold";
            await add.PressMainAsync();
            Assert.That(add.Problem, Is.Empty, "the folder pack was refused");
            await LiveUi.WaitUntil(() => PackRowWith(grid, "FOLD") != null, Slow, "the grid to list FOLD", () => LiveUi.TextOf(grid));
            Assert.That(PackRowWith(grid, "FOLD"), Does.Contain("A folder on the server computer").And.Contain(folder));
            Assert.That(PackFiles(oracle, "FOLD"), Does.Contain("PACKFILE"), "the COSMOS file server lists the folder pack's file");

            // Add a disk image pack.
            LiveUi.Press(LiveUi.ButtonWith(page, "Add pack..."));
            add = await OpenForm("Add a disk pack");
            Named<RadioButton>(add, "PackFromImage").IsChecked = true;
            Named<TextBox>(add, "PackPath").Text = image;
            Named<TextBox>(add, "PackName").Text = "img-one";
            await add.PressMainAsync();
            Assert.That(add.Problem, Is.Empty, "the image pack was refused");
            await LiveUi.WaitUntil(() => PackRowWith(grid, "IMG-ONE") != null, Slow, "the grid to list IMG-ONE", () => LiveUi.TextOf(grid));
            Assert.That(PackRowWith(grid, "IMG-ONE"), Does.Contain("A disk image on the server computer"));
            Assert.That(PackFiles(oracle, "IMG-ONE"), Does.Not.StartWith("refused"), "the COSMOS file server serves the image pack");

            // Edit: rename FOLD; the file server knows it only by the new name.
            SelectPack(page, "FOLD");
            LiveUi.Press(LiveUi.ButtonWith(page, "Edit..."));
            FormWindow edit = await OpenForm("Change the pack FOLD");
            Named<TextBox>(edit, "PackName").Text = "fold-two";
            await edit.PressMainAsync();
            Assert.That(edit.Problem, Is.Empty, "the change was refused");
            await LiveUi.WaitUntil(() => PackRowWith(grid, "FOLD-TWO") != null, Slow, "the grid to list FOLD-TWO", () => LiveUi.TextOf(grid));
            Assert.That(PackFiles(oracle, "FOLD-TWO"), Does.Contain("PACKFILE"));
            Assert.That(PackFiles(oracle, "FOLD"), Does.StartWith("refused"), "the old name is gone");

            // Remove both.
            string[] names = { "FOLD-TWO", "IMG-ONE" };
            for (int i = 0; i < names.Length; i++)
            {
                SelectPack(page, names[i]);
                LiveUi.Press(LiveUi.ButtonWith(page, "Remove..."));
                DialogWindow ask = await OpenQuestion("Remove the pack " + names[i] + "?");
                Assert.That(ask.Press("Remove"), Is.True);
                string name = names[i];
                await LiveUi.WaitUntil(() => PackRowWith(grid, name) == null, Slow, "the grid to drop " + name, () => LiveUi.TextOf(grid));
                Assert.That(PackFiles(oracle, name), Does.StartWith("refused"), "the file server no longer offers " + name);
            }

            LiveUi.Picture(window, "storage-disk-packs");
        }
        finally
        {
            LiveServerWindowTests.Close(window, shell);
        }
    }

    // The files of one pack as user:name, or "refused: ..." when the file server does not offer it.
    private static string PackFiles(ManagementConnection oracle, string pack)
    {
        ApiResponse<List<NdfsFileDto>>? files = oracle.Api.ListCosmosPackFilesAsync(pack).GetAwaiter().GetResult();
        if (files is not { Success: true, Data: not null })
        {
            return "refused: " + files?.Error?.Message;
        }

        StringBuilder text = new StringBuilder();
        for (int i = 0; i < files.Data.Count; i++)
        {
            text.Append(files.Data[i].User).Append(':').Append(files.Data[i].Name).Append(' ');
        }

        return text.ToString();
    }

    private static string? PackRowWith(DataGrid grid, string name)
    {
        Dispatcher.UIThread.RunJobs();
        List<DataGridRow> rows = LiveUi.All<DataGridRow>(grid);
        for (int i = 0; i < rows.Count; i++)
        {
            if (rows[i].IsEffectivelyVisible && rows[i].DataContext is PackRow row && row.Name == name)
            {
                return LiveUi.TextOf(rows[i]).Replace('\n', '|');
            }
        }

        return null;
    }

    private static void SelectPack(CosmosPacksView page, string name)
    {
        CosmosPacksViewModel model = (CosmosPacksViewModel)page.DataContext!;
        for (int i = 0; i < model.Packs.Count; i++)
        {
            if (model.Packs[i].Name == name)
            {
                LiveUi.All<DataGrid>(page)[0].SelectedItem = model.Packs[i];
                Dispatcher.UIThread.RunJobs();
                return;
            }
        }

        Assert.Fail("no pack " + name);
    }

    private static void WriteVolume(string folder, string name)
    {
        Directory.CreateDirectory(Path.Combine(folder, "SYSTEM"));
        File.WriteAllText(Path.Combine(folder, name), name.ToLowerInvariant());
        File.WriteAllText(Path.Combine(folder, "SYSTEM", name), name.ToLowerInvariant());
    }

    private static string Json(string text)
    {
        return "\"" + text.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";
    }

    // Reads a file at the top of the Econet disc WORK through the real Econet server; null when it cannot be read.
    private string? EconetRead(string file)
    {
        try
        {
            using AunFileServerClient client = new AunFileServerClient("127.0.0.1", _server.Ports.Econet, 1, 1, FreeUdpPort());
            client.Login(LiveServer.AdminUser, LiveServer.AdminPassword);
            return Encoding.ASCII.GetString(client.ReadFile(":WORK.$." + file));
        }
        catch (Exception e) when (e is IOException || e is SocketException || e is InvalidOperationException || e is TimeoutException)
        {
            TestContext.Out.WriteLine("Econet read of " + file + ": " + e.Message);
            return null;
        }
    }

    private static int FreeUdpPort()
    {
        using UdpClient udp = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0));
        return ((IPEndPoint)udp.Client.LocalEndPoint!).Port;
    }

    private static string CosmosFiles(ManagementConnection oracle)
    {
        ApiResponse<List<NdfsFileDto>>? files = oracle.Api.ListCosmosPackFilesAsync("PACK-ONE").GetAwaiter().GetResult();
        if (files is not { Success: true, Data: not null })
        {
            return "refused: " + files?.Error?.Message;
        }

        StringBuilder text = new StringBuilder();
        for (int i = 0; i < files.Data.Count; i++)
        {
            text.Append(files.Data[i].User).Append(':').Append(files.Data[i].Name).Append(' ');
        }

        return text.ToString();
    }

    private static bool CosmosHas(ManagementConnection oracle, string file)
    {
        return CosmosFiles(oracle).Contains(":" + file, StringComparison.OrdinalIgnoreCase);
    }

    private static async Task<MountDto?> Volume(ManagementConnection oracle, string id)
    {
        ApiResponse<List<MountDto>>? all = await oracle.Api.GetMountsAsync();
        Assert.That(all is { Success: true, Data: not null }, Is.True, "the server did not list its volumes");
        for (int i = 0; i < all!.Data!.Count; i++)
        {
            if (all.Data[i].VolumeId == id)
            {
                return all.Data[i];
            }
        }

        return null;
    }

    // The text of the drawn row whose first cell is the name, cells joined by a bar; null when there is none.
    private static string? RowWith(DataGrid grid, string name)
    {
        Dispatcher.UIThread.RunJobs();
        List<DataGridRow> rows = LiveUi.All<DataGridRow>(grid);
        for (int i = 0; i < rows.Count; i++)
        {
            if (rows[i].IsEffectivelyVisible && rows[i].DataContext is MountRow row && row.Name == name)
            {
                return LiveUi.TextOf(rows[i]).Replace('\n', '|');
            }
        }

        return null;
    }

    // Picks a row, as a click on it does.
    private static void SelectRow(MountsView page, string name)
    {
        MountsViewModel model = (MountsViewModel)page.DataContext!;
        for (int i = 0; i < model.Mounts.Count; i++)
        {
            if (model.Mounts[i].Name == name)
            {
                LiveUi.All<DataGrid>(page)[0].SelectedItem = model.Mounts[i];
                Dispatcher.UIThread.RunJobs();
                return;
            }
        }

        Assert.Fail("no row " + name);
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
