//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs
// RetroFS -- Accessing yesterday's data with today's standards
//

using Avalonia.Controls;
using Avalonia.Headless.NUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using RetroAdmin.Desktop.Services.ServerControl;
using RetroAdmin.Desktop.Services.Ui;
using RetroAdmin.Desktop.ViewModels;
using RetroAdmin.Desktop.Views;
using RetroFrame.Avalonia.Controls;
using RetroFrame.Avalonia.Themes;
using RetroIO.Management.Contracts;

namespace RetroAdmin.Desktop.Tests;

/// <summary>
/// The new layout (2026-12-02): one side panel row and one tab per module with its views inside, the module's state on
/// its row and Overview card, the server in the title row, and the coloured icons setting.
/// </summary>
[TestFixture]
public class ModulePageTests
{
    /// <summary>
    /// A module's monitor and settings share one tab, and the side panel marks the module's row for both.
    /// </summary>
    [AvaloniaTest]
    public async Task MonitorAndSettings_ShareOneTab()
    {
        await using ManagementConnection connection = Offline();
        using MainWindowViewModel shell = new MainWindowViewModel(connection);
        MainWindow window = new MainWindow { DataContext = shell };
        window.Show();
        try
        {
            shell.OnModulesSaved(new[] { ModulesViewModel.DriveWire });
            PageTabs tabs = window.FindControl<PageTabs>("Tabs")!;
            shell.NavigateCommand.Execute("Module.DriveWire");
            Assert.That(shell.CurrentPage, Is.EqualTo("DriveWireMonitor"), "The module's row opens its monitor first");
            shell.NavigateCommand.Execute("DriveWire");
            Dispatcher.UIThread.RunJobs();
            Assert.That(tabs.Count, Is.EqualTo(2), "Overview and one DriveWire tab");
            Assert.That(shell.CurrentPage, Is.EqualTo("DriveWire"));
            SideNavItem? row = Find<SideNavItem>(window, item => item.Key == "Module.DriveWire");
            Assert.That(row!.IsSelected, Is.True, "The module's row is marked for its settings too");
            TextBlock? heading = Find<TextBlock>(window, block => block.Text == "DriveWire" && block.Classes.Contains("heading") && block.IsEffectivelyVisible);
            Assert.That(heading, Is.Not.Null, "The page says which module it is");

            shell.NavigateCommand.Execute("Module.DriveWire");
            Assert.That(shell.CurrentPage, Is.EqualTo("DriveWire"), "The row goes back to the view last shown");
        }
        finally
        {
            window.Close();
        }
    }

    /// <summary>
    /// The module's row and its Overview card show off, on and "on but not running", with a live figure.
    /// </summary>
    [AvaloniaTest]
    public async Task ModuleState_ShowsOnRowAndCard()
    {
        await using ManagementConnection connection = Offline();
        using MainWindowViewModel shell = new MainWindowViewModel(connection);
        MainWindow window = new MainWindow { DataContext = shell };
        window.Show();
        try
        {
            OverviewCard card = shell.TnfsCard;
            card.Module.Read(false);
            Assert.That(card.Status, Is.EqualTo(ItemStatus.Off));
            Assert.That(card.IsOff, Is.True, "Off: the card offers Turn on");
            Assert.That(card.ShowMonitor, Is.False);
            card.Module.Read(true);
            Assert.That(card.Status, Is.EqualTo(ItemStatus.Warning), "On in the settings but not reporting");

            card.Mark(new List<TelemetrySourceDto> { new TelemetrySourceDto { Name = "RetroIO.Tnfs", Series = 4 } },
                new List<MetricDto> { new MetricDto { Name = "retroio.tnfs.requests", Value = 12 } },
                new List<ProtocolServerStateDto> { new ProtocolServerStateDto { Name = "tnfs", Enabled = true, Running = true } });
            shell.OnModulesSaved(new[] { ModulesViewModel.Tnfs });
            Dispatcher.UIThread.RunJobs();
            Assert.That(card.Figure, Is.EqualTo("12 requests"));
            Assert.That(shell.Overview.Summary, Is.EqualTo("1 of 8 modules running"));
            SideNavItem? row = Find<SideNavItem>(window, item => item.Key == "Module.TNFS");
            Assert.That(row!.Status, Is.EqualTo(ItemStatus.On), "The row's dot follows the card");
            Assert.That(Find<TextBlock>(window, block => block.Name == "ModulesRunning")!.Text, Is.EqualTo("1 of 8 modules running"));
        }
        finally
        {
            window.Close();
        }
    }

