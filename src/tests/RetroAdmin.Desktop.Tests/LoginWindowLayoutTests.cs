//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs
// RetroFS -- Accessing yesterday's data with today's standards
//

using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.NUnit;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Avalonia.VisualTree;
using RetroAdmin.Desktop.Services.ServerControl;
using RetroAdmin.Desktop.ViewModels;
using RetroAdmin.Desktop.Views;
using RetroFrame.Avalonia.Themes;

namespace RetroAdmin.Desktop.Tests;

/// <summary>
/// The sign-in window keeps its status line clear of the buttons, and answers Enter and Esc.
/// </summary>
/// <remarks>
/// The old window had a fixed height of 500: once the user name and password showed, the status box slid under
/// the Sign in button (seen by Ronny, 2026-12-02). Pictures of each stage in Light and Retro Dark are saved in
/// page-screens for a person to look at.
/// </remarks>
[TestFixture]
public class LoginWindowLayoutTests
{
    /// <summary>
    /// In both stages and in a light and a dark theme, the status line ends above the buttons start.
    /// </summary>
    [AvaloniaTest]
    public async Task StatusLine_NeverCoversTheButtons()
    {
        string before = ThemeManager.Instance.CurrentId;
        try
        {
            string[] themes = { "Light", "RetroDark" };
            for (int t = 0; t < themes.Length; t++)
            {
                ThemeManager.Instance.Apply(themes[t], persist: false);
                for (int stage = 0; stage < 2; stage++)
                {
                    await using ManagementConnection connection = Offline();
                    LoginViewModel login = new LoginViewModel(connection);
                    login.State = stage == 0 ? Reachability.NoServer : Reachability.NeedsCredentials;
                    login.StatusMessage = "Connected to https://localhost:5001. Sign in to continue, and this line is "
                        + "long enough to wrap onto a second line in the window.";
                    LoginWindow window = new LoginWindow { DataContext = login };
                    window.Show();
                    Dispatcher.UIThread.RunJobs();
                    try
                    {
                        string name = "login-" + (stage == 0 ? "connect" : "sign-in") + "-" + themes[t];
                        Button main = Find<Button>(window, stage == 0 ? "ConnectButton" : "SignInButton");
                        TextBlock state = Find<TextBlock>(window, "StateLine");
                        Assert.That(main.IsEffectivelyVisible, Is.True, name);
                        Avalonia.Controls.Shapes.Ellipse dot = Find<Avalonia.Controls.Shapes.Ellipse>(window, "StateDot");
                        Assert.That(dot.Classes.Contains(stage == 0 ? "fault" : "on"), Is.True, name + ": status dot state");
                        Assert.That(dot.Bounds.Width, Is.GreaterThan(0), name + ": status dot not drawn");
                        Assert.That(main.IsDefault, Is.True, name + ": Enter must press the main button");
                        Assert.That(Find<Button>(window, "CloseButton").IsCancel, Is.True, name + ": Esc must close");

                        Point stateBottom = state.TranslatePoint(new Point(0, state.Bounds.Height), window)!.Value;
                        Point buttonTop = main.TranslatePoint(new Point(0, 0), window)!.Value;
                        Assert.That(stateBottom.Y, Is.LessThanOrEqualTo(buttonTop.Y), name + ": status line runs into the buttons");

                        Point buttonBottom = main.TranslatePoint(new Point(0, main.Bounds.Height), window)!.Value;
                        Assert.That(buttonBottom.Y, Is.LessThanOrEqualTo(window.ClientSize.Height), name + ": button cut off");

                        // Released once saved: each picture holds native memory, and one per page per theme (22 themes) ran out.
                        using WriteableBitmap? frame = window.CaptureRenderedFrame();
                        Assert.That(frame, Is.Not.Null, name + ": nothing was drawn");
                        frame!.Save(Path.Combine(PageScreenTests.ScreensFolder(), name + ".png"), global::Avalonia.Media.Imaging.PngBitmapEncoderOptions.Default);
                    }
                    finally
                    {
                        window.Close();
                    }
                }
            }
        }
        finally
        {
            ThemeManager.Instance.Apply(before, persist: false);
        }
    }

    private static T Find<T>(Window window, string name)
        where T : Control
    {
        using IEnumerator<Visual> e = window.GetVisualDescendants().GetEnumerator();
        while (e.MoveNext())
        {
            if (e.Current is T control && control.Name == name)
                return control;
        }

        Assert.Fail(name + " is not in the sign-in window");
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
