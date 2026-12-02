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
/// The TNFS and Econet monitors' time range drop-down shows the chosen range, and picking one reaches the page. It
/// held fixed entries that never matched the chosen text, so it showed nothing and a pick did nothing.
/// </summary>
[TestFixture]
public class MonitorTimeRangeTests
{
    /// <summary>
    /// The drop-down starts on the page's range; picking another changes the page's range.
    /// </summary>
    [AvaloniaTest]
    public async Task TimeRange_ShowsAndPicks()
    {
        await using ManagementConnection connection = new ManagementConnection(new ServerConnectionSettings
        {
            Mode = ServerConnectionMode.Remote,
            Address = "https://localhost:5098",
            AllowUntrustedCertificate = true,
        });
        TnfsMonitorViewModel tnfs = new TnfsMonitorViewModel(connection);
        Window window = new Window { Content = new TnfsMonitorView { DataContext = tnfs } };
        window.Show();
        try
        {
            Dispatcher.UIThread.RunJobs();
            ComboBox? box = null;
            using (IEnumerator<Avalonia.Visual> e = window.GetVisualDescendants().GetEnumerator())
            {
                while (e.MoveNext() && box == null)
                    box = e.Current as ComboBox;
            }

            Assert.That(box, Is.Not.Null);
            Assert.That(box!.SelectedItem, Is.EqualTo("Last 12 Hours"), "The drop-down shows the page's range");
            box.SelectedIndex = 1;
            Dispatcher.UIThread.RunJobs();
            Assert.That(tnfs.SelectedTimeRange, Is.EqualTo("Last 1 Week"), "Picking a range reaches the page");
        }
        finally
        {
            window.Close();
        }
    }
}
