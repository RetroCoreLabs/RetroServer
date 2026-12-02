//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs
// RetroFS -- Accessing yesterday's data with today's standards
//

using System;
using System.Linq;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Data.Core.Plugins;
using Avalonia.Markup.Xaml;
using RetroAdmin.Desktop.Services.Mcp;
using RetroAdmin.Desktop.Services.ServerControl;
using RetroAdmin.Desktop.ViewModels;
using RetroAdmin.Desktop.Views;

namespace RetroAdmin.Desktop;

/// <summary>Application entry point and composition.</summary>
/// <remarks>
/// There is one mode now. The USE_REST_API conditional that used to pick between an in-process
/// server and the REST API is gone, along with the in-process branch: RetroAdmin is a
/// management client, and the server it manages is a separate process.
/// </remarks>
public partial class App : Application
{
    /// <summary>The connection every view model is built against.</summary>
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
        // Register every theme's brush dictionary and apply the saved choice. This must run
        // BEFORE the first window is shown, or the window paints once with no brushes at all.
        // RetroFrame's theme manager, with this app's saved choice (ui-settings.json). The first run follows Windows.
        RetroFrame.Avalonia.Themes.ThemeManager.Instance.Initialize(this, Themes.UiSettings.Instance.Theme, SaveTheme);

        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            // Avoid duplicate validations from both Avalonia and the CommunityToolkit.
            // https://docs.avaloniaui.net/docs/guides/development-guides/data-validation
            DisableAvaloniaDataAnnotationValidation();

            ManagementConnection connection = new ManagementConnection();
            Connection = connection;

            // The MCP server is part of this program: it starts now, before sign-in, so a client
            // can already ask what it is connected to, and it stops when the program closes.
            StartMcp();

            // Sign in first: with authentication on the API, there is nothing the shell can show
            // until a token exists.
            LoginViewModel login = new LoginViewModel(connection);
            LoginWindow loginWindow = new LoginWindow { DataContext = login };

            login.Connected += () =>
            {
                MainWindow shell = new MainWindow
                {
                    DataContext = new MainWindowViewModel(connection)
                };

                // Opens with its last size, place and monitor (UI style guide). Here, not in the window, so the
                // tests that build a main window never write the user's settings file.
                Themes.UiSettings.Instance.MainWindow ??= new RetroFrame.Avalonia.Controls.WindowPlacement();
                Themes.UiSettings.Instance.MainWindow.Track(shell, _ => Themes.UiSettings.Instance.Save());
                // The MCP server offers the window's named commands from now on.
                Services.Ui.UiCommands.Current = ((MainWindowViewModel)shell.DataContext!).Commands;
                desktop.MainWindow = shell;
                shell.Show();
                loginWindow.Close();
            };

            desktop.MainWindow = loginWindow;

            // Disposing the connection kills a server this UI started as a child process, so
            // closing the window cannot strand one holding the TNFS and Econet ports.
            desktop.ShutdownRequested += (_, _) =>
            {
                Mcp?.DisposeAsync().AsTask().Wait(5000);
                connection.DisposeAsync().AsTask().Wait(5000);
            };
        }

        base.OnFrameworkInitializationCompleted();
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

    /// <summary>Removes the data-annotation validators Avalonia adds by default.</summary>
    private void DisableAvaloniaDataAnnotationValidation()
    {
        DataAnnotationsValidationPlugin[] toRemove =
            BindingPlugins.DataValidators.OfType<DataAnnotationsValidationPlugin>().ToArray();

        for (int i = 0; i < toRemove.Length; i++)
        {
            BindingPlugins.DataValidators.Remove(toRemove[i]);
        }
    }
}
