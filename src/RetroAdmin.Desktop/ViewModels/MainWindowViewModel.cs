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
using RetroIO.Management.Client;
using RetroIO.Management.Contracts;
using RetroAdmin.Desktop.Services.ServerControl;

using System.Text.Json;
using System.Text.Json.Nodes;
using RetroAdmin.Desktop.Services.Ui;
using RetroFrame.Avalonia.Themes;
namespace RetroAdmin.Desktop.ViewModels;

/// <summary>
/// Shell view model: connection, navigation and the start/stop button.
/// </summary>
/// <remarks>
/// It used to construct a RetroServerHost and start the protocol servers inside this process.
/// Now it owns a ManagementConnection and asks a server, which may be a child process, a Windows
/// service, or a machine somewhere else entirely.
/// </remarks>
public partial class MainWindowViewModel : ViewModelBase, IDisposable
{
    private readonly ManagementConnection _connection;

    // A warning about the whole server (the default password), shown again on every page until dismissed.
    private string _serverWarning = string.Empty;
    private LogsViewModel? _logsViewModel;

    // The live connection this window follows; switching server replaces the connection's own.
    private readonly ManagementHubClient _hub;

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

    // Which modules are on, as last read or saved; a module that is off has no pages in the side panel.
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
    private bool _x25SwitchOn;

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

    // The key of the tab showing, which is also the key of its side panel row: the page's own key, or for a module's
    // pages the module's (ModuleTab).
    [ObservableProperty]
    private string _currentTab = string.Empty;

    [ObservableProperty]
    private string _serverStatus = "Disconnected";

