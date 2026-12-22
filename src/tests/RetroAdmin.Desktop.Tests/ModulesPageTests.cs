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
using RetroAdmin.Desktop.ViewModels;
using RetroAdmin.Desktop.Views;
using RetroFrame.Avalonia.Controls;

namespace RetroAdmin.Desktop.Tests;

/// <summary>
/// The Modules page and the side panel by module (Ronny, 2026-12-02): Cancel puts the switches back, a module that is
/// off has no side panel entries, and switching it off closes its tabs.
/// </summary>
[TestFixture]
public class ModulesPageTests
{
    /// <summary>
    /// A flipped switch is marked changed; Cancel puts it back as the server has it.
    /// </summary>
    [Test]
    public async Task Cancel_PutsTheSwitchesBack()
    {
        await using ManagementConnection connection = Offline();
        ModulesViewModel modules = new ModulesViewModel(connection);
        ModuleRow tnfs = modules.Modules[0];
        tnfs.Read(false);
        tnfs.Enabled = true;
        Assert.That(tnfs.IsChanged, Is.True);
        modules.CancelCommand.Execute(null);
        Assert.That(tnfs.Enabled, Is.False);
        Assert.That(tnfs.IsChanged, Is.False);

        Assert.That(Row(modules, ModulesViewModel.DialUp).CanChange, Is.True, "Dial-up has its management calls (RetroIO d9cfaf8), so its switch can change");
        Assert.That(Row(modules, ModulesViewModel.X25Switch).CanChange, Is.True, "the X.25 switch has its management calls (api/v1/x25switch), so its switch can change");
    }

    private static ModuleRow Row(ModulesViewModel modules, string key)
    {
        for (int i = 0; i < modules.Modules.Count; i++)
        {
            if (modules.Modules[i].Key == key)
            {
                return modules.Modules[i];
            }
        }

        Assert.Fail("no module " + key);
        return null!;
    }

    /// <summary>
    /// Only modules that are on show entries; switching one off closes its open tabs and keeps the server pages.
    /// </summary>
    [AvaloniaTest]
    public async Task ModuleOff_HidesEntriesAndClosesTabs()
    {
        await using ManagementConnection connection = Offline();
        MainWindowViewModel shell = new MainWindowViewModel(connection);
        MainWindow window = new MainWindow { DataContext = shell };
        window.Show();
        try
        {
            shell.OnModulesSaved(new[] { ModulesViewModel.Tnfs });
            Dispatcher.UIThread.RunJobs();
            Assert.That(IsShown(window, "Module.TNFS"), Is.True, "TNFS is on: its entries show");
            Assert.That(IsShown(window, "Module.Econet"), Is.False, "Econet is off: no entries");
            Assert.That(IsShown(window, "Users"), Is.True, "Server pages always show");

            PageTabs tabs = window.FindControl<PageTabs>("Tabs")!;
            shell.NavigateCommand.Execute("TnfsSettings");
            shell.NavigateCommand.Execute("Users");
            Assert.That(tabs.Count, Is.EqualTo(3));

            shell.OnModulesSaved(new string[0]);
            Dispatcher.UIThread.RunJobs();
            Assert.That(IsShown(window, "Module.TNFS"), Is.False, "TNFS switched off: its entries go");
            Assert.That(tabs.Count, Is.EqualTo(2), "TNFS switched off: its tab closes, Overview and Users stay");
        }
        finally
        {
            window.Close();
        }
    }

    /// <summary>
    /// Closing a monitor's tab stops the page asking the server; without it a closed tab polled for ever.
    /// </summary>
    [AvaloniaTest]
    public async Task ClosingAMonitorTab_StopsItsPolling()
    {
        await using ManagementConnection connection = Offline();
        MainWindowViewModel shell = new MainWindowViewModel(connection);
        MainWindow window = new MainWindow { DataContext = shell };
        window.Show();
        try
        {
            shell.NavigateCommand.Execute("DriveWireMonitor");
            TelemetryViewModel monitor = (TelemetryViewModel)shell.CurrentView!;
            Assert.That(monitor.FixedSource, Is.EqualTo("RetroIO.DriveWire"));
            Assert.That(monitor.IsStopped, Is.False);
            shell.NavigateCommand.Execute("Users");
            Dispatcher.UIThread.RunJobs();
            shell.NavigateCommand.Execute("DriveWireMonitor");
            Dispatcher.UIThread.RunJobs();
            Assert.That(monitor.IsStopped, Is.False, "Picking another tab and back must not stop the page");

            window.FindControl<PageTabs>("Tabs")!.Close("Module.DriveWire");
            Assert.That(monitor.IsStopped, Is.True, "A closed monitor tab must stop asking the server");
        }
        finally
        {
            window.Close();
        }
    }

    /// <summary>
    /// The COSMOS file server page and the XMSG node page edit one copy of the node's settings, also after the node
    /// tab was closed and opened again; two copies would save each other's old values.
    /// </summary>
    [AvaloniaTest]
    public async Task CosmosPage_SharesTheNodeSettings()
    {
        await using ManagementConnection connection = Offline();
        MainWindowViewModel shell = new MainWindowViewModel(connection);
        MainWindow window = new MainWindow { DataContext = shell };
        window.Show();
        try
        {
            shell.NavigateCommand.Execute("CosmosFileServer");
            CosmosFileServerPage cosmos = (CosmosFileServerPage)shell.CurrentView!;
            shell.NavigateCommand.Execute("XmsgNode");
            Assert.That(shell.CurrentView, Is.SameAs(cosmos.Node));

            window.FindControl<PageTabs>("Tabs")!.Close("Module.XmsgNode");
            shell.NavigateCommand.Execute("XmsgNode");
            Assert.That(shell.CurrentView, Is.SameAs(cosmos.Node), "Reopening the node tab must not make a second copy");
        }
        finally
        {
            window.Close();
        }
    }

    private static ManagementConnection Offline() => new ManagementConnection(new ServerConnectionSettings
    {
        Mode = ServerConnectionMode.Remote,
        Address = "https://localhost:5098",
        AllowUntrustedCertificate = true,
    });

    // True when the entry with that key is visible, with every panel around it visible too.
    private static bool IsShown(Window window, string key)
    {
        using (IEnumerator<Avalonia.Visual> e = window.GetVisualDescendants().GetEnumerator())
        {
            while (e.MoveNext())
            {
                if (e.Current is SideNavItem item && item.Key == key)
                    return item.IsEffectivelyVisible;
            }
        }

        return false;
    }
}
