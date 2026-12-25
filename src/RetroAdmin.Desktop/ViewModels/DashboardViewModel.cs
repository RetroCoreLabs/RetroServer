//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs
// RetroFS -- Accessing yesterday's data with today's standards
//

using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using RetroIO.Management.Contracts;
using RetroAdmin.Desktop.Services.ServerControl;
using RetroFrame.Avalonia.Controls;
using RetroFrame.Avalonia.Themes;

namespace RetroAdmin.Desktop.ViewModels;

/// <summary>
/// The Overview page, the first tab, which is always there: which server is managed, and one card per module saying
/// whether it is switched on and whether it is reporting right now, with a button to its monitor.
/// </summary>
/// <remarks>
/// Ronny, 2026-12-02: "maybe start with one all-up monitoring". "Switched on" is the module's switch as the server's
/// settings have it (the Modules page). "Reporting" (IsReporting) means the server says the module's server runs now
/// (api/v1/server/protocols), polled every two seconds; a module switched on but not running is on in the settings but
/// did not start. Until 2026-12-25 "reporting" meant being in the telemetry list, which also lists stopped parts.
/// Each card has one live figure, a metric of the module's own (2026-12-02); one call brings every module's metrics.
/// It used to be the Dashboard: one card with the connection.
/// </remarks>
public partial class DashboardViewModel : ViewModelBase, IDisposable
{
    private readonly ManagementConnection _connection;
    private readonly Timer _timer;
    private int _polling;

    [ObservableProperty]
    private string _serverInfo = string.Empty;

    /// <summary>
    /// Initializes a new instance of the <see cref="DashboardViewModel"/> class and starts polling.
    /// </summary>
    /// <param name="connection">
    /// Connection to the server being managed.
    /// </param>
    /// <param name="modules">
    /// The Modules page, which holds every module's switch.
    /// </param>
    /// <param name="open">
    /// Opens a page as a tab, for the cards' monitor buttons.
    /// </param>
    public DashboardViewModel(ManagementConnection connection, ModulesViewModel modules, PageOpener open)
    {
        _connection = connection;
        ServerInfo = connection.Lifecycle.Description;
        for (int i = 0; i < modules.Modules.Count; i++)
        {
            ModuleRow row = modules.Modules[i];
            OverviewCard card = new OverviewCard(row, TelemetryNameOf(row.Key), MonitorOf(row.Key), SettingsOf(row.Key), open);
            card.PropertyChanged += (_, e) =>
            {
                if (e.PropertyName == nameof(OverviewCard.Status))
                    OnPropertyChanged(nameof(Summary));
            };
            Cards.Add(card);
        }

        _timer = new Timer(_ => _ = PollAsync(), null, TimeSpan.FromMilliseconds(200), TimeSpan.FromSeconds(2));
    }

    /// <summary>
    /// Opens a page as a tab.
    /// </summary>
    /// <param name="key">
    /// Key of the page.
    /// </param>
    public delegate void PageOpener(string key);

    /// <summary>
    /// Gets one card per module, in the Modules page's order.
    /// </summary>
    public ObservableCollection<OverviewCard> Cards { get; } = new ObservableCollection<OverviewCard>();

    /// <summary>
    /// Gets how many modules run now, in words.
    /// </summary>
    public string Summary
    {
        get
        {
            int running = 0;
            for (int i = 0; i < Cards.Count; i++)
            {
                if (Cards[i].IsOn || Cards[i].RunsThoughOff)
                    running++;
            }

            return $"{running} of {Cards.Count} modules running";
        }
    }

    /// <summary>
    /// Finds a module's card.
    /// </summary>
    /// <param name="key">
    /// The module's key.
    /// </param>
    /// <returns>
    /// Its card.
    /// </returns>
    /// <exception cref="KeyNotFoundException">
    /// Thrown when there is no such module.
    /// </exception>
    public OverviewCard Card(string key)
    {
        for (int i = 0; i < Cards.Count; i++)
        {
            if (Cards[i].Module.Key == key)
                return Cards[i];
        }

        throw new KeyNotFoundException(key);
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _timer.Dispose();
        GC.SuppressFinalize(this);
    }

