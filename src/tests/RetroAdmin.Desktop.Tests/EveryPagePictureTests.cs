//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs
// RetroFS -- Accessing yesterday's data with today's standards
//

using Avalonia.Headless;
using Avalonia.Headless.NUnit;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using RetroAdmin.Desktop.Services.ServerControl;
using RetroAdmin.Desktop.ViewModels;
using RetroAdmin.Desktop.Views;
using RetroFrame.Avalonia.Themes;

namespace RetroAdmin.Desktop.Tests;

/// <summary>
/// Opens every page of RetroAdmin in the whole main window and saves a picture of each in Light and Retro Dark, for a
/// person to look at (folder all-pages beside the test output).
/// </summary>
/// <remarks>
/// Ronny, 2026-12-02: "everything in RetroAdmin still looks bad" - until then only a handful of pages had pictures.
/// No server answers here, so pages show their empty and offline state; the layout, text sizes and colours are what
/// is being looked at.
/// </remarks>
[TestFixture]
public class EveryPagePictureTests
{
    private static readonly string[] Pages =
    {
        "Overview", "Telemetry", "Logs", "TNFS", "Econet", "XmsgHub", "XmsgNode", "DriveWire",
        "StorageFolders", "FileRights", "CosmosPacks", "Mounts", "Volumes", "Users", "Firewall", "Security",
        "Startup", "Modules", "TnfsSettings", "EconetSettings", "DialUp", "DriveWireMonitor", "XmsgNodeMonitor", "DialUpMonitor", "CosmosFileServer", "AdminSettings",
    };

    /// <summary>
    /// Every page draws in the main window in both themes; a picture of each is saved.
    /// </summary>
    [AvaloniaTest]
    public async Task EveryPage_Picture()
    {
        string before = ThemeManager.Instance.SavedChoice;
        await using ManagementConnection connection = new ManagementConnection(new ServerConnectionSettings
        {
            Mode = ServerConnectionMode.Remote,
            Address = "https://localhost:5098",
            AllowUntrustedCertificate = true,
        });
        MainWindowViewModel shell = new MainWindowViewModel(connection);
        MainWindow window = new MainWindow { DataContext = shell, Width = 1400, Height = 900 };

        // Every module but one on, so the side panel and Overview show rows, states and an off card.
        shell.OnModulesSaved(new[] { ModulesViewModel.Tnfs, ModulesViewModel.Econet, ModulesViewModel.XmsgHub, ModulesViewModel.XmsgNode, ModulesViewModel.CosmosFileServer, ModulesViewModel.DialUp });
        for (int i = 0; i < shell.Overview.Cards.Count; i++)
            shell.Overview.Cards[i].Module.Read(shell.Overview.Cards[i].Module.Key != ModulesViewModel.DriveWire);
        shell.TnfsCard.Mark(new List<RetroIO.Management.Contracts.TelemetrySourceDto> { new() { Name = "RetroIO.Tnfs" } }, new List<RetroIO.Management.Contracts.MetricDto> { new() { Name = "retroio.tnfs.requests", Value = 1234 } }, new List<RetroIO.Management.Contracts.ProtocolServerStateDto> { new() { Name = "tnfs", Enabled = true, Running = true } });
        window.Show();
        string folder = Path.Combine(TestContext.CurrentContext.WorkDirectory, "all-pages");
        Directory.CreateDirectory(folder);
        try
        {
            string[] themes = { "Light", "RetroDark" };
            for (int t = 0; t < themes.Length; t++)
            {
                ThemeManager.Instance.Apply(themes[t], persist: false);
                for (int i = 0; i < Pages.Length; i++)
                {
                    shell.NavigateCommand.Execute(Pages[i]);
                    Dispatcher.UIThread.RunJobs();
                    // Released once saved: each picture holds native memory, and one per page per theme (22 themes) ran out.
                    using WriteableBitmap? frame = window.CaptureRenderedFrame();
                    Assert.That(frame, Is.Not.Null, Pages[i] + ": nothing was drawn");
                    frame!.Save(Path.Combine(folder, (i + 1).ToString("00") + "-" + Pages[i] + "-" + themes[t] + ".png"), global::Avalonia.Media.Imaging.PngBitmapEncoderOptions.Default);
                }
            }
        }
        finally
        {
            window.Close();
            ThemeManager.Instance.Initialize(Avalonia.Application.Current!, before, null);
        }
    }
}
