//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs
// RetroFS -- Accessing yesterday's data with today's standards
//

using Avalonia.Headless.NUnit;
using Avalonia.Threading;
using RetroAdmin.Desktop.Services;
using RetroAdmin.Desktop.Services.ServerControl;
using RetroAdmin.Desktop.ViewModels;

namespace RetroAdmin.Desktop.Tests;

/// <summary>
/// Deleting a user, a group or a firewall rule always asks first (UI style guide section 7). Before this, one
/// click deleted it.
/// </summary>
[TestFixture]
public class DeleteConfirmTests
{
    /// <summary>
    /// Delete on a row that is not asking sends nothing to the server; only one row asks at a time; Keep stops
    /// the question.
    /// </summary>
    [AvaloniaTest]
    public async Task UserDelete_AsksFirst()
    {
        await using ManagementConnection connection = Offline();
        UsersViewModel page = new UsersViewModel(connection);
        UserInfo bob = new UserInfo { UserId = "u1", Username = "BOB" };
        UserInfo alice = new UserInfo { UserId = "u2", Username = "ALICE" };
        page.Users.Add(bob);
        page.Users.Add(alice);
        int errors = 0;
        connection.ErrorRaised += _ => errors++;

        // Not asked: nothing reaches the server, so the offline connection reports no failure.
        await page.DeleteUserCommand.ExecuteAsync(bob);
        Dispatcher.UIThread.RunJobs();
        Assert.That(errors, Is.Zero, "A delete that was never confirmed must not be sent");

        page.AskDeleteUserCommand.Execute(bob);
        Assert.That(bob.IsConfirmingDelete, Is.True);
        page.AskDeleteUserCommand.Execute(alice);
        Assert.That(bob.IsConfirmingDelete, Is.False, "Only one row asks at a time");
        Assert.That(alice.IsConfirmingDelete, Is.True);

        page.KeepRowCommand.Execute(alice);
        Assert.That(alice.IsConfirmingDelete, Is.False);
    }

    /// <summary>
    /// A confirmed delete is sent: against a server that is not there, that shows as an error in the strip.
    /// </summary>
    [AvaloniaTest]
    public async Task FirewallDelete_SendsOnlyWhenConfirmed()
    {
        await using ManagementConnection connection = Offline();
        FirewallViewModel page = new FirewallViewModel(connection);
        Dispatcher.UIThread.RunJobs();
        FirewallRuleInfo rule = new FirewallRuleInfo { RuleId = "r1", Name = "lab" };
        page.Rules.Add(rule);
        int errors = 0;
        connection.ErrorRaised += _ => errors++;

        await page.DeleteRuleCommand.ExecuteAsync(rule);
        Assert.That(errors, Is.Zero, "Not confirmed, so not sent");

        page.AskDeleteRuleCommand.Execute(rule);
        await page.DeleteRuleCommand.ExecuteAsync(rule);
        Dispatcher.UIThread.RunJobs();
        Assert.That(errors, Is.GreaterThan(0), "Confirmed, so sent to the server, which is not there");
        Assert.That(rule.IsConfirmingDelete, Is.False);
    }

    private static ManagementConnection Offline()
    {
        // Nothing listens here, so every call that is sent fails.
        return new ManagementConnection(new ServerConnectionSettings
        {
            Mode = ServerConnectionMode.Remote,
            Address = "https://localhost:5098",
            AllowUntrustedCertificate = true,
        });
    }
}
