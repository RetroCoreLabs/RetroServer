//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs
// RetroFS -- Accessing yesterday's data with today's standards
//

using System.Collections.Generic;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using RetroAdmin.Desktop.Services.ServerControl;
using RetroAdmin.Desktop.Themes;
using RetroFrame.Avalonia.Themes;

namespace RetroAdmin.Desktop.ViewModels;

/// <summary>
/// RetroAdmin's own settings, the page the gear opens: which server it is connected to, the theme, the MCP server,
/// and the remembered window place.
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
    private ThemeDefinition? _theme;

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
        List<ThemeDefinition> themes = new List<ThemeDefinition>();
        for (int i = 0; i < ThemeManager.Instance.Themes.Count; i++)
        {
            themes.Add(ThemeManager.Instance.Themes[i]);
            if (ThemeManager.Instance.Themes[i].Id == ThemeManager.Instance.ActiveThemeId)
                _theme = ThemeManager.Instance.Themes[i];
        }

        Themes = themes;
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
    /// Gets every theme.
    /// </summary>
    public IReadOnlyList<ThemeDefinition> Themes { get; }

    // A theme applies at once and remembers itself.
    partial void OnThemeChanged(ThemeDefinition? value)
    {
        if (value != null && value.Id != ThemeManager.Instance.ActiveThemeId)
            ThemeManager.Instance.SetTheme(value.Id);
    }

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
