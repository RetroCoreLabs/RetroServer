//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs
// RetroFS -- Accessing yesterday's data with today's standards
//

using System;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using RetroAdmin.Desktop.Services.Mcp;
using RetroAdmin.Desktop.Services.ServerControl;
using RetroAdmin.Desktop.ViewModels;
using RetroAdmin.Desktop.Views;

namespace RetroAdmin.Desktop;

/// <summary>
/// Application entry point and composition.
/// </summary>
/// <remarks>
/// There is one mode now. The USE_REST_API conditional that used to pick between an in-process
/// server and the REST API is gone, along with the in-process branch: RetroAdmin is a
/// management client, and the server it manages is a separate process.
/// </remarks>
public partial class App : Application
{
    /// <summary>
    /// The connection every view model is built against.
    /// </summary>
    public static ManagementConnection? Connection { get; private set; }

    /// <summary>
    /// The MCP server inside this program, or null while it is not running.
    /// </summary>
    public static AdminMcpServer? Mcp { get; private set; }

    /// <summary>
    /// One line saying whether the MCP server runs and where, for the main window.
    /// </summary>
    public static string McpStatus { get; private set; } = "MCP: starting";

    /// <inheritdoc/>
    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    // Keeps the theme the user picked for the next start.
    private static void SaveTheme(string themeId)
    {
        Themes.UiSettings.Instance.Theme = themeId;
        Themes.UiSettings.Instance.Save();
    }

    /// <inheritdoc/>
    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop
            && SettingsFolder.Folders.State == RetroFrame.Storage.HomeState.Missing)
        {
            // The home folder was moved to a place that is not there now (a drive unplugged). Nothing may be read from
            // it until the user chooses (UI style guide section 17): the question is asked with the theme started
            // without a saved choice, and the app goes on, or ends, when it is answered. The question is a window of its
            // own, so the app must not end when it closes.
            RetroFrame.Avalonia.Themes.ThemeManager.Instance.Initialize(this, null, null);
            desktop.ShutdownMode = Avalonia.Controls.ShutdownMode.OnExplicitShutdown;
            _ = AskForHomeThenStartAsync(desktop);
            base.OnFrameworkInitializationCompleted();
            return;
        }

        Start();
        base.OnFrameworkInitializationCompleted();
    }

    // The missing home folder settled (found, chosen, or back to the default), then the normal start; Quit ends here.
    private async System.Threading.Tasks.Task AskForHomeThenStartAsync(IClassicDesktopStyleApplicationLifetime desktop)
    {
        if (!await RetroFrame.Avalonia.Controls.HomeFolderCheck.ResolveMissingHomeAsync(SettingsFolder.Folders))
        {
            desktop.Shutdown();
            return;
        }

        Start();
        desktop.ShutdownMode = Avalonia.Controls.ShutdownMode.OnLastWindowClose;
    }

    // The normal start, once the home folder is there: its folders, the theme with the saved choice, sign-in.
    private void Start()
    {
        SettingsFolder.Folders.Create();

        // Register every theme's brush dictionary and apply the saved choice. This must run
        // BEFORE the first window is shown, or the window paints once with no brushes at all.
        // RetroFrame's theme manager, with this app's saved choice (ui-settings.json). The first run follows Windows.
        RetroFrame.Avalonia.Themes.ThemeManager.Instance.Initialize(this, Themes.UiSettings.Instance.Theme, SaveTheme);

        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            // Validation is the CommunityToolkit's alone: Avalonia 12 only adds its own data-annotation validator when
            // the app asks for it (AppBuilder.WithDataAnnotationsValidation), so there is none to take out any more.

            ManagementConnection connection = new ManagementConnection();
            Connection = connection;

            // The MCP server is part of this program: it starts now, before sign-in, so a client
            // can already ask what it is connected to, and it stops when the program closes.
            StartMcp();

            // Sign in first: with authentication on the API, there is nothing the shell can show
            // until a token exists.
            desktop.MainWindow = MakeSignIn(desktop, connection, false);

            // Disposing the connection kills a server this UI started as a child process, so
            // closing the window cannot strand one holding the TNFS and Econet ports.
            desktop.ShutdownRequested += (_, _) =>
            {
                Mcp?.DisposeAsync().AsTask().Wait(5000);
                connection.DisposeAsync().AsTask().Wait(5000);
            };
        }

    }

    // The sign-in window; signing in opens the main window. Used at start, and again to manage another server.
    private static LoginWindow MakeSignIn(IClassicDesktopStyleApplicationLifetime desktop, ManagementConnection connection, bool switching)
    {
        LoginViewModel login = new LoginViewModel(connection, switching);
        LoginWindow loginWindow = new LoginWindow { DataContext = login };
        login.Connected += () =>
        {
            MainWindowViewModel viewModel = new MainWindowViewModel(connection);
            MainWindow shell = new MainWindow { DataContext = viewModel };

            // Warn in the red strip when a built-in account still has the default password (warn only).
            _ = viewModel.CheckDefaultPasswordAsync();

            // Opens with its last size, place and monitor (UI style guide). Here, not in the window, so the
            // tests that build a main window never write the user's settings file.
            Themes.UiSettings.Instance.MainWindow ??= new RetroFrame.Avalonia.Controls.WindowPlacement();
            Themes.UiSettings.Instance.MainWindow.Track(shell, _ => Themes.UiSettings.Instance.Save());
            // The MCP server offers the window's named commands from now on.
            Services.Ui.UiCommands.Current = viewModel.Commands;
            viewModel.SwitchServerRequested += () =>
            {
                // The sign-in window opens before this one closes: closing the last window ends the program.
                LoginWindow next = MakeSignIn(desktop, connection, true);
                Services.Ui.UiCommands.Current = null;
                desktop.MainWindow = next;
                next.Show();
                shell.Close();
                viewModel.Dispose();
            };
            desktop.MainWindow = shell;
            shell.Show();
            loginWindow.Close();
        };
        return loginWindow;
    }

    /// <summary>
    /// Starts the MCP server on the port from the command line, or says plainly why it is off.
    /// </summary>
    private static void StartMcp()
    {
        try
        {
            int port = AdminMcpServer.PortFrom(Program.Arguments);
            Mcp = AdminMcpServer.StartAsync(() => Connection, port).GetAwaiter().GetResult();
            McpStatus = "MCP: " + Mcp.Url;
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException)
        {
            McpStatus = ex.Message;
        }
    }
}