    /// <summary>
    /// The title row names the server; a click asks for another one, through the named command.
    /// </summary>
    [AvaloniaTest]
    public async Task ServerChip_AsksForAnotherServer()
    {
        await using ManagementConnection connection = Offline();
        using MainWindowViewModel shell = new MainWindowViewModel(connection);
        MainWindow window = new MainWindow { DataContext = shell };
        window.Show();
        try
        {
            Button? chip = Find<Button>(window, button => button.Name == "ServerChip");
            Assert.That(chip!.IsEffectivelyVisible, Is.True);
            Assert.That(shell.ServerName, Is.EqualTo(shell.ConnectionDescription));
            int asked = 0;
            shell.SwitchServerRequested += () => asked++;
            chip.Command!.Execute(chip.CommandParameter);
            Assert.That(asked, Is.EqualTo(1));
        }
        finally
        {
            window.Close();
        }
    }

    /// <summary>
    /// Switching server opens the sign-in window without asking any server first.
    /// </summary>
    [AvaloniaTest]
    public async Task SignIn_WhenSwitching_WaitsForConnect()
    {
        await using ManagementConnection connection = Offline();
        LoginViewModel login = new LoginViewModel(connection, true);
        Assert.That(login.IsBusy, Is.False, "It must not ask the old server");
        Assert.That(login.IsProblem, Is.False, "Nothing was looked for, so nothing is missing");
        Assert.That(login.StateHeadline, Is.EqualTo("Choose a server"));
    }

    /// <summary>
    /// The coloured icons command and the box in RetroAdmin Settings change the same setting.
    /// </summary>
    [AvaloniaTest]
    public async Task ColouredIcons_CommandAndBoxAgree()
    {
        bool before = ThemeManager.Instance.ColouredIcons;
        await using ManagementConnection connection = Offline();
        using MainWindowViewModel shell = new MainWindowViewModel(connection);
        MainWindow window = new MainWindow { DataContext = shell };
        window.Show();
        try
        {
            shell.NavigateCommand.Execute("AdminSettings");
            Dispatcher.UIThread.RunJobs();
            ColouredIconsCheckBox? box = Find<ColouredIconsCheckBox>(window, _ => true);
            Assert.That(box, Is.Not.Null);
            shell.Commands.Run("ui.icons.coloured", "off");
            Assert.That(box!.IsChecked, Is.False);
            shell.Commands.Run("ui.icons.coloured", "on");
            Assert.That(box.IsChecked, Is.True);
        }
        finally
        {
            ThemeManager.Instance.SetColouredIcons(before);
            window.Close();
        }
    }

    /// <summary>
    /// The tab style command and the Tab style choice in RetroAdmin Settings change the same setting, and the page tabs
    /// follow it.
    /// </summary>
    [AvaloniaTest]
    public async Task TabStyle_CommandAndChoiceAgree()
    {
        TabLook before = ThemeManager.Instance.TabLook;
        await using ManagementConnection connection = Offline();
        using MainWindowViewModel shell = new MainWindowViewModel(connection);
        MainWindow window = new MainWindow { DataContext = shell };
        window.Show();
        try
        {
            shell.NavigateCommand.Execute("AdminSettings");
            Dispatcher.UIThread.RunJobs();
            Button? card = Find<Button>(window, b => b.Name == "TabLookCard");
            PageTabs? tabs = Find<PageTabs>(window, _ => true);
            Assert.That(card, Is.Not.Null);
            Assert.That(tabs, Is.Not.Null);
            shell.Commands.Run("ui.tabs.style", "card");
            Dispatcher.UIThread.RunJobs();
            Assert.That(card!.Classes.Contains("chosen"), Is.True, "The choice shows the command's style");
            Assert.That(tabs!.Look, Is.EqualTo(TabLook.Card), "The tabs follow");
            shell.Commands.Run("ui.tabs.style", "twolines");
            Dispatcher.UIThread.RunJobs();
            Assert.That(card.Classes.Contains("chosen"), Is.False);
            Assert.That(tabs.Look, Is.EqualTo(TabLook.TwoLines));
        }
        finally
        {
            ThemeManager.Instance.SetTabLook(before);
            window.Close();
        }
    }

    private delegate bool Wanted<T>(T control);

    private static T? Find<T>(Window window, Wanted<T> wanted)
        where T : Control
    {
        using IEnumerator<Avalonia.Visual> e = window.GetVisualDescendants().GetEnumerator();
        while (e.MoveNext())
        {
            if (e.Current is T control && wanted(control))
                return control;
        }

        return null;
    }

    private static ManagementConnection Offline() => new ManagementConnection(new ServerConnectionSettings
    {
        Mode = ServerConnectionMode.Remote,
        Address = "https://localhost:5098",
        AllowUntrustedCertificate = true,
    });
}
