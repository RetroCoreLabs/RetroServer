//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs
// RetroIO - Accessing yesterday's data with today's standards
//

using Avalonia.Headless.NUnit;
using RetroAdmin.Desktop.Services;
using RetroAdmin.Desktop.Services.ServerControl;
using RetroAdmin.Desktop.ViewModels;

namespace RetroAdmin.Desktop.Tests;

/// <summary>
/// The four rights on the Users page (Ronny, 2026-12-08): each shows the user's own setting, and an empty form
/// starts at groups (off until a group grants it).
/// </summary>
[TestFixture]
public class UserRightsFieldsTests
{
    /// <summary>
    /// Picking a user fills the four boxes from that user; no user puts them back to groups.
    /// </summary>
    [AvaloniaTest]
    public async Task PickingAUser_ShowsTheirOwnRightSettings()
    {
        await using ManagementConnection connection = Offline();
        UsersViewModel page = new UsersViewModel(connection);

        page.SelectedUser = new UserInfo { UserId = "1", Username = "ALICE", XmsgConsole = "allow", X25Call = "refuse", EthernetHub = "allow" };
        Assert.That(page.EditXmsgConsole, Is.EqualTo("allow"));
        Assert.That(page.EditX25Call, Is.EqualTo("refuse"));
        Assert.That(page.EditEthernetHub, Is.EqualTo("allow"), "the Ethernet hub right is its own (C6)");
        Assert.That(page.EditXmsgFileServer, Is.EqualTo("groups"));

        page.SelectedUser = null;
        Assert.That(page.EditXmsgConsole, Is.EqualTo("groups"));
        Assert.That(page.EditX25Call, Is.EqualTo("groups"));
        Assert.That(page.EditEthernetHub, Is.EqualTo("groups"));
    }

    /// <summary>
    /// A group that grants the console right shows a ticked box in its row of the Groups table, and only that one.
    /// </summary>
    [AvaloniaTest]
    public async Task AGroupsGrants_ShowAsTicksInItsRow()
    {
        await using ManagementConnection connection = Offline();
        UsersViewModel page = new UsersViewModel(connection);
        page.Groups.Add(new GroupInfo { GroupId = "g1", GroupName = "ND", GrantsXmsgConsole = true });
        page.Sections.Select("groups");
        Avalonia.Controls.Window window = new Avalonia.Controls.Window
        {
            Width = 1400,
            Height = 2000,
            Content = new RetroAdmin.Desktop.Views.UsersView { DataContext = page },
        };
        window.Show();
        try
        {
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            int ticked = 0;
            int unticked = 0;
            using (IEnumerator<Avalonia.Visual> e = Avalonia.VisualTree.VisualExtensions.GetVisualDescendants(window).GetEnumerator())
            {
                while (e.MoveNext())
                {
                    if (e.Current is Avalonia.Controls.CheckBox box && box.DataContext is GroupInfo)
                    {
                        if (box.IsChecked == true)
                            ticked++;
                        else
                            unticked++;
                    }
                }
            }

            Assert.That(ticked, Is.EqualTo(1), "The console grant");
            Assert.That(unticked, Is.EqualTo(4), "File server, sync, X.25 and the Ethernet hub are not granted");
        }
        finally
        {
            window.Close();
        }
    }

    /// <summary>
    /// The choices are the three words the server takes, groups first.
    /// </summary>
    [Test]
    public void TheChoices_AreTheServersThreeWords()
    {
        Assert.That(UsersViewModel.RightChoices, Is.EqualTo(new[] { "groups", "allow", "refuse" }));
    }

    private static ManagementConnection Offline()
    {
        // Nothing listens here, so nothing is read from or sent to a server.
        return new ManagementConnection(new ServerConnectionSettings
        {
            Mode = ServerConnectionMode.Remote,
            Address = "https://localhost:5098",
            AllowUntrustedCertificate = true,
        });
    }
}
