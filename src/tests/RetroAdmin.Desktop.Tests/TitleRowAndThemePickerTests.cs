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
using RetroFrame.Avalonia.Controls;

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
    /// The bottom row has RetroFrame's theme picker (palette button and pop-up, guide section 9), not a drop-down
    /// list: the drop-down Ronny saw on 2026-12-02 did not match the guide.
    /// </summary>
    [AvaloniaTest]
    public async Task BottomRow_HasTheSharedThemePicker()
    {
        await using ManagementConnection connection = Offline();
        MainWindow window = new MainWindow { DataContext = new MainWindowViewModel(connection) };
        window.Show();
        try
        {
            ThemePickerButton? picker = null;
            bool comboBox = false;
            using IEnumerator<Avalonia.Visual> e = window.GetVisualDescendants().GetEnumerator();
            while (e.MoveNext())
            {
                if (e.Current is ThemePickerButton p)
                    picker = p;
                if (e.Current is ComboBox box && box.Name == "ThemePicker")
                    comboBox = true;
            }

            Assert.That(picker, Is.Not.Null, "No theme picker in the main window");
            Assert.That(comboBox, Is.False, "The old drop-down is back");
            picker!.Open();
            Assert.That(picker.IsOpen, Is.True);
            picker.Close();
        }
        finally
        {
            window.Close();
        }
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
