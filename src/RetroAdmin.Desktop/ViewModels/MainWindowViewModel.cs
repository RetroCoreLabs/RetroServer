//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs
// RetroFS -- Accessing yesterday's data with today's standards
//

using System;
using System.Threading.Tasks;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using RetroIO.Management.Contracts;
using RetroAdmin.Desktop.Services.ServerControl;

namespace RetroAdmin.Desktop.ViewModels;

/// <summary>Shell view model: connection, navigation and the start/stop button.</summary>
/// <remarks>
/// It used to construct a RetroServerHost and start the protocol servers inside this process.
/// Now it owns a ManagementConnection and asks a server, which may be a child process, a Windows
/// service, or a machine somewhere else entirely.
/// </remarks>
public partial class MainWindowViewModel : ViewModelBase
{
    private readonly ManagementConnection _connection;
    private LogsViewModel? _logsViewModel;

    [ObservableProperty]
    private object? _currentView;

    // The key of the page showing; the frame marks that side panel entry (RetroFrame AppFrame.SelectedNavKey).
    [ObservableProperty]
    private string _currentPage = "Dashboard";

    [ObservableProperty]
    private string _serverStatus = "Disconnected";

    // Running or not, for the status light in the title row. The colour comes from the theme (on = accent, off =
    // fault), never a fixed green or red (style guide section 9).
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsStopped))]
    private bool _isServerRunning;

    [ObservableProperty]
    private string _serverButtonText = "Start Server";

    /// <summary>
    /// Gets a value indicating whether the server is stopped, for the status light's fault colour.
    /// </summary>
    public bool IsStopped => !IsServerRunning;


    // Normal news for the bottom row ("Signed in as ADMIN", "Server started"). Never an error (style guide section 7).
    [ObservableProperty]
    private string _statusMessage = string.Empty;

    // The error shown in the red strip at the top of the page; empty hides the strip. It stays until the user
    // dismisses it or moves to another page.
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasPageError))]
    private string _pageError = string.Empty;

    /// <summary>
    /// Whether the red error strip is shown.
    /// </summary>
    public bool HasPageError => PageError.Length != 0;

    /// <summary>True while the server is believed to be running.</summary>
    private bool _isRunning;

    /// <summary>
    /// Whether the start/stop button should be enabled.
    /// </summary>
    /// <remarks>
    /// False against a remote server: its lifetime belongs to the machine it runs on, so the
    /// button disables rather than offering an action that always fails.
    /// </remarks>
    public bool CanControlServer => _connection.Lifecycle.SupportsLifecycleControl;

    /// <summary>
    /// Whether the MCP server inside RetroAdmin runs, and its address, or why it is off.
    /// </summary>
    public string McpStatus => App.McpStatus;

    /// <summary>
    /// The window title: the app name, then the server being managed (style guide section 12).
    /// </summary>
    public string WindowTitle => "RetroAdmin - " + ConnectionDescription;

    /// <summary>Description of what is being managed, for the status bar.</summary>
    public string ConnectionDescription => _connection.Lifecycle.Description;

    /// <summary>
    /// Gets the version for the right end of the bottom row.
    /// </summary>
    public string VersionText => "v" + RetroServer.Service.BuildIdentity.Version;

    /// <summary>
    /// Gets the full build line (version, commit, date) for the version's tooltip.
    /// </summary>
    public string BuildText => RetroServer.Service.BuildIdentity.Describe("RetroAdmin");

    /// <summary>Creates the shell.</summary>
    /// <param name="connection">Connection to the server being managed.</param>
    public MainWindowViewModel(ManagementConnection connection)
    {
        _connection = connection;
        _connection.StatusChanged += message => Dispatcher.UIThread.Post(() => StatusMessage = message);
        _connection.ErrorRaised += message => Dispatcher.UIThread.Post(() => PageError = message);
        _connection.Hub.ServerStatusUpdated += OnServerStatusUpdate;

        CurrentView = new DashboardViewModel(_connection);
    }

    /// <summary>Applies a status push from the server.</summary>
    /// <param name="status">Run state and uptime.</param>
    private void OnServerStatusUpdate(ServerStatusUpdate status)
    {
        Dispatcher.UIThread.Post(() => ApplyRunState(status.IsRunning, status.Uptime));
    }

    /// <summary>Repaints the status pill and the button.</summary>
    /// <param name="running">Whether the server is running.</param>
    /// <param name="uptime">Uptime text, when known.</param>
    private void ApplyRunState(bool running, string uptime = "")
    {
        _isRunning = running;
        IsServerRunning = running;

        if (running)
        {
            ServerStatus = string.IsNullOrEmpty(uptime) ? "Running" : $"Running - {uptime}";
            ServerButtonText = "Stop Server";
        }
        else
        {
            ServerStatus = "Stopped";
            ServerButtonText = "Start Server";
        }
    }

    /// <summary>Starts or stops the server, depending on its current state.</summary>
    /// <returns>A task that completes once the attempt has been made.</returns>
    [RelayCommand]
    private async Task ToggleServer()
    {
        if (!CanControlServer)
        {
            PageError = $"{ConnectionDescription} cannot be started or stopped from here.";
            return;
        }

        ServerControlResult result = _isRunning
            ? await _connection.Lifecycle.StopAsync()
            : await _connection.Lifecycle.StartAsync();

        if (result.Succeeded)
        {
            StatusMessage = result.Message;
            ApplyRunState(!_isRunning);
        }
        else
        {
            PageError = result.Message;
        }
    }

    /// <summary>
    /// Hides the red error strip.
    /// </summary>
    [RelayCommand]
    private void DismissError() => PageError = string.Empty;

    /// <summary>
    /// Opens the Settings page: the gear at the start of the bottom row.
    /// </summary>
    [RelayCommand]
    private void OpenSettings() => Navigate("Settings");

    /// <summary>Switches the main pane.</summary>
    /// <param name="destination">Name of the view to show.</param>
    [RelayCommand]
    private void Navigate(string destination)
    {
        // An error belongs to the page it happened on.
        PageError = string.Empty;
        CurrentPage = destination;
        CurrentView = destination switch
        {
            "Dashboard" => new DashboardViewModel(_connection),
            "TNFS" => new TnfsMonitorViewModel(_connection),
            "Econet" => new EconetMonitorViewModel(_connection),
            "XmsgHub" => new XmsgHubViewModel(_connection),
            "XmsgNode" => new XmsgNodeSettingsViewModel(_connection),
            "Telemetry" => new TelemetryViewModel(_connection),
            "DriveWire" => new DriveWireSettingsViewModel(_connection),
            "Security" => new SecuritySettingsViewModel(_connection),
            "Mounts" => new MountsViewModel(_connection),
            "StorageFolders" => new StorageFoldersViewModel(_connection),
            "CosmosPacks" => new CosmosPacksViewModel(_connection),
            "FileRights" => new FileRightsViewModel(_connection),
            "Startup" => new StartupSettingsViewModel(_connection),
            "Volumes" => new VolumesViewModel(_connection),
            "Users" => new UsersViewModel(_connection),

            // Kept alive across navigations so its buffer is not thrown away every time the user
            // looks at another page.
            "Logs" => _logsViewModel ??= new LogsViewModel(_connection),
            "Firewall" => new FirewallViewModel(_connection),
            "Settings" => new SettingsViewModel(_connection),
            _ => new DashboardViewModel(_connection)
        };
    }
}
