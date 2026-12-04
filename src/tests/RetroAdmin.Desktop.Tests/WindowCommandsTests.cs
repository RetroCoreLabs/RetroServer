//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs
// RetroFS -- Accessing yesterday's data with today's standards
//

using System.Text.Json;
using Avalonia.Controls;
using Avalonia.Headless.NUnit;
using Avalonia.VisualTree;
using Avalonia.Threading;
using ModelContextProtocol.Protocol;
using RetroAdmin.Desktop.Services.Mcp;
using RetroAdmin.Desktop.Services.ServerControl;
using RetroAdmin.Desktop.Services.Ui;
using RetroAdmin.Desktop.ViewModels;
using RetroAdmin.Desktop.Views;
using RetroFrame.Avalonia.Controls;

namespace RetroAdmin.Desktop.Tests;

/// <summary>
/// The window's named commands (UI style guide: every action a named command the MCP server can call): an MCP client
/// opens and closes pages and moves the side panel exactly as the menu does, and is refused what a person is refused.
/// </summary>
[TestFixture]
public class WindowCommandsTests
{
    /// <summary>
    /// Every command is an MCP tool; opening, closing, the side panel and the refusals work through MCP.
    /// </summary>
    [AvaloniaTest]
    public async Task Mcp_DrivesTheWindow()
    {
        await using ManagementConnection connection = new ManagementConnection(new ServerConnectionSettings
        {
            Mode = ServerConnectionMode.Remote,
            Address = "https://localhost:5098",
            AllowUntrustedCertificate = true,
        });
        MainWindowViewModel shell = new MainWindowViewModel(connection);
        MainWindow window = new MainWindow { DataContext = shell };
        window.Show();
        UiCommands.Current = shell.Commands;
        try
        {
            AdminToolCatalog catalog = new AdminToolCatalog(() => connection, "http://test/mcp");
            List<Tool> tools = catalog.ToolsNow();
            for (int i = 0; i < shell.Commands.All.Count; i++)
            {
                string tool = UiCommands.ToolName(shell.Commands.All[i].Name);
                Assert.That(tools.Exists(t => t.Name == tool), Is.True, $"{tool} is an MCP tool");
            }

            CallToolResult opened = await Call(catalog, "ui_page_open", "Users");
            Assert.That(opened.IsError, Is.Not.True);
            Assert.That(shell.CurrentPage, Is.EqualTo("Users"), "MCP opened the page");
            PageTabs tabs = window.FindControl<PageTabs>("Tabs")!;
            Assert.That(tabs.Count, Is.EqualTo(2));

            CallToolResult closed = await Call(catalog, "ui_tab_close", null);
            Assert.That(closed.IsError, Is.Not.True);
            Assert.That(tabs.Count, Is.EqualTo(1), "MCP closed the tab on screen");

            CallToolResult overview = await Call(catalog, "ui_page_close", MainWindowViewModel.OverviewKey);
            Assert.That(overview.IsError, Is.True, "Overview cannot be closed, by MCP either");

            CallToolResult off = await Call(catalog, "ui_page_open", "TnfsSettings");
            Assert.That(off.IsError, Is.True, "A switched-off module's page cannot be opened");

            AppFrame frame = window.FindControl<AppFrame>("Frame")!;
            SidePanelState before = frame.SidePanelState;
            await Call(catalog, "ui_sidepanel_cycle", null);
            Dispatcher.UIThread.RunJobs();
            Assert.That(frame.SidePanelState, Is.Not.EqualTo(before), "MCP moved the side panel");
        }
        finally
        {
            UiCommands.Current = null;
            window.Close();
        }
    }

    /// <summary>
    /// The gear opens RetroAdmin's own settings (Ronny, 2026-12-02), not the server's start-up file.
    /// </summary>
    [AvaloniaTest]
    public async Task Gear_OpensRetroAdminSettings()
    {
        await using ManagementConnection connection = new ManagementConnection(new ServerConnectionSettings
        {
            Mode = ServerConnectionMode.Remote,
            Address = "https://localhost:5098",
            AllowUntrustedCertificate = true,
        });
        MainWindowViewModel shell = new MainWindowViewModel(connection);
        MainWindow window = new MainWindow { DataContext = shell };
        window.Show();
        try
        {
            shell.OpenSettingsCommand.Execute(null);
            Assert.That(shell.CurrentView, Is.InstanceOf<AdminSettingsViewModel>());

            // The shared settings page: About is the last section and says which build this is.
            Dispatcher.UIThread.RunJobs();
            SettingsTab? tab = window.FindDescendantOfType<SettingsTab>();
            Assert.That(tab, Is.Not.Null);
            Assert.That(tab!.Sections.Count, Is.EqualTo(3), "Connection, Window and Storage");
            Assert.That(tab.Sections[2].Title, Is.EqualTo("Storage"));
            Assert.That(tab.Sections[2].Content, Is.InstanceOf<RetroFrame.Avalonia.Controls.StorageSettings>(), "The shared Storage page");
            tab.SelectedSection = SettingsTab.AboutTitle;
            Dispatcher.UIThread.RunJobs();
            Assert.That(tab.About, Does.Contain(RetroServer.Service.BuildIdentity.Version));
            tab.SelectedSection = "Connection";
            Dispatcher.UIThread.RunJobs();
            List<Avalonia.Visual> all = new List<Avalonia.Visual>(tab.GetVisualDescendants());
            bool shown = false;
            for (int i = 0; i < all.Count; i++)
                shown |= all[i] is SelectableTextBlock text && text.Text == connection.Lifecycle.Description;
            Assert.That(shown, Is.True, "The section's bindings work");
        }
        finally
        {
            window.Close();
        }
    }
    private static Task<CallToolResult> Call(AdminToolCatalog catalog, string tool, string? key)
    {
        Dictionary<string, JsonElement>? arguments = null;
        if (key != null)
            arguments = new Dictionary<string, JsonElement> { ["key"] = JsonSerializer.SerializeToElement(key) };
        return catalog.CallAsync(tool, arguments, CancellationToken.None);
    }
}
