//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs
// RetroFS -- Accessing yesterday's data with today's standards
//

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using RetroIO.Management.Contracts;
using RetroAdmin.Desktop.Services.ServerControl;

using System.Text.Json;
using System.Text.Json.Nodes;
using RetroAdmin.Desktop.Services.Ui;
using RetroFrame.Avalonia.Themes;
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

    // The Modules page lives for the whole run: the side panel needs to know which modules are on before anyone opens
    // that tab, and its tab shows this same page.
    private readonly ModulesViewModel _modules;

    // The XMSG node's settings, one copy for the whole run: the node page and the COSMOS file server page both edit it,
    // and its block is saved whole, so two copies would write back each other's old values.
    private XmsgNodeSettingsViewModel? _nodeSettings;

    // The page on screen whose busy state the bottom row shows.
    private ViewModelBase? _busyPage;

    /// <summary>
    /// True while the page on screen waits on the server; the bottom row shows a busy marker.
    /// </summary>
    [ObservableProperty]
    private bool _pageBusy;

    // Which modules are on, as last read or saved; a module that is off has no pages in the side panel (Ronny,
    // 2026-12-02).
    [ObservableProperty]
    private bool _tnfsOn;

    [ObservableProperty]
    private bool _econetOn;

    [ObservableProperty]
    private bool _driveWireOn;

    [ObservableProperty]
    private bool _xmsgHubOn;

    [ObservableProperty]
    private bool _xmsgNodeOn;

    [ObservableProperty]
    private bool _dialUpOn;

    [ObservableProperty]
    private bool _cosmosOn;

    /// <summary>
    /// The modules switched on changed: the window closes the tabs whose page now has no place in the side panel.
    /// </summary>
    /// <param name="keep">
    /// Keys of the pages that stay open.
    /// </param>
    public delegate void PagesAllowed(ICollection<string> keep);

    /// <summary>
    /// Raised after the modules are read or saved.
    /// </summary>
    public event PagesAllowed? AllowedPagesChanged;
    [ObservableProperty]
    private object? _currentView;

    // The key of the page showing; the frame marks that side panel entry (RetroFrame AppFrame.SelectedNavKey).
    [ObservableProperty]
    private string _currentPage = string.Empty;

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
        _modules = new ModulesViewModel(connection);
        _modules.Saved += OnModulesSaved;
        Commands = MakeCommands();
    }

    /// <summary>
    /// Gets the window's named actions (UI style guide: every action a named command), used by the menu, the buttons
    /// and the MCP server. The window adds the ones only it can do (the side panel).
    /// </summary>
    public UiCommands Commands { get; }

    /// <summary>
    /// Asks the window to close a page's tab.
    /// </summary>
    /// <param name="key">
    /// Key of the page.
    /// </param>
    public delegate void PageClosing(string key);

    /// <summary>
    /// Raised when a command closes a tab; the window closes it, which calls <see cref="PageClosed"/>.
    /// </summary>
    public event PageClosing? PageCloseRequested;

    // Runs a named command from the menu. A refusal shows in the error strip, as any other error.
    [RelayCommand]
    private void RunUi(string name)
    {
        try
        {
            Commands.Run(name, null);
        }
        catch (ArgumentException ex)
        {
            PageError = ex.Message;
        }
    }

    private UiCommands MakeCommands()
    {
        UiCommands commands = new UiCommands();
        commands.Add(new UiCommand("ui.page.list", "Lists the pages: the one on screen, the open tabs, the pages that can be opened now (only modules switched on have pages), whether the page on screen is waiting on the server, and the error shown, if any.", null, null, _ => ListPages()));
        commands.Add(new UiCommand("ui.page.open", "Opens a page as a tab, or shows its tab when it is open already, exactly as picking it in the side panel does.", "key", "the page's key from ui.page.list", OpenPage));
        commands.Add(new UiCommand("ui.page.close", "Closes a page's tab. What was typed on it and not saved is lost, as when the tab's close button is clicked. Overview cannot be closed.", "key", "the page's key from ui.page.list", ClosePage));
        commands.Add(new UiCommand("ui.tab.close", "Closes the tab on screen, as Ctrl+W does. Overview cannot be closed.", null, null, _ => ClosePage(CurrentPage)));
        commands.Add(new UiCommand("ui.overview.open", "Shows Overview, the all-up monitor.", null, null, _ => OpenPage(OverviewKey)));
        commands.Add(new UiCommand("ui.modules.open", "Opens the Modules page, where modules are switched on and off.", null, null, _ => OpenPage("Modules")));
        commands.Add(new UiCommand("ui.startup.open", "Opens the server's start-up file page (log levels, file storage, management addresses).", null, null, _ => OpenPage("Startup")));
        commands.Add(new UiCommand("ui.settings.open", "Opens RetroAdmin's own settings (connection, theme, window), as the gear in the bottom row does. The server's start-up file is the page Startup.", null, null, _ => OpenPage("AdminSettings")));
        commands.Add(new UiCommand("ui.error.dismiss", "Hides the red error strip, as its Dismiss button does.", null, null, _ => { DismissError(); return "Done."; }));
        commands.Add(new UiCommand("ui.theme.list", "Lists the themes and says which one is in use.", null, null, _ => ListThemes()));
        commands.Add(new UiCommand("ui.theme.set", "Changes the theme at once and remembers it, as the theme picker in the bottom row does.", "id", "a theme id from ui.theme.list", SetTheme));
        return commands;
    }

    private string ListPages()
    {
        JsonArray open = new JsonArray();
        using (Dictionary<string, object>.KeyCollection.Enumerator e = _openPages.Keys.GetEnumerator())
        {
            while (e.MoveNext())
                open.Add(new JsonObject { ["key"] = e.Current, ["title"] = TitleOf(e.Current) });
        }

        JsonArray canOpen = new JsonArray();
        using (HashSet<string>.Enumerator e = _allowed.GetEnumerator())
        {
            while (e.MoveNext())
                canOpen.Add(new JsonObject { ["key"] = e.Current, ["title"] = TitleOf(e.Current) });
        }

        JsonObject answer = new JsonObject
        {
            ["onScreen"] = CurrentPage,
            ["open"] = open,
            ["canOpen"] = canOpen,
            ["busy"] = PageBusy,
            ["error"] = PageError,
        };
        return answer.ToJsonString(new JsonSerializerOptions { WriteIndented = true });
    }

    private string OpenPage(string? key)
    {
        if (key == null || !_allowed.Contains(key))
            throw new ArgumentException($"There is no page {key} to open now. ui.page.list shows the pages that can be opened; a switched-off module has none.");
        Navigate(key);
        return $"{TitleOf(key)} is on screen.";
    }

    private string ClosePage(string? key)
    {
        if (key == OverviewKey)
            throw new ArgumentException("Overview is always there and cannot be closed.");
        if (key == null || !_openPages.ContainsKey(key))
            throw new ArgumentException($"{key} is not open. ui.page.list shows the open tabs.");
        PageCloseRequested?.Invoke(key);
        return $"{TitleOf(key)} is closed.";
    }

    private static string ListThemes()
    {
        ThemeManager themes = ThemeManager.Instance;
        JsonArray list = new JsonArray();
        for (int i = 0; i < themes.Themes.Count; i++)
            list.Add(new JsonObject { ["id"] = themes.Themes[i].Id, ["name"] = themes.Themes[i].DisplayName, ["light"] = themes.Themes[i].IsLight });
        JsonObject answer = new JsonObject { ["inUse"] = themes.ActiveThemeId, ["themes"] = list };
        return answer.ToJsonString(new JsonSerializerOptions { WriteIndented = true });
    }

    private static string SetTheme(string? id)
    {
        if (id == null || !ThemeManager.Instance.SetTheme(id))
            throw new ArgumentException($"There is no theme {id}. ui.theme.list shows them.");
        return $"The theme is {id}.";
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
    /// Shows only the pages of the modules now on, and closes the tabs of any switched off. Called when the Modules
    /// page has read or saved the switches.
    /// </summary>
    /// <param name="on">
    /// Keys of the modules switched on.
    /// </param>
    public void OnModulesSaved(IReadOnlyCollection<string> on)
    {
        TnfsOn = Contains(on, ModulesViewModel.Tnfs);
        EconetOn = Contains(on, ModulesViewModel.Econet);
        DriveWireOn = Contains(on, ModulesViewModel.DriveWire);
        XmsgHubOn = Contains(on, ModulesViewModel.XmsgHub);
        XmsgNodeOn = Contains(on, ModulesViewModel.XmsgNode);
        DialUpOn = Contains(on, ModulesViewModel.DialUp);
        CosmosOn = Contains(on, ModulesViewModel.CosmosFileServer);

        HashSet<string> keep = new HashSet<string>(ServerPages);
        if (TnfsOn)
        {
            keep.Add("TnfsSettings");
            keep.Add("TNFS");
        }

        if (EconetOn)
        {
            keep.Add("EconetSettings");
            keep.Add("Econet");
        }

        if (DriveWireOn)
        {
            keep.Add("DriveWire");
            keep.Add("DriveWireMonitor");
        }

        if (XmsgHubOn)
            keep.Add("XmsgHub");
        if (XmsgNodeOn)
        {
            keep.Add("XmsgNode");
            keep.Add("XmsgNodeMonitor");
        }

        if (CosmosOn)
            keep.Add("CosmosFileServer");
        if (DialUpOn)
        {
            keep.Add("DialUp");
            keep.Add("DialUpMonitor");
        }
        _allowed = keep;
        AllowedPagesChanged?.Invoke(keep);
    }

    private static bool Contains(IReadOnlyCollection<string> keys, string key)
    {
        using (IEnumerator<string> e = keys.GetEnumerator())
        {
            while (e.MoveNext())
            {
                if (e.Current == key)
                    return true;
            }
        }

        return false;
    }

    // Pages that belong to no module: always in the side panel.
    private static readonly string[] ServerPages =
    {
        OverviewKey, "Modules", "Users", "Firewall", "Security", "StorageFolders", "FileRights", "CosmosPacks",
        "Mounts", "Volumes", "Telemetry", "Logs", "Startup", "AdminSettings",
    };
    /// <summary>
    /// Opens the server's general settings (the start-up file: logs, storage, management addresses): the gear at the
    /// start of the bottom row. The old combined Settings page was split into one settings page per module.
    /// </summary>
    [RelayCommand]
    private void OpenSettings() => Commands.Run("ui.settings.open", null);

    /// <summary>
    /// Asks the window to open a page as a tab, or to show its tab when it is open.
    /// </summary>
    /// <param name="key">
    /// The page's name.
    /// </param>
    /// <param name="title">
    /// The text on the tab.
    /// </param>
    /// <param name="page">
    /// The page's view model.
    /// </param>
    /// <param name="pinned">
    /// True for the Overview tab, which cannot be closed.
    /// </param>
    public delegate void PageOpening(string key, string title, object page, bool pinned);

    /// <summary>
    /// Raised when a page is opened from the side panel or the gear; the window shows it as a tab.
    /// </summary>
    public event PageOpening? PageOpened;

    // The pages open as tabs, by key. A page lives as long as its tab: reopening an open page shows the same one, so
    // what was typed into it is kept; closing the tab lets it go (PageClosed).
    private readonly Dictionary<string, object> _openPages = new Dictionary<string, object>();

    // The pages that can be opened now: the server pages, plus the pages of the modules switched on.
    private HashSet<string> _allowed = new HashSet<string>(ServerPages);

    /// <summary>
    /// The page that opens first and stays: the all-up overview (Ronny, 2026-12-02).
    /// </summary>
    public const string OverviewKey = "Overview";

    /// <summary>
    /// Opens or shows a page; the window turns this into a tab.
    /// </summary>
    /// <param name="destination">
    /// Key of the page to show.
    /// </param>
    [RelayCommand]
    private void Navigate(string destination)
    {
        if (!_openPages.TryGetValue(destination, out object? page))
        {
            page = MakePage(destination);
            _openPages[destination] = page;
        }

        PageOpened?.Invoke(destination, TitleOf(destination), page, destination == OverviewKey);
        PageShown(destination);
    }

    /// <summary>
    /// The window shows another tab: that page becomes the current one.
    /// </summary>
    /// <param name="key">
    /// Key of the page now showing, or null when no tab is open.
    /// </param>
    public void PageShown(string? key)
    {
        // An error belongs to the page it happened on.
        PageError = string.Empty;
        CurrentPage = key ?? string.Empty;
        CurrentView = key != null && _openPages.TryGetValue(key, out object? page) ? page : null;

        // The busy marker follows the page on screen. The COSMOS page's commands are the node settings' own.
        if (_busyPage != null)
            _busyPage.PropertyChanged -= OnPageBusyChanged;
        _busyPage = CurrentView is CosmosFileServerPage cosmos ? cosmos.Node : CurrentView as ViewModelBase;
        if (_busyPage != null)
        {
            _busyPage.WatchCommands();
            _busyPage.PropertyChanged += OnPageBusyChanged;
        }

        PageBusy = _busyPage?.IsBusy == true;
    }

    private void OnPageBusyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ViewModelBase.IsBusy))
            PageBusy = _busyPage?.IsBusy == true;
    }

    /// <summary>
    /// The window closed a tab: the page is let go, and opening it again makes a new one.
    /// </summary>
    /// <param name="key">
    /// Key of the page closed.
    /// </param>
    public void PageClosed(string key)
    {
        // Logs keep their buffer across closes; every other page is let go.
        if (key == "Logs" || key == "Modules")
            return;

        // A page that polls the server (a timer) must stop when its tab closes, or it asks the server for ever.
        if (_openPages.TryGetValue(key, out object? page) && page is IDisposable done)
            done.Dispose();
        _openPages.Remove(key);
    }

    /// <summary>
    /// The tab text for a page: its module and its side panel entry, as the tab stands alone.
    /// </summary>
    /// <param name="key">
    /// Key of the page.
    /// </param>
    /// <returns>
    /// The title.
    /// </returns>
    public static string TitleOf(string key) => key switch
    {
        OverviewKey => "Overview",
        "TNFS" => "TNFS Monitor",
        "TnfsSettings" => "TNFS Settings",
        "EconetSettings" => "Econet Settings",
        "DriveWire" => "DriveWire Settings",
        "XmsgNode" => "XMSG Node Settings",
        "DialUp" => "Dial-up Settings",
        "CosmosFileServer" => "COSMOS File Server Settings",
        "DriveWireMonitor" => "DriveWire Monitor",
        "XmsgNodeMonitor" => "XMSG Node Monitor",
        "DialUpMonitor" => "Dial-up Monitor",
        "Econet" => "Econet Monitor",
        "XmsgHub" => "XMSG Hub",
        "StorageFolders" => "Who Sees What",
        "FileRights" => "Files and Rights",
        "CosmosPacks" => "Norsk Data Disk Packs",
        "Mounts" => "Mounted Volumes",
        "Users" => "Users and Groups",
        "Security" => "Limits and Audit",
        "Startup" => "Start-up File",
        "AdminSettings" => "RetroAdmin Settings",
        _ => key,
    };

    private object MakePage(string destination) => destination switch
    {
        OverviewKey => new DashboardViewModel(_connection, _modules, Navigate),
        "TNFS" => new TnfsMonitorViewModel(_connection),
        "Econet" => new EconetMonitorViewModel(_connection),
        "XmsgHub" => new XmsgHubViewModel(_connection),
        "XmsgNode" => _nodeSettings ??= new XmsgNodeSettingsViewModel(_connection),
        "CosmosFileServer" => new CosmosFileServerPage(_nodeSettings ??= new XmsgNodeSettingsViewModel(_connection)),
        "Telemetry" => new TelemetryViewModel(_connection),
        "DriveWire" => new DriveWireSettingsViewModel(_connection),
        "Security" => new SecuritySettingsViewModel(_connection),
        "Mounts" => new MountsViewModel(_connection),
        "StorageFolders" => new StorageFoldersViewModel(_connection),
        "CosmosPacks" => new CosmosPacksViewModel(_connection),
        "FileRights" => new FileRightsViewModel(_connection),
        "Startup" => new StartupSettingsViewModel(_connection),
        "AdminSettings" => new AdminSettingsViewModel(_connection, App.McpStatus),
        "Volumes" => new VolumesViewModel(_connection),
        "Users" => new UsersViewModel(_connection),

        // Kept alive even after its tab closes, so its buffer is not thrown away.
        "Logs" => _logsViewModel ??= new LogsViewModel(_connection),
        "Firewall" => new FirewallViewModel(_connection),
        "TnfsSettings" => new SettingsViewModel(_connection, SettingsSection.Tnfs),
        "EconetSettings" => new SettingsViewModel(_connection, SettingsSection.Econet),
        "Modules" => _modules,
        "DialUp" => new DialUpSettingsViewModel(_connection),

        // Monitors of the modules without a page of their own: the telemetry page fixed on that module's part. The
        // names are the TelemetryName constants of the servers in RetroIO.
        "DriveWireMonitor" => new TelemetryViewModel(_connection, "RetroIO.DriveWire", "DriveWire Monitor"),
        "XmsgNodeMonitor" => new TelemetryViewModel(_connection, "RetroIO.XmsgNode", "XMSG Node Monitor"),
        "DialUpMonitor" => new TelemetryViewModel(_connection, "RetroIO.DialUp", "Dial-up Monitor"),
        _ => throw new ArgumentException("No page called " + destination, nameof(destination)),
    };}
