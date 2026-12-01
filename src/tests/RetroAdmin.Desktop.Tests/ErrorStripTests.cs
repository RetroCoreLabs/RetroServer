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

namespace RetroAdmin.Desktop.Tests;

/// <summary>
/// Errors reach the screen: a red strip at the top of the page shows them, and the bottom row shows only normal
/// news (UI style guide section 7). Before this, errors went to a status text nothing on screen showed.
/// </summary>
[TestFixture]
public class ErrorStripTests
{
    /// <summary>
    /// An error raised by a page shows in the strip, stays out of the bottom row, and goes when dismissed.
    /// </summary>
    [AvaloniaTest]
    public async Task Error_ShowsInTheStrip_UntilDismissed()
    {
        await using ManagementConnection connection = Offline();
        MainWindowViewModel shell = new MainWindowViewModel(connection);
        MainWindow window = new MainWindow { DataContext = shell };
        window.Show();
        try
        {
            Border strip = Find<Border>(window, "ErrorStrip");
            TextBlock status = Find<TextBlock>(window, "StatusText");
            Assert.That(strip.IsVisible, Is.False, "No error yet, so no strip");

            connection.RaiseError("Could not save the users.");
            connection.RaiseStatus("Signed in as ADMIN.");
            Dispatcher.UIThread.RunJobs();

            Assert.That(strip.IsVisible, Is.True);
            Assert.That(shell.PageError, Is.EqualTo("Could not save the users."));
            Assert.That(status.Text, Is.EqualTo("Signed in as ADMIN."), "The bottom row shows normal news only");

            shell.DismissErrorCommand.Execute(null);
            Dispatcher.UIThread.RunJobs();
            Assert.That(strip.IsVisible, Is.False);
        }
        finally
        {
            window.Close();
        }
    }

    /// <summary>
    /// An error belongs to the page it happened on: moving to another page clears it.
    /// </summary>
    [AvaloniaTest]
    public async Task Error_IsClearedByMovingToAnotherPage()
    {
        await using ManagementConnection connection = Offline();
        MainWindowViewModel shell = new MainWindowViewModel(connection);
        connection.RaiseError("Could not read the firewall settings from the server.");
        Dispatcher.UIThread.RunJobs();
        Assert.That(shell.HasPageError, Is.True);

        shell.NavigateCommand.Execute("Logs");
        Assert.That(shell.HasPageError, Is.False);
    }

    private static T Find<T>(Window window, string name)
        where T : Control
    {
        T? found = window.GetVisualDescendants() is { } all ? FindIn<T>(all, name) : null;
        Assert.That(found, Is.Not.Null, name + " is not in the main window");
        return found!;
    }

    private static T? FindIn<T>(IEnumerable<Avalonia.Visual> all, string name)
        where T : Control
    {
        using IEnumerator<Avalonia.Visual> e = all.GetEnumerator();
        while (e.MoveNext())
        {
            if (e.Current is T control && control.Name == name)
                return control;
        }

        return null;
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
