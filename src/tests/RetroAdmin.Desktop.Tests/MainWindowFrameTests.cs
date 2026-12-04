//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs
// RetroFS -- Accessing yesterday's data with today's standards
//

using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.NUnit;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Avalonia.VisualTree;
using RetroAdmin.Desktop.Services.ServerControl;
using RetroAdmin.Desktop.ViewModels;
using RetroAdmin.Desktop.Views;
using RetroFrame.Avalonia.Controls;
using RetroFrame.Avalonia.Themes;

namespace RetroAdmin.Desktop.Tests;

/// <summary>
/// RetroAdmin's main window is RetroFrame's shared frame (UI style guide section 2), not a frame of its own, and the
/// side panel marks the page showing. Pictures of the whole window are saved in page-screens.
/// </summary>
[TestFixture]
public class MainWindowFrameTests
{
    /// <summary>
    /// The window's content is the shared frame; moving to a page marks its entry; pictures in Light and Retro Dark.
    /// </summary>
    [AvaloniaTest]
    public async Task MainWindow_IsTheSharedFrame()
    {
        string before = ThemeManager.Instance.SavedChoice;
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
            Assert.That(window.Content, Is.InstanceOf<AppFrame>(), "The main window must be RetroFrame's AppFrame");
            PageTabs tabs = window.FindControl<PageTabs>("Tabs")!;
            Assert.That(tabs.Count, Is.EqualTo(1), "The window opens with the Overview tab only");
            Assert.That(tabs.SelectedKey, Is.EqualTo(MainWindowViewModel.OverviewKey));
            shell.NavigateCommand.Execute("Users");
            shell.NavigateCommand.Execute("Users");
            Assert.That(tabs.Count, Is.EqualTo(2), "A page opens as one tab, however often it is picked");
            Assert.That(tabs.Close(MainWindowViewModel.OverviewKey), Is.False, "Overview cannot be closed");
            Dispatcher.UIThread.RunJobs();
            SideNavItem? users = null;
            int selected = 0;
            using (IEnumerator<Avalonia.Visual> e = window.GetVisualDescendants().GetEnumerator())
            {
                while (e.MoveNext())
                {
                    if (e.Current is SideNavItem item)
                    {
                        if (item.Key == "Users")
                            users = item;
                        if (item.IsSelected)
                            selected++;
                    }
                }
            }

            Assert.That(users?.IsSelected, Is.True, "Users and Groups is marked after moving to it");
            Assert.That(selected, Is.EqualTo(1), "Exactly one entry is marked");

            string[] themes = { "Light", "RetroDark" };
            for (int i = 0; i < themes.Length; i++)
            {
                ThemeManager.Instance.Apply(themes[i], persist: false);
                Dispatcher.UIThread.RunJobs();
                // Released once saved: each picture holds native memory, and one per page per theme (22 themes) ran out.
                using WriteableBitmap? frame = window.CaptureRenderedFrame();
                Assert.That(frame, Is.Not.Null);
                frame!.Save(Path.Combine(PageScreenTests.ScreensFolder(), "main-window-" + themes[i] + ".png"), global::Avalonia.Media.Imaging.PngBitmapEncoderOptions.Default);
            }
        }
        finally
        {
            window.Close();
            ThemeManager.Instance.Initialize(Avalonia.Application.Current!, before, null);
        }
    }
}
