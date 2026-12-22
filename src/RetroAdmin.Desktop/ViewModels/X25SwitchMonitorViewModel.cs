//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs
// RetroFS -- Accessing yesterday's data with today's standards
//

using System;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using RetroIO.Management.Contracts;
using RetroAdmin.Desktop.Services.ServerControl;

namespace RetroAdmin.Desktop.ViewModels;

/// <summary>
/// The X.25 switch's monitor page: its ports with their counters, the calls that are up, and its log, read from the
/// running switch every two seconds (api/v1/x25switch/live).
/// </summary>
public partial class X25SwitchMonitorViewModel : ViewModelBase, IDisposable
{
    // The most log lines the page keeps; the oldest go first.
    private const int MaxLogLines = 1000;

    private readonly ManagementConnection _connection;
    private readonly Timer _timer;
    private long _logAfter;
    private int _polling;

    [ObservableProperty]
    private string _state = "Reading...";

    [ObservableProperty]
    private string _details = string.Empty;

    /// <summary>
    /// Initialises the page and starts polling.
    /// </summary>
    /// <param name="connection">
    /// The connection to the server.
    /// </param>
    public X25SwitchMonitorViewModel(ManagementConnection connection)
    {
        _connection = connection;
        _timer = new Timer(_ => _ = PollAsync(), null, TimeSpan.FromMilliseconds(200), TimeSpan.FromSeconds(2));
    }

    /// <summary>
    /// Gets the switch's ports and their counters.
    /// </summary>
    public ObservableCollection<X25PortLiveDto> Ports { get; } = new();

    /// <summary>
    /// Gets the calls and permanent circuits that are up now.
    /// </summary>
    public ObservableCollection<X25CallLiveDto> Calls { get; } = new();

    /// <summary>
    /// Gets the switch's log lines, oldest first.
    /// </summary>
    public ObservableCollection<X25LogLineDto> LogLines { get; } = new();

    /// <summary>
    /// Stops polling.
    /// </summary>
    public void Dispose()
    {
        _timer.Dispose();
        GC.SuppressFinalize(this);
    }

    private async Task PollAsync()
    {
        if (!_connection.IsAuthenticated || Interlocked.Exchange(ref _polling, 1) == 1)
        {
            return;
        }

        try
        {
            ApiResponse<X25SwitchLiveDto>? live = await _connection.Api.GetX25SwitchLiveAsync(_logAfter).ConfigureAwait(false);
            if (live is not { Success: true, Data: not null })
            {
                return;
            }

            X25SwitchLiveDto data = live.Data;
            if (data.Log.Count > 0)
            {
                _logAfter = data.Log[data.Log.Count - 1].Seq;
            }

            Dispatcher.UIThread.Post(() => Show(data));
        }
        finally
        {
            Interlocked.Exchange(ref _polling, 0);
        }
    }

    private void Show(X25SwitchLiveDto data)
    {
        if (!data.Running)
        {
            State = "The switch is not running.";
            Details = string.Empty;
        }
        else
        {
            State = data.Name + " (DNIC " + data.Dnic + ") - running for " + Uptime(data.UptimeSeconds) + ", "
                + Count(data.Calls.Count, "call", "calls") + " up";
            Details = "Telnet console: " + (data.ManagementConsolePort == 0 ? "off" : "port " + data.ManagementConsolePort.ToString(CultureInfo.InvariantCulture))
                + "    Monitoring stream: " + (data.MonitorPort == 0 ? "off" : "port " + data.MonitorPort.ToString(CultureInfo.InvariantCulture));
        }

        Ports.Clear();
        for (int i = 0; i < data.Ports.Count; i++)
        {
            Ports.Add(data.Ports[i]);
        }

        Calls.Clear();
        for (int i = 0; i < data.Calls.Count; i++)
        {
            Calls.Add(data.Calls[i]);
        }

        for (int i = 0; i < data.Log.Count; i++)
        {
            LogLines.Add(data.Log[i]);
        }

        while (LogLines.Count > MaxLogLines)
        {
            LogLines.RemoveAt(0);
        }
    }

    private static string Uptime(long seconds)
    {
        TimeSpan t = TimeSpan.FromSeconds(seconds);
        return t.TotalHours >= 1
            ? ((int)t.TotalHours).ToString(CultureInfo.InvariantCulture) + " h " + t.Minutes.ToString(CultureInfo.InvariantCulture) + " min"
            : t.Minutes.ToString(CultureInfo.InvariantCulture) + " min " + t.Seconds.ToString(CultureInfo.InvariantCulture) + " s";
    }

    private static string Count(int n, string one, string many)
    {
        return n.ToString(CultureInfo.InvariantCulture) + " " + (n == 1 ? one : many);
    }
}