    // The part name each module reports under: the TelemetryName constants of the servers in RetroIO. The COSMOS file
    // server runs inside the XMSG node and has no part of its own, so it runs when the node does.
    private static string? TelemetryNameOf(string key) => key switch
    {
        ModulesViewModel.Tnfs => "RetroIO.Tnfs",
        ModulesViewModel.Econet => "RetroIO.Econet",
        ModulesViewModel.DriveWire => "RetroIO.DriveWire",
        ModulesViewModel.XmsgHub => "RetroIO.XmsgHub",
        ModulesViewModel.XmsgNode => "RetroIO.XmsgNode",
        ModulesViewModel.DialUp => "RetroIO.DialUp",
        ModulesViewModel.X25Switch => "RetroIO.X25Switch",
        ModulesViewModel.CosmosFileServer => "RetroIO.XmsgNode",
        _ => null,
    };

    // The page the card's button opens.
    private static string? MonitorOf(string key) => key switch
    {
        ModulesViewModel.Tnfs => "TNFS",
        ModulesViewModel.Econet => "Econet",
        ModulesViewModel.DriveWire => "DriveWireMonitor",
        ModulesViewModel.XmsgHub => "XmsgHub",
        ModulesViewModel.XmsgNode => "XmsgNodeMonitor",
        ModulesViewModel.DialUp => "DialUpMonitor",
        ModulesViewModel.X25Switch => "X25SwitchMonitor",
        _ => null,
    };

    // The page the card's Settings button opens. The hub's settings are on its one page, which Monitor opens.
    private static string? SettingsOf(string key) => key switch
    {
        ModulesViewModel.Tnfs => "TnfsSettings",
        ModulesViewModel.Econet => "EconetSettings",
        ModulesViewModel.DriveWire => "DriveWire",
        ModulesViewModel.XmsgNode => "XmsgNode",
        ModulesViewModel.CosmosFileServer => "CosmosFileServer",
        ModulesViewModel.DialUp => "DialUp",
        ModulesViewModel.X25Switch => "X25Switch",
        _ => null,
    };

    // Asks the server which parts report now, and marks each card.
    private async Task PollAsync()
    {
        if (!_connection.IsAuthenticated || Interlocked.Exchange(ref _polling, 1) == 1)
            return;

        try
        {
            ApiResponse<List<TelemetrySourceDto>>? sources = await _connection.Api.GetTelemetrySourcesAsync().ConfigureAwait(false);
            if (sources is not { Success: true, Data: not null })
                return;

            List<TelemetrySourceDto> list = sources.Data;

            // Whether each module runs: the server's own answer (see OverviewCard.Mark). No answer, no change.
            ApiResponse<List<ProtocolServerStateDto>>? servers = await _connection.Api.GetProtocolServersAsync().ConfigureAwait(false);
            if (servers is not { Success: true, Data: not null })
                return;

            List<ProtocolServerStateDto> running = servers.Data;
            ApiResponse<MetricsResponse>? answer = await _connection.Api.GetTelemetryMetricsAsync().ConfigureAwait(false);
            List<MetricDto> metrics = answer is { Success: true, Data: not null } ? answer.Data.Metrics : new List<MetricDto>();
            Dispatcher.UIThread.Post(() =>
            {
                for (int i = 0; i < Cards.Count; i++)
                    Cards[i].Mark(list, metrics, running);
            });
        }
        finally
        {
            Interlocked.Exchange(ref _polling, 0);
        }
    }
}

