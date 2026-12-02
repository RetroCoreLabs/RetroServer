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

namespace RetroAdmin.Desktop.ViewModels;

/// <summary>
/// The Overview page, the first tab, which is always there: which server is managed, and one card per module saying
/// whether it is switched on and whether it is reporting right now, with a button to its monitor.
/// </summary>
/// <remarks>
/// Ronny, 2026-12-02: "maybe start with one all-up monitoring". "Switched on" is the module's switch as the server's
/// settings have it (the Modules page). "Reporting" means the module is among the parts the server's telemetry lists
/// now, polled every two seconds; a module switched on but not reporting is on in the settings but not running, for
/// example before RetroServer has been restarted.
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
            Cards.Add(new OverviewCard(row, TelemetryNameOf(row.Key), MonitorOf(row.Key), open));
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

    /// <inheritdoc/>
    public void Dispose()
    {
        _timer.Dispose();
        GC.SuppressFinalize(this);
    }

    // The part name each module reports under: the TelemetryName constants of the servers in RetroIO. The COSMOS file
    // server runs inside the XMSG node and has no part of its own.
    private static string? TelemetryNameOf(string key) => key switch
    {
        ModulesViewModel.Tnfs => "RetroIO.Tnfs",
        ModulesViewModel.Econet => "RetroIO.Econet",
        ModulesViewModel.DriveWire => "RetroIO.DriveWire",
        ModulesViewModel.XmsgHub => "RetroIO.XmsgHub",
        ModulesViewModel.XmsgNode => "RetroIO.XmsgNode",
        ModulesViewModel.DialUp => "RetroIO.DialUp",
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
            Dispatcher.UIThread.Post(() =>
            {
                for (int i = 0; i < Cards.Count; i++)
                    Cards[i].Mark(list);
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
    private readonly DashboardViewModel.PageOpener _open;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(State))]
    private bool _isReporting;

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
    /// <param name="open">
    /// Opens a page as a tab.
    /// </param>
    public OverviewCard(ModuleRow module, string? telemetryName, string? monitor, DashboardViewModel.PageOpener open)
    {
        Module = module;
        _telemetryName = telemetryName;
        _monitor = monitor;
        _open = open;
        module.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(ModuleRow.SavedEnabled))
                OnPropertyChanged(nameof(State));
        };
    }

    /// <summary>
    /// Gets the module's row on the Modules page.
    /// </summary>
    public ModuleRow Module { get; }

    /// <summary>
    /// Gets a value indicating whether the card has a monitor button.
    /// </summary>
    public bool HasMonitor => _monitor != null;

    /// <summary>
    /// Gets the state in words: off, on and running, or on but not running.
    /// </summary>
    public string State
    {
        get
        {
            if (!Module.SavedEnabled)
                return "Off";
            if (_telemetryName == null)
                return "On (runs inside the XMSG node)";
            return IsReporting ? "Running" : "On, but not running (restart RetroServer?)";
        }
    }

    /// <summary>
    /// Marks the card from the parts the server lists now.
    /// </summary>
    /// <param name="sources">
    /// The parts reporting.
    /// </param>
    public void Mark(List<TelemetrySourceDto> sources)
    {
        for (int i = 0; i < sources.Count; i++)
        {
            if (sources[i].Name == _telemetryName)
            {
                IsReporting = true;
                Series = sources[i].Series;
                return;
            }
        }

        IsReporting = false;
        Series = 0;
    }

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
