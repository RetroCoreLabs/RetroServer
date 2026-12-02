//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs
// RetroFS -- Accessing yesterday's data with today's standards
//

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using RetroAdmin.Desktop.Services.ServerControl;
using RetroAdmin.Desktop.Themes;
using RetroServer.Service;

namespace RetroAdmin.Desktop.ViewModels;

/// <summary>
/// RetroAdmin's own settings, the page the gear opens: the theme (drawn by RetroFrame's settings page), which server it
/// is connected to, the MCP server, the remembered window place, and about this build.
/// </summary>
/// <remarks>
/// Ronny, 2026-12-02: the gear opens RetroAdmin's own settings; the server's settings are on the module pages and the
/// start-up file stays in the side panel. The theme applies at once and saves itself (UI style guide: theme, zoom and
/// text size are the settings that do not wait for Save). The connection is shown, not changed here: it is chosen in
/// the sign-in window, because changing it means signing in again.
/// </remarks>
public sealed partial class AdminSettingsViewModel : ViewModelBase
{
    [ObservableProperty]
    private string _message = string.Empty;

    /// <summary>
    /// Initializes a new instance of the <see cref="AdminSettingsViewModel"/> class.
    /// </summary>
    /// <param name="connection">
    /// The connection the window signed in with.
    /// </param>
    /// <param name="mcpStatus">
    /// The MCP server's status line.
    /// </param>
    public AdminSettingsViewModel(ManagementConnection connection, string mcpStatus)
    {
        Connection = connection.Lifecycle.Description;
        SettingsFile = ServerConnectionSettings.GetSettingsPath();
        McpStatus = mcpStatus;
    }

    /// <summary>
    /// Gets the server this window is connected to, in words.
    /// </summary>
    public string Connection { get; }

    /// <summary>
    /// Gets where the connection choice is kept.
    /// </summary>
    public string SettingsFile { get; }

    /// <summary>
    /// Gets the MCP server's status line.
    /// </summary>
    public string McpStatus { get; }

    /// <summary>
    /// Gets which RetroAdmin this is: version, commit and build date, for the About section.
    /// </summary>
    public string About { get; } = BuildIdentity.Describe("RetroAdmin");

    /// <summary>
    /// Forgets the main window's remembered size and place; the next start opens centred at the normal size.
    /// </summary>
    [RelayCommand]
    private void ForgetWindowPlace()
    {
        UiSettings.Instance.MainWindow = null;
        UiSettings.Instance.Save();
        Message = "Forgotten: the next start opens centred at the normal size.";
    }
}