    // Running or not, for the status light in the title row. The colour comes from the theme (on = accent, off =
    // fault), never a fixed green or red (style guide section 9).
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsStopped))]
    private bool _isServerRunning;

    [ObservableProperty]
    private string _serverButtonText = "Start server";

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

    // Uptime as the server last said it, empty when not known.
    private string _uptime = string.Empty;

    /// <summary>
    /// True while the server is believed to be running.
    /// </summary>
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

    /// <summary>
    /// Gets the short name of the server being managed, for the title row: the description without the program's path.
    /// </summary>
    public string ServerName
    {
        get
        {
            int at = ConnectionDescription.IndexOf(" (", StringComparison.Ordinal);
            return at < 0 ? ConnectionDescription : ConnectionDescription.Substring(0, at);
        }
    }

    /// <summary>
    /// Gets the server's program and how long it has been up, for the title row.
    /// </summary>
    public string ServerDetail
    {
        get
        {
            int at = ConnectionDescription.IndexOf(" (", StringComparison.Ordinal);
            string program = at < 0 ? string.Empty : System.IO.Path.GetFileName(ConnectionDescription.Substring(at + 2).TrimEnd(')'));
            string state = !_isRunning ? "stopped" : _uptime.Length != 0 ? "up " + _uptime : "running";
            return program.Length == 0 ? state : program + " - " + state;
        }
    }

    /// <summary>
    /// Description of what is being managed, for the status bar.
    /// </summary>
    public string ConnectionDescription => _connection.Lifecycle.Description;

    /// <summary>
    /// Gets the version for the right end of the bottom row.
    /// </summary>
    public string VersionText => "v" + RetroServer.Service.BuildIdentity.Version;

    /// <summary>
    /// Gets the full build line (version, commit, date) for the version's tooltip.
    /// </summary>
    public string BuildText => RetroServer.Service.BuildIdentity.Describe("RetroAdmin");

    /// <summary>
    /// Creates the shell.
    /// </summary>
    /// <param name="connection">
    /// Connection to the server being managed.
    /// </param>
    public MainWindowViewModel(ManagementConnection connection)
    {
        _connection = connection;
        _connection.StatusChanged += OnConnectionStatus;
        _connection.ErrorRaised += OnConnectionError;
        _hub = _connection.Hub;
        _hub.ServerStatusUpdated += OnServerStatusUpdate;
        _modules = new ModulesViewModel(connection);
        _modules.Saved += OnModulesSaved;
        Overview = new DashboardViewModel(connection, _modules, Navigate);
        Commands = MakeCommands();
    }

    /// <summary>
    /// Asks the program for the sign-in window, to manage another server.
    /// </summary>
    public delegate void ServerSwitching();

    /// <summary>
    /// Raised when the user wants to manage another server; the program shows the sign-in window and closes this one.
    /// </summary>
    public event ServerSwitching? SwitchServerRequested;

    /// <summary>
    /// Gets the Overview page. It lives for the whole run: the side panel shows the modules' states from its cards.
    /// </summary>
    public DashboardViewModel Overview { get; }

    /// <summary>
    /// Gets the TNFS card, for its side panel row's state.
    /// </summary>
    public OverviewCard TnfsCard => Overview.Card(ModulesViewModel.Tnfs);

    /// <summary>
    /// Gets the Econet card, for its side panel row's state.
    /// </summary>
    public OverviewCard EconetCard => Overview.Card(ModulesViewModel.Econet);

    /// <summary>
    /// Gets the DriveWire card, for its side panel row's state.
    /// </summary>
    public OverviewCard DriveWireCard => Overview.Card(ModulesViewModel.DriveWire);

    /// <summary>
    /// Gets the XMSG hub card, for its side panel row's state.
    /// </summary>
    public OverviewCard XmsgHubCard => Overview.Card(ModulesViewModel.XmsgHub);

    /// <summary>
    /// Gets the XMSG node card, for its side panel row's state.
    /// </summary>
    public OverviewCard XmsgNodeCard => Overview.Card(ModulesViewModel.XmsgNode);

    /// <summary>
    /// Gets the COSMOS file server card, for its side panel row's state.
    /// </summary>
    public OverviewCard CosmosCard => Overview.Card(ModulesViewModel.CosmosFileServer);

    /// <summary>
    /// Gets the dial-up card, for its side panel row's state.
    /// </summary>
    public OverviewCard DialUpCard => Overview.Card(ModulesViewModel.DialUp);

    /// <summary>
    /// Gets the X.25 switch card, for its side panel row's state.
    /// </summary>
    public OverviewCard X25SwitchCard => Overview.Card(ModulesViewModel.X25Switch);

    /// <summary>
    /// Stops following the server: the window closes because another server is to be managed. Every open page is let
    /// go, so none keeps asking the old server.
    /// </summary>
    public void Dispose()
    {
        _connection.StatusChanged -= OnConnectionStatus;
        _connection.ErrorRaised -= OnConnectionError;
        _hub.ServerStatusUpdated -= OnServerStatusUpdate;
        Overview.Dispose();
        using (Dictionary<string, object>.ValueCollection.Enumerator e = _openPages.Values.GetEnumerator())
        {
            while (e.MoveNext())
            {
                if (e.Current is IDisposable done)
                    done.Dispose();
            }
        }

        _openPages.Clear();
        GC.SuppressFinalize(this);
    }

    private void OnConnectionStatus(string message) => Dispatcher.UIThread.Post(() => StatusMessage = message);

    private void OnConnectionError(string message) => Dispatcher.UIThread.Post(() => PageError = message);

    private string SwitchServer()
    {
        if (SwitchServerRequested == null)
            throw new ArgumentException("This window cannot switch server.");
        SwitchServerRequested.Invoke();
        return "The sign-in window is open.";
    }

    private static string SetTabStyle(string? value)
    {
        if (value != "twolines" && value != "card")
            throw new ArgumentException("value is twolines or card.");
        ThemeManager.Instance.SetTabLook(value == "card" ? RetroFrame.Avalonia.Controls.TabLook.Card : RetroFrame.Avalonia.Controls.TabLook.TwoLines);
        return "The tabs are shown " + (value == "card" ? "as cards." : "with two lines.");
    }

    private static string SetColouredIcons(string? value)
    {
        if (value != "on" && value != "off")
            throw new ArgumentException("value is on or off.");
        ThemeManager.Instance.SetColouredIcons(value == "on");
        return "Coloured icons are " + value + ".";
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
        commands.Add(new UiCommand("ui.page.close", "Closes a page's tab; a module's monitor and settings share one. What was typed on it and not saved is lost, as when the tab's close button is clicked. Overview cannot be closed.", "key", "the page's key from ui.page.list", ClosePage));
        commands.Add(new UiCommand("ui.tab.close", "Closes the tab on screen, as Ctrl+W does. Overview cannot be closed.", null, null, _ => ClosePage(CurrentPage)));
        commands.Add(new UiCommand("ui.overview.open", "Shows Overview, the all-up monitor.", null, null, _ => OpenPage(OverviewKey)));
        commands.Add(new UiCommand("ui.modules.open", "Opens the Modules page, where modules are switched on and off.", null, null, _ => OpenPage("Modules")));
        commands.Add(new UiCommand("ui.startup.open", "Opens the server's start-up file page (log levels, file storage, management addresses).", null, null, _ => OpenPage("Startup")));
        commands.Add(new UiCommand("ui.settings.open", "Opens RetroAdmin's own settings (connection, theme, window), as the gear in the bottom row does. The server's start-up file is the page Startup.", null, null, _ => OpenPage("AdminSettings")));
        commands.Add(new UiCommand("ui.error.dismiss", "Hides the red error strip, as its Dismiss button does.", null, null, _ => { DismissError(); return "Done."; }));
        commands.Add(new UiCommand("ui.theme.list", "Lists the themes and says which one is in use.", null, null, _ => ListThemes()));
        commands.Add(new UiCommand("ui.theme.set", "Changes the theme at once and remembers it, as the theme picker in the bottom row does.", "id", "a theme id from ui.theme.list", SetTheme));
        commands.Add(new UiCommand("ui.tabs.style", "Shows the tabs with two lines (name and detail) or as cards (one line) at once and remembers it, as the Tab style choice in RetroAdmin Settings does.", "value", "twolines or card", SetTabStyle));
        commands.Add(new UiCommand("ui.icons.coloured", "Switches coloured icons on or off at once and remembers it, as the box in RetroAdmin Settings does.", "value", "on or off", SetColouredIcons));
        commands.Add(new UiCommand("ui.server.switch", "Closes this window and shows the sign-in window, to manage another server. What was typed on open pages and not saved is lost.", null, null, _ => SwitchServer()));
        return commands;
    }

    private string ListPages()
    {
        JsonArray open = new JsonArray();
        using (Dictionary<string, object>.KeyCollection.Enumerator e = _openPages.Keys.GetEnumerator())
        {
            while (e.MoveNext())
            {
                // A module's tab is listed as the view it shows, the key every other command takes.
                string key = _openPages[e.Current] is ModulePageViewModel module ? module.CurrentKey : e.Current;
                open.Add(new JsonObject { ["key"] = key, ["title"] = TitleOf(key) });
            }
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
        if (key == null || !_openPages.ContainsKey(TabOf(key)))
            throw new ArgumentException($"{key} is not open. ui.page.list shows the open tabs.");
        PageCloseRequested?.Invoke(TabOf(key));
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

    /// <summary>
    /// Applies a status push from the server.
    /// </summary>
    /// <param name="status">
    /// Run state and uptime.
    /// </param>
    private void OnServerStatusUpdate(ServerStatusUpdate status)
    {
        Dispatcher.UIThread.Post(() => ApplyRunState(status.IsRunning, status.Uptime));
    }

    /// <summary>
    /// Repaints the status pill and the button.
    /// </summary>
    /// <param name="running">
    /// Whether the server is running.
    /// </param>
    /// <param name="uptime">
    /// Uptime text, when known.
    /// </param>
    private void ApplyRunState(bool running, string uptime = "")
    {
        _isRunning = running;
        IsServerRunning = running;
        _uptime = uptime;
        OnPropertyChanged(nameof(ServerDetail));

        if (running)
        {
            ServerStatus = string.IsNullOrEmpty(uptime) ? "Running" : $"Running - {uptime}";
            ServerButtonText = "Stop server";
        }
        else
        {
            ServerStatus = "Stopped";
            ServerButtonText = "Start server";
        }
    }

    /// <summary>
    /// Starts or stops the server, depending on its current state.
    /// </summary>
    /// <returns>
    /// A task that completes once the attempt has been made.
    /// </returns>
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
    private void DismissError()
    {
        // Dismissing also hides the server warning until the next sign-in: the user has read it.
        _serverWarning = string.Empty;
        PageError = string.Empty;
    }

    /// <summary>
    /// Shows a warning about the whole server in the red strip. Unlike a page error it comes back on every page until
    /// it is dismissed.
    /// </summary>
    /// <param name="text">
    /// The warning.
    /// </param>
    public void ShowServerWarning(string text)
    {
        _serverWarning = text ?? string.Empty;
        if (PageError.Length == 0)
        {
            PageError = _serverWarning;
        }
    }

    /// <summary>
    /// Asks the server whether a built-in account still has the public default password, and warns if so.
    /// </summary>
    /// <remarks>
    /// Warn only, nothing is blocked. A server too old to answer, or a failed call, shows nothing.
    /// </remarks>
    /// <returns>
    /// A task that completes when the answer is in.
    /// </returns>
    public async Task CheckDefaultPasswordAsync()
    {
        ApiResponse<string[]>? answer = await _connection.Api.GetDefaultPasswordAccountsAsync().ConfigureAwait(false);
        string[]? names = answer?.Data;
        if (names == null || names.Length == 0)
        {
            return;
        }

        string text = "SECURITY: " + string.Join(" and ", names)
            + (names.Length == 1 ? " still has" : " still have")
            + " the default password retroadmin. Anyone who can reach this server can log in as an administrator. Change it on the Users and Groups page.";
        Dispatcher.UIThread.Post(() => ShowServerWarning(text));
    }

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
        X25SwitchOn = Contains(on, ModulesViewModel.X25Switch);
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
        {
            keep.Add("XmsgHub");
            keep.Add("XmsgHubSettings");
        }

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

        if (X25SwitchOn)
        {
            keep.Add("X25Switch");
            keep.Add("X25SwitchMonitor");
        }
        _allowed = keep;
        HashSet<string> tabs = new HashSet<string>();
        using (HashSet<string>.Enumerator e = keep.GetEnumerator())
        {
            while (e.MoveNext())
                tabs.Add(TabOf(e.Current));
        }

        AllowedPagesChanged?.Invoke(tabs);

        // An open "ND disk packs" tab reads the packs again: the file server switched on or off changes what is served,
        // and the tab kept the list it read when it opened (tested by LiveServerWindowTests: without this it
        // still lists PACK-ONE after the file server is switched off).
        if (_openPages.TryGetValue("CosmosPacks", out object? packs) && packs is CosmosPacksViewModel packsPage)
            _ = packsPage.ReloadAsync();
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
    /// The page that opens first and stays: the all-up overview.
    /// </summary>
    public const string OverviewKey = "Overview";

    /// <summary>
    /// The start of a module's tab key, before the module's own key.
    /// </summary>
    public const string ModuleTab = "Module.";

    /// <summary>
    /// The tab a page is shown on: a module's monitor and settings share the module's tab, every other page has its own.
    /// </summary>
    /// <param name="key">
    /// Key of the page.
    /// </param>
    /// <returns>
    /// Key of the tab.
    /// </returns>
    public static string TabOf(string key) => key switch
    {
        "TNFS" or "TnfsSettings" => ModuleTab + ModulesViewModel.Tnfs,
        "Econet" or "EconetSettings" => ModuleTab + ModulesViewModel.Econet,
        "DriveWireMonitor" or "DriveWire" => ModuleTab + ModulesViewModel.DriveWire,
        "XmsgHub" or "XmsgHubSettings" => ModuleTab + ModulesViewModel.XmsgHub,
        "XmsgNodeMonitor" or "XmsgNode" => ModuleTab + ModulesViewModel.XmsgNode,
        "CosmosFileServer" => ModuleTab + ModulesViewModel.CosmosFileServer,
        "DialUpMonitor" or "DialUp" => ModuleTab + ModulesViewModel.DialUp,
        "X25SwitchMonitor" or "X25Switch" => ModuleTab + ModulesViewModel.X25Switch,
        _ => key,
    };

    // A module's views, in the order of their tabs.
    private static ModuleView[] ViewsOf(string module) => module switch
    {
        ModulesViewModel.Tnfs => new[] { new ModuleView("TNFS", "Monitor", false), new ModuleView("TnfsSettings", "Settings", true) },
        ModulesViewModel.Econet => new[] { new ModuleView("Econet", "Monitor", false), new ModuleView("EconetSettings", "Settings", true) },
        ModulesViewModel.DriveWire => new[] { new ModuleView("DriveWireMonitor", "Monitor", false), new ModuleView("DriveWire", "Settings", true) },
        ModulesViewModel.XmsgHub => new[] { new ModuleView("XmsgHub", "Monitor", false), new ModuleView("XmsgHubSettings", "Settings", true) },
        ModulesViewModel.XmsgNode => new[] { new ModuleView("XmsgNodeMonitor", "Monitor", false), new ModuleView("XmsgNode", "Settings", true) },
        ModulesViewModel.CosmosFileServer => new[] { new ModuleView("CosmosFileServer", "Settings", true) },
        ModulesViewModel.DialUp => new[] { new ModuleView("DialUpMonitor", "Monitor", false), new ModuleView("DialUp", "Settings", true) },
        ModulesViewModel.X25Switch => new[] { new ModuleView("X25SwitchMonitor", "Monitor", false), new ModuleView("X25Switch", "Settings", true) },
        _ => throw new ArgumentException("No module called " + module, nameof(module)),
    };

    /// <summary>
    /// Opens or shows a page; the window turns this into a tab.
    /// </summary>
    /// <param name="destination">
    /// Key of the page to show.
    /// </param>
    [RelayCommand]
    private void Navigate(string destination)
    {
        string tab = TabOf(destination);
        if (!_openPages.TryGetValue(tab, out object? page))
        {
            page = MakePage(tab);
            _openPages[tab] = page;
        }

        // The module's own key (its side panel row) shows the view last shown; a view's key shows that view.
        if (page is ModulePageViewModel module)
            module.Show(destination == tab ? module.CurrentKey : destination);

        PageOpened?.Invoke(tab, TitleOf(tab), page, tab == OverviewKey);
        PageShown(tab);
    }

    /// <summary>
    /// The window shows another tab: that page becomes the current one.
    /// </summary>
    /// <param name="key">
    /// Key of the tab now showing, or null when no tab is open.
    /// </param>
    public void PageShown(string? key)
    {
        // An error belongs to the page it happened on; a warning about the whole server stays.
        PageError = _serverWarning;
        CurrentTab = key ?? string.Empty;
        object? page = key != null && _openPages.TryGetValue(key, out object? found) ? found : null;
        ModulePageViewModel? module = page as ModulePageViewModel;
        CurrentPage = module?.CurrentKey ?? CurrentTab;
        CurrentView = module != null ? module.CurrentPage : page;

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
    /// Key of the tab closed.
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
        ModuleTab + ModulesViewModel.Tnfs => "TNFS",
        ModuleTab + ModulesViewModel.Econet => "Econet",
        ModuleTab + ModulesViewModel.DriveWire => "DriveWire",
        ModuleTab + ModulesViewModel.XmsgHub => "XMSG hub",
        ModuleTab + ModulesViewModel.XmsgNode => "XMSG node",
        ModuleTab + ModulesViewModel.CosmosFileServer => "COSMOS file server",
        ModuleTab + ModulesViewModel.DialUp => "Dial-up",
        ModuleTab + ModulesViewModel.X25Switch => "X.25 switch",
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
        "X25Switch" => "X.25 Switch Settings",
        "X25SwitchMonitor" => "X.25 Switch Monitor",
        "Econet" => "Econet Monitor",
        "XmsgHub" => "XMSG Hub Monitor",
        "XmsgHubSettings" => "XMSG Hub Settings",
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
        OverviewKey => Overview,
        "TNFS" => new TnfsMonitorViewModel(_connection),
        "Econet" => new EconetMonitorViewModel(_connection),
        "XmsgHub" => new XmsgHubViewModel(_connection),
        "XmsgHubSettings" => new XmsgHubSettingsViewModel(_connection),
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
        "X25Switch" => new X25SwitchSettingsViewModel(_connection),
        "X25SwitchMonitor" => new X25SwitchMonitorViewModel(_connection),

        // Monitors of the modules without a page of their own: the telemetry page fixed on that module's part. The
        // names are the TelemetryName constants of the servers in RetroIO.
        "DriveWireMonitor" => new TelemetryViewModel(_connection, "RetroIO.DriveWire", "DriveWire Monitor"),
        "XmsgNodeMonitor" => new TelemetryViewModel(_connection, "RetroIO.XmsgNode", "XMSG Node Monitor"),
        "DialUpMonitor" => new TelemetryViewModel(_connection, "RetroIO.DialUp", "Dial-up Monitor"),
        _ when destination.StartsWith(ModuleTab, StringComparison.Ordinal) => new ModulePageViewModel(
            Overview.Card(destination.Substring(ModuleTab.Length)), ViewsOf(destination.Substring(ModuleTab.Length)), MakePage, Navigate),
        _ => throw new ArgumentException("No page called " + destination, nameof(destination)),
    };}