/// <summary>
/// One module's card on the Overview page.
/// </summary>
public partial class OverviewCard : ObservableObject
{
    private readonly string? _telemetryName;
    private readonly string? _monitor;
    private readonly string? _settings;
    private readonly DashboardViewModel.PageOpener _open;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(State))]
    [NotifyPropertyChangedFor(nameof(Status))]
    [NotifyPropertyChangedFor(nameof(IsOn))]
    [NotifyPropertyChangedFor(nameof(IsWarning))]
    private bool _isReporting;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasFigure))]
    private string _figure = string.Empty;

    [ObservableProperty]
    private int _series;

    /// <summary>
    /// Initializes a new instance of the <see cref="OverviewCard"/> class.
    /// </summary>
    /// <param name="module">
    /// The module's row on the Modules page, for its name and switch.
    /// </param>
    /// <param name="telemetryName">
    /// The part name it reports under, or null when it has none of its own.
    /// </param>
    /// <param name="monitor">
    /// Key of its monitor page, or null when it has none.
    /// </param>
    /// <param name="settings">
    /// Key of its settings page, or null when it has none of its own.
    /// </param>
    /// <param name="open">
    /// Opens a page as a tab.
    /// </param>
    public OverviewCard(ModuleRow module, string? telemetryName, string? monitor, string? settings, DashboardViewModel.PageOpener open)
    {
        Module = module;
        _telemetryName = telemetryName;
        _monitor = monitor;
        _settings = settings;
        _open = open;
        module.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(ModuleRow.SavedEnabled))
            {
                OnPropertyChanged(nameof(State));
                OnPropertyChanged(nameof(Status));
                OnPropertyChanged(nameof(IsOn));
                OnPropertyChanged(nameof(IsWarning));
                OnPropertyChanged(nameof(IsOff));
                OnPropertyChanged(nameof(ShowMonitor));
                OnPropertyChanged(nameof(ShowSettings));
            }
        };
    }

    /// <summary>
    /// Gets the module's row on the Modules page.
    /// </summary>
    public ModuleRow Module { get; }

    /// <summary>
    /// Gets the module's kind, which gives its icon and colour.
    /// </summary>
    public ItemKind Kind => Module.Key switch
    {
        ModulesViewModel.Tnfs => ItemKind.Tnfs,
        ModulesViewModel.Econet => ItemKind.Econet,
        ModulesViewModel.DriveWire => ItemKind.DriveWire,
        ModulesViewModel.XmsgHub => ItemKind.XmsgHub,
        ModulesViewModel.XmsgNode => ItemKind.XmsgNode,
        ModulesViewModel.CosmosFileServer => ItemKind.CosmosFileServer,
        ModulesViewModel.DialUp => ItemKind.DialUp,

        // RetroFrame has no X.25 icon of its own; the gateway one is the nearest (a switch joins lines).
        ModulesViewModel.X25Switch => ItemKind.Gateway,
        _ => ItemKind.None,
    };

    /// <summary>
    /// Gets the state for the status dot: off, on, or a warning when the switch and what runs differ (on in the
    /// settings but not running, or running although the settings have it off).
    /// </summary>
    /// <remarks>
    /// A module can run with its saved switch off: RetroServer started with --Tnfs:Enabled=true (and the same for every
    /// module) runs it for that run only and leaves the file as it was. Until 2026-12-25 the card said "Off" then, while
    /// the server served (found by LiveServerWindowTests). The COSMOS file server has no part of its own (it reports
    /// as the XMSG node), so a running node says nothing about it and it is never shown as running when it is off.
    /// </remarks>
    public ItemStatus Status => !Module.SavedEnabled
        ? (RunsThoughOff ? ItemStatus.Warning : ItemStatus.Off)
        : IsReporting ? ItemStatus.On : ItemStatus.Warning;

    /// <summary>
    /// Gets a value indicating whether the module runs although its saved switch is off (switched on for one run on
    /// RetroServer's command line).
    /// </summary>
    public bool RunsThoughOff => !Module.SavedEnabled && IsReporting && Module.Key != ModulesViewModel.CosmosFileServer;

    /// <summary>
    /// Gets a value indicating whether the module is on and running.
    /// </summary>
    public bool IsOn => Status == ItemStatus.On;

    /// <summary>
    /// Gets a value indicating whether the module is on in the settings but not running.
    /// </summary>
    public bool IsWarning => Status == ItemStatus.Warning;

    /// <summary>
    /// Gets a value indicating whether the module is switched off in its settings (it may still run for this run only).
    /// The card's buttons follow the switch, as the side panel does: an off module offers "Turn on...".
    /// </summary>
    public bool IsOff => !Module.SavedEnabled;

    /// <summary>
    /// Gets a value indicating whether there is a live figure to show.
    /// </summary>
    public bool HasFigure => Figure.Length != 0;

    /// <summary>
    /// Gets a value indicating whether the card has a monitor button now.
    /// </summary>
    public bool ShowMonitor => _monitor != null && !IsOff;

    /// <summary>
    /// Gets a value indicating whether the card has a settings button now.
    /// </summary>
    public bool ShowSettings => _settings != null && !IsOff;

    /// <summary>
    /// The state of a module that runs although its saved switch is off.
    /// </summary>
    public const string RunningThoughOffText = "Running for this run only: off in its settings";

    /// <summary>
    /// Gets the state in words: off, on and running, on but not running, or running for this run only.
    /// </summary>
    public string State
    {
        get
        {
            if (!Module.SavedEnabled)
                return RunsThoughOff ? RunningThoughOffText : "Off";
            if (Module.Key == ModulesViewModel.CosmosFileServer)
                return IsReporting ? "Running, inside the XMSG node" : "On, but the XMSG node it runs inside is not running";
            return IsReporting ? "Running" : "On, but not running (restart RetroServer?)";
        }
    }

    /// <summary>
    /// Marks the card from what the server says now: whether the module's server runs, and its telemetry.
    /// </summary>
    /// <remarks>
    /// Whether it runs comes from the server's own list of protocol servers (api/v1/server/protocols), never from the
    /// telemetry list: a part stays in the telemetry list after it has stopped, and one that never started can be there
    /// too, so until 2026-12-25 a stopped Econet showed as running (found by LiveServerWindowTests). The COSMOS file
    /// server runs inside the XMSG node, so it runs when the node does.
    /// </remarks>
    /// <param name="sources">
    /// The parts in the telemetry list, for the number of series.
    /// </param>
    /// <param name="metrics">
    /// Every part's metrics, for the live figure.
    /// </param>
    /// <param name="servers">
    /// The protocol servers with whether each runs now.
    /// </param>
    public void Mark(List<TelemetrySourceDto> sources, List<MetricDto> metrics, List<ProtocolServerStateDto> servers)
    {
        Figure = FigureFrom(metrics);
        bool running = false;
        string? server = ServerNameOf(Module.Key);
        for (int i = 0; i < servers.Count; i++)
        {
            if (servers[i].Name == server)
            {
                running = servers[i].Running;
                break;
            }
        }

        IsReporting = running;
        Series = 0;
        for (int i = 0; running && i < sources.Count; i++)
        {
            if (sources[i].Name == _telemetryName)
            {
                Series = sources[i].Series;
                break;
            }
        }
    }

    // The protocol server's name in api/v1/server/protocols (RetroIO's ProtocolServerSwitches names).
    private static string? ServerNameOf(string key) => key switch
    {
        ModulesViewModel.Tnfs => "tnfs",
        ModulesViewModel.Econet => "econet",
        ModulesViewModel.DriveWire => "drivewire",
        ModulesViewModel.XmsgHub => "xmsghub",
        ModulesViewModel.XmsgNode => "xmsgnode",
        ModulesViewModel.CosmosFileServer => "xmsgnode",
        ModulesViewModel.DialUp => "dialup",
        ModulesViewModel.X25Switch => "x25switch",
        _ => null,
    };

    // The module's one live figure, in words; empty while the server does not report it. The names are the ones the
    // servers in RetroIO give their metrics.
    private string FigureFrom(List<MetricDto> metrics)
    {
        (string Name, string One, string Many) figure = Module.Key switch
        {
            ModulesViewModel.Tnfs => ("retroio.tnfs.requests", "request", "requests"),
            ModulesViewModel.Econet => ("retroio.econet.requests", "request", "requests"),
            ModulesViewModel.DriveWire => ("retroio.drivewire.connections.active", "client", "clients"),
            ModulesViewModel.XmsgHub => ("retroio.xmsghub.machines", "machine", "machines"),
            ModulesViewModel.XmsgNode => ("retroio.xmsgnode.programs", "program", "programs"),
            ModulesViewModel.DialUp => ("retroio.dialup.calls.active", "call", "calls"),
            ModulesViewModel.X25Switch => ("retroio.x25switch.calls.active", "call", "calls"),
            _ => (string.Empty, string.Empty, string.Empty),
        };
        for (int i = 0; i < metrics.Count; i++)
        {
            if (metrics[i].Name == figure.Name)
                return $"{metrics[i].Value} {(metrics[i].Value == 1 ? figure.One : figure.Many)}";
        }

        return string.Empty;
    }

    /// <summary>
    /// Opens the module's settings as a tab.
    /// </summary>
    [RelayCommand]
    private void OpenSettings()
    {
        if (_settings != null)
            _open(_settings);
    }

    /// <summary>
    /// Opens the Modules page, where the module is switched on.
    /// </summary>
    [RelayCommand]
    private void TurnOn() => _open("Modules");

    /// <summary>
    /// Opens the module's monitor as a tab.
    /// </summary>
    [RelayCommand]
    private void OpenMonitor()
    {
        if (_monitor != null)
            _open(_monitor);
    }
}
