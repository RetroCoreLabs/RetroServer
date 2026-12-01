//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs
// RetroFS -- Accessing yesterday's data with today's standards
//

using Avalonia.Controls;
using Avalonia.Headless.NUnit;
using Avalonia.VisualTree;
using RetroAdmin.Desktop.Services.ServerControl;
using RetroAdmin.Desktop.ViewModels;
using RetroAdmin.Desktop.Views;
using RetroFrame.Avalonia.Themes;

namespace RetroAdmin.Desktop.Tests;

/// <summary>
/// The title row's server light takes its colour from the theme, and the bottom row offers every theme
/// (UI style guide sections 2 and 9). Before, the light was a fixed green or red and no theme could be picked.
/// </summary>
[TestFixture]
public class TitleRowAndThemePickerTests
{
    /// <summary>
    /// The server light is "on" while running and "fault" while stopped: theme classes, not fixed colours.
    /// </summary>
    [AvaloniaTest]
    public async Task ServerLight_UsesThemeClasses()
    {
        await using ManagementConnection connection = Offline();
        MainWindowViewModel shell = new MainWindowViewModel(connection);
        MainWindow window = new MainWindow { DataContext = shell };
        window.Show();
        try
        {
            TextBlock light = Find(window, "ServerLight");
            Assert.That(light.Classes.Contains("fault"), Is.True, "Not running yet");
            Assert.That(light.Classes.Contains("on"), Is.False);

            shell.IsServerRunning = true;
            Assert.That(light.Classes.Contains("on"), Is.True);
            Assert.That(light.Classes.Contains("fault"), Is.False);
        }
        finally
        {
            window.Close();
        }
    }

    /// <summary>
    /// The picker lists Follow Windows first, then every light theme, then every dark one, and shows the current
    /// choice.
    /// </summary>
    [AvaloniaTest]
    public async Task ThemePicker_ListsEveryThemeInOrder()
    {
        await using ManagementConnection connection = Offline();
        MainWindowViewModel shell = new MainWindowViewModel(connection);
        ThemeChoice[] choices = shell.ThemeChoices;

        Assert.That(choices[0].Id, Is.EqualTo(ThemeManager.FollowWindowsId));
        Assert.That(choices.Length, Is.EqualTo(ThemeManager.Instance.Themes.Count + 1));
        bool seenDark = false;
        for (int i = 1; i < choices.Length; i++)
        {
            bool light = choices[i].Name.StartsWith("Light: ", StringComparison.Ordinal);
            Assert.That(light && seenDark, Is.False, "A light theme after a dark one: " + choices[i].Name);
            seenDark |= !light;
        }

        Assert.That(shell.SelectedTheme?.Id, Is.EqualTo(ThemeManager.Instance.CurrentId));
    }

    private static TextBlock Find(Window window, string name)
    {
        using IEnumerator<Avalonia.Visual> e = window.GetVisualDescendants().GetEnumerator();
        while (e.MoveNext())
        {
            if (e.Current is TextBlock block && block.Name == name)
                return block;
        }

        Assert.Fail(name + " is not in the main window");
        return null!;
    }

    private static ManagementConnection Offline()
    {
        return new ManagementConnection(new ServerConnectionSettings
        {
            Mode = ServerConnectionMode.Remote,
            Address = "https://localhost:5098",
            AllowUntrustedCertificate = true,
        });
    }
}
