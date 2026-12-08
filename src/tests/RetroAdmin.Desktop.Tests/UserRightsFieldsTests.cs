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

        page.SelectedUser = new UserInfo { UserId = "1", Username = "ALICE", XmsgConsole = "allow", X25Call = "refuse" };
        Assert.That(page.EditXmsgConsole, Is.EqualTo("allow"));
        Assert.That(page.EditX25Call, Is.EqualTo("refuse"));
        Assert.That(page.EditXmsgFileServer, Is.EqualTo("groups"));

        page.SelectedUser = null;
        Assert.That(page.EditXmsgConsole, Is.EqualTo("groups"));
        Assert.That(page.EditX25Call, Is.EqualTo("groups"));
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
