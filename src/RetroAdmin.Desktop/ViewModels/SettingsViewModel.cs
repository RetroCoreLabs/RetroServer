//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs
// RetroFS -- Accessing yesterday's data with today's standards
//

using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using RetroIO.Management.Contracts;
using RetroAdmin.Desktop.Services;
using RetroAdmin.Desktop.Services.ServerControl;

namespace RetroAdmin.Desktop.ViewModels;

/// <summary>
/// Reads and writes the server's TNFS and Econet settings.
/// </summary>
/// <remarks>
/// This used to read and write tnfs-config.json and econet-config.json directly on the local
/// disk, which only worked because the server was this process. Worse, it wrote the files behind
/// a running server's back, so the settings on screen and the settings in force could disagree
/// until someone restarted it. The settings endpoints are the server's own view of its
/// configuration, and they work whichever machine it is on.
/// </remarks>
public partial class SettingsViewModel : ViewModelBase
{
    private readonly ManagementConnection _connection;

    /// <summary>
    /// The two Econet reply formats.
    /// </summary>
    public IReadOnlyList<string> WireProfiles { get; } = new[] { "LaterFS", "Classic1983" };

    // The on/off switches in tnfs-config.json and econet-config.json.

    [ObservableProperty]
    private bool _tnfsEnabled = true;

    [ObservableProperty]
    private bool _econetEnabled = true;

    /// <summary>
    /// The server's version text the BBC sees; empty for none.
    /// </summary>
    [ObservableProperty]
    private string _econetVersionString = string.Empty;

    [ObservableProperty]
    private int _econetStationByte = 3;

    [ObservableProperty]
    private string _econetWireProfile = "LaterFS";

    /// <summary>
    /// Machines with another reply format, one per line (see <see cref="SettingsLines"/>).
    /// </summary>
    [ObservableProperty]
    private string _econetWireOverrides = string.Empty;

    /// <summary>
    /// The disc chosen in the disc grid.
    /// </summary>
    [ObservableProperty]
    private EconetDiscRow? _selectedEconetDisc;

    /// <summary>
    /// Gets the discs from their own storage, one row each, with the server's state and problem.
    /// </summary>
    public ObservableCollection<EconetDiscRow> EconetDiscRows { get; } = new ObservableCollection<EconetDiscRow>();

    /// <summary>
    /// Gets the disc names, to pick the default disc from.
    /// </summary>
    public ObservableCollection<string> EconetDiscNames { get; } = new ObservableCollection<string>();

    /// <summary>
    /// Gets or sets the default disc as picked in the list of discs. A null from the list (it writes one while its items
    /// are refilled) is not taken: it would blank the default disc.
    /// </summary>
    public string? EconetDefaultDiscChoice
    {
        get => EconetDiscNames.Contains(EconetDiscName) ? EconetDiscName : null;
        set
        {
            if (value != null && value != EconetDiscName)
            {
                EconetDiscName = value;
            }
        }
    }

    partial void OnEconetDiscNameChanged(string value)
    {
        OnPropertyChanged(nameof(EconetDefaultDiscChoice));
    }

    /// <summary>
    /// Gets a value indicating whether there is a disc list (the default is then picked from it).
    /// </summary>
    public bool HasEconetDiscs => EconetDiscRows.Count != 0;

    /// <summary>
    /// Gets or sets how the page opens a form; the view sets it to a blocking window. Unset, no form opens.
    /// </summary>
    public ShowFormHandler? ShowForm { get; set; }

    /// <summary>
    /// Gets or sets how the page asks before a removal; the view sets it to a blocking window. Unset, nothing is removed.
    /// </summary>
    public ConfirmRemoveHandler? ConfirmRemove { get; set; }

    [ObservableProperty]
    private string _tnfsRootDirectory = string.Empty;

    [ObservableProperty]
    private int _udpPort = 16384;

    [ObservableProperty]
    private int _tcpPort = 16384;

    [ObservableProperty]
    private bool _enableUdp = true;

    [ObservableProperty]
    private bool _enableTcp = true;

    // TNFS limits, in tnfs-config.json (defaults are the reference daemon's).

    [ObservableProperty]
    private int _tnfsMaxTcpConnections = 4096;

    [ObservableProperty]
    private int _tnfsMaxSessions = 4096;

    [ObservableProperty]
    private int _tnfsMaxSessionsPerIp = 4096;

    [ObservableProperty]
    private int _tnfsSessionTimeoutSeconds = 600;

    /// <summary>
    /// Address ranges allowed to use TNFS, one per line; empty = every address.
    /// </summary>
    [ObservableProperty]
    private string _tnfsAllowedAddresses = string.Empty;

    /// <summary>
    /// Addresses TNFS listens on over UDP, one per line (0.0.0.0 = every address, 127.0.0.1 = this computer only).
    /// </summary>
    [ObservableProperty]
    private string _tnfsUdpBindAddresses = "0.0.0.0";

    /// <summary>
    /// Addresses TNFS listens on over TCP, one per line (0.0.0.0 = every address, 127.0.0.1 = this computer only).
    /// </summary>
    [ObservableProperty]
    private string _tnfsTcpBindAddresses = "0.0.0.0";

    /// <summary>
    /// Whether a machine may mount without a user name; such mounts are read-only.
    /// </summary>
    [ObservableProperty]
    private bool _tnfsAllowAnonymous = true;

    [ObservableProperty]
    private string _econetRootDirectory = string.Empty;

    [ObservableProperty]
    private string _econetDiscName = "RetroSrv";

    /// <summary>
    /// Whether a BBC may manage the Econet file server remotely (Econet function 60h). Off by default.
    /// </summary>
    [ObservableProperty]
    private bool _econetRemoteManagement;

    [ObservableProperty]
    private int _econetUdpPort = 32768;

    [ObservableProperty]
    private int _econetNet = 1;

    [ObservableProperty]
    private int _econetStation = 254;

    [ObservableProperty]
    private bool _econetEnableUdp = true;

    [ObservableProperty]
    private string _statusMessage = string.Empty;

    /// <summary>
    /// Gets the module this page edits.
    /// </summary>
    public SettingsSection Section { get; }

    /// <summary>
    /// Gets a value indicating whether the TNFS card is shown.
    /// </summary>
    public bool ShowTnfs => Section == SettingsSection.Tnfs;

    /// <summary>
    /// Gets a value indicating whether the Econet card is shown.
    /// </summary>
    public bool ShowEconet => Section == SettingsSection.Econet;

    /// <summary>
    /// Gets the page heading.
    /// </summary>
    public string Heading => ShowTnfs ? "TNFS Settings" : "Econet Settings";

    /// <summary>
    /// True when this connection mode can restart the server.
    /// </summary>
    /// <remarks>
    /// Bound by the view so the restart button disables against a remote server.
    /// </remarks>
    public bool CanRestartServer => _connection.Lifecycle.SupportsLifecycleControl;

    /// <summary>
    /// Creates the view model and loads the current settings.
    /// </summary>
    /// <param name="connection">
    /// Connection to the server being managed.
    /// </param>
    /// <param name="section">
    /// Which module this page edits: TNFS or Econet. Each has its own tab.
    /// </param>
    public SettingsViewModel(ManagementConnection connection, SettingsSection section)
    {
        _connection = connection;
        Section = section;
        _ = LoadSettingsAsync();
    }

    /// <summary>
    /// Reads both settings groups from the server.
    /// </summary>
    /// <returns>
    /// A task that completes once both have been read.
    /// </returns>
    [RelayCommand]
    private async Task LoadSettingsAsync()
    {
        if (!_connection.IsAuthenticated)
        {
            _connection.RaiseError("Not connected.");
            return;
        }

        ApiResponse<TnfsSettingsDto>? tnfs = await _connection.Api.GetTnfsSettingsAsync();

        if (tnfs is { Success: true, Data: not null })
        {
            TnfsEnabled = tnfs.Data.Enabled;
            TnfsRootDirectory = tnfs.Data.RootPath;
            UdpPort = tnfs.Data.UdpPort;
            TcpPort = tnfs.Data.TcpPort;
            EnableUdp = tnfs.Data.UdpEnabled;
            EnableTcp = tnfs.Data.TcpEnabled;
            TnfsMaxTcpConnections = tnfs.Data.MaxConnections;
            TnfsMaxSessions = tnfs.Data.MaxSessions;
            TnfsMaxSessionsPerIp = tnfs.Data.MaxSessionsPerIP;
            TnfsSessionTimeoutSeconds = tnfs.Data.SessionTimeoutSeconds;
            TnfsAllowedAddresses = SettingsLines.FormatAddressRanges(tnfs.Data.AllowedAddresses);
            TnfsUdpBindAddresses = SettingsLines.FormatAddressRanges(tnfs.Data.UdpBindAddresses);
            TnfsTcpBindAddresses = SettingsLines.FormatAddressRanges(tnfs.Data.TcpBindAddresses);
            TnfsAllowAnonymous = tnfs.Data.AllowAnonymous;
        }
        else
        {
            _connection.RaiseError(tnfs?.Error?.Message ?? "Could not read TNFS settings.");
        }

        ApiResponse<EconetSettingsDto>? econet = await _connection.Api.GetEconetSettingsAsync();

        if (econet is { Success: true, Data: not null })
        {
            EconetRootDirectory = econet.Data.RootPath;
            EconetDiscName = econet.Data.DiscName;
            EconetUdpPort = econet.Data.UdpPort;
            EconetNet = econet.Data.Net;
            EconetStation = econet.Data.Station;
            EconetEnableUdp = econet.Data.UdpEnabled;
            EconetRemoteManagement = econet.Data.RemoteManagement;
            EconetEnabled = econet.Data.Enabled;
            EconetVersionString = econet.Data.VersionString ?? string.Empty;
            EconetStationByte = econet.Data.AunStationOctetIndex;
            EconetWireProfile = econet.Data.WireProfile;
            EconetWireOverrides = SettingsLines.FormatOverrides(econet.Data.WireProfileOverrides);
            FillDiscs(econet.Data.Discs, econet.Data.DiscName);
        }
        else
        {
            _connection.RaiseError(econet?.Error?.Message ?? "Could not read Econet settings.");
        }
    }

    /// <summary>
    /// Writes both settings groups back to the server.
    /// </summary>
    /// <returns>
    /// A task that completes once both have been written.
    /// </returns>
    [RelayCommand]
    private async Task SaveSettingsAsync()
    {
        if (!_connection.IsAuthenticated)
        {
            _connection.RaiseError("Not connected.");
            return;
        }

        // Read the list box before anything is sent, so a typing mistake saves nothing. The discs come from the grid.
        List<EconetWireProfileOverrideDto> overrides = new List<EconetWireProfileOverrideDto>();
        List<EconetDiscDto> discs = DiscList(null, null);
        string? problem = SettingsLines.ParseOverrides(EconetWireOverrides, overrides);
        if (problem != null)
        {
            _connection.RaiseError(problem);
            return;
        }

        // Only this page's module is saved: the other module may be open in its own tab with newer values. The on/off
        // switch is sent as null (keep): it belongs to the Modules page, and a value read when this tab opened could
        // undo a change made there since.
        if (ShowTnfs)
        {
            ApiResponse<TnfsSettingsDto>? tnfs = await _connection.Api.UpdateTnfsSettingsAsync(
                new UpdateTnfsSettingsRequest
                {
                    Enabled = null,
                    RootPath = TnfsRootDirectory,
                    UdpPort = UdpPort,
                    TcpPort = TcpPort,
                    UdpEnabled = EnableUdp,
                    TcpEnabled = EnableTcp,
                    MaxConnections = TnfsMaxTcpConnections,
                    MaxSessions = TnfsMaxSessions,
                    MaxSessionsPerIP = TnfsMaxSessionsPerIp,
                    SessionTimeoutSeconds = TnfsSessionTimeoutSeconds,
                    AllowedAddresses = SettingsLines.ParseAddressRanges(TnfsAllowedAddresses),
                    UdpBindAddresses = SettingsLines.ParseAddressRanges(TnfsUdpBindAddresses),
                    TcpBindAddresses = SettingsLines.ParseAddressRanges(TnfsTcpBindAddresses),
                    AllowAnonymous = TnfsAllowAnonymous,
                });

            if (tnfs is not { Success: true })
            {
                _connection.RaiseError(tnfs?.Error?.Message ?? "Could not save TNFS settings.");
                return;
            }
        }

        if (ShowEconet)
        {

            ApiResponse<EconetSettingsDto>? econet = await _connection.Api.UpdateEconetSettingsAsync(
                new UpdateEconetSettingsRequest
                {
                    RootPath = EconetRootDirectory,
                    DiscName = EconetDiscName,
                    UdpPort = EconetUdpPort,
                    Net = (byte)EconetNet,
                    Station = (byte)EconetStation,
                    UdpEnabled = EconetEnableUdp,
                    RemoteManagement = EconetRemoteManagement,
                    Enabled = null,
                    // Empty text is sent as empty (not null, which would mean "keep").
                    VersionString = EconetVersionString,
                    AunStationOctetIndex = (byte)EconetStationByte,
                    WireProfile = EconetWireProfile,
                    WireProfileOverrides = overrides,
                    Discs = discs
                });

            if (econet is not { Success: true })
            {
                _connection.RaiseError(econet?.Error?.Message ?? "Could not save Econet settings.");
                return;
            }
        }

        StatusMessage = CanRestartServer
            ? "Settings saved. Restart the server to apply them."
            : "Settings saved. They apply when the server is next restarted.";
    }

    /// <summary>
    /// Opens the form for a new disc.
    /// </summary>
    /// <returns>
    /// A task that completes when the form is closed.
    /// </returns>
    [RelayCommand]
    private async Task AddEconetDiscAsync()
    {
        ShowFormHandler? show = ShowForm;
        if (show == null)
        {
            return;
        }

        int next = 0;
        for (int i = 0; i < EconetDiscRows.Count; i++)
        {
            next = System.Math.Max(next, EconetDiscRows[i].Number + 1);
        }

        EconetDiscFormViewModel form = new EconetDiscFormViewModel(null, await VolumeIdsAsync(), next);
        if (await show(form, "Add an Econet disc", "Create", () => SaveDiscsAsync(form, null)))
        {
            StatusMessage = "Disc " + form.DiscName.Trim() + " added. It is used when RetroServer next starts.";
        }
    }

    /// <summary>
    /// Opens the form for a disc, filled in.
    /// </summary>
    /// <param name="row">
    /// The disc; null means the one chosen in the grid.
    /// </param>
    /// <returns>
    /// A task that completes when the form is closed.
    /// </returns>
    [RelayCommand]
    private async Task EditEconetDiscAsync(EconetDiscRow? row)
    {
        row ??= SelectedEconetDisc;
        ShowFormHandler? show = ShowForm;
        if (row == null || show == null)
        {
            return;
        }

        EconetDiscFormViewModel form = new EconetDiscFormViewModel(row.Dto, await VolumeIdsAsync(), row.Number);
        if (await show(form, "Change the disc " + row.Name, "Save", () => SaveDiscsAsync(form, row)))
        {
            StatusMessage = "Disc " + form.DiscName.Trim() + " saved. It is used when RetroServer next starts.";
        }
    }

    /// <summary>
    /// Asks, then removes a disc.
    /// </summary>
    /// <param name="row">
    /// The disc; null means the one chosen in the grid.
    /// </param>
    /// <returns>
    /// A task that completes when the server has answered, or the question was answered with Keep.
    /// </returns>
    [RelayCommand]
    private async Task RemoveEconetDiscAsync(EconetDiscRow? row)
    {
        row ??= SelectedEconetDisc;
        ConfirmRemoveHandler? confirm = ConfirmRemove;
        if (row == null || confirm == null)
        {
            return;
        }

        if (!await confirm(
            "Remove the disc " + row.Name + "?",
            "The disc is taken out of the Econet disc list. Its files are not deleted.",
            "Remove"))
        {
            return;
        }

        string? problem = await SaveDiscsAsync(null, row);
        if (problem != null)
        {
            _connection.RaiseError(problem);
            return;
        }

        StatusMessage = "Disc " + row.Name + " removed. It is used when RetroServer next starts.";
    }

    // The disc list with one disc added, changed (form and editing) or removed (no form, editing), saved at once with the
    // default disc; null when it worked. The default disc follows a rename, and moves to the first disc when it was
    // removed or when this is the first disc, so a save never names a default that is not one of the discs.
    private async Task<string?> SaveDiscsAsync(EconetDiscFormViewModel? form, EconetDiscRow? editing)
    {
        string? wrong = form?.Check();
        if (wrong != null)
        {
            return wrong;
        }

        if (!_connection.IsAuthenticated)
        {
            return "Not connected.";
        }

        List<EconetDiscDto> discs = DiscList(form?.ToDto(), editing);
        string defaultDisc = EconetDiscName;
        if (editing != null && editing.IsDefault)
        {
            defaultDisc = form != null ? form.DiscName.Trim() : string.Empty;
        }

        bool listed = false;
        for (int i = 0; i < discs.Count; i++)
        {
            listed |= string.Equals(discs[i].AcornName, defaultDisc, System.StringComparison.OrdinalIgnoreCase);
        }

        if (!listed && discs.Count != 0)
        {
            defaultDisc = discs[0].AcornName;
        }

        if (defaultDisc.Length == 0)
        {
            defaultDisc = EconetDiscName.Length != 0 ? EconetDiscName : "RetroSrv";
        }

        ApiResponse<EconetSettingsDto>? response = await _connection.Api.UpdateEconetSettingsAsync(
            new UpdateEconetSettingsRequest { DiscName = defaultDisc, Discs = discs });
        if (response is not { Success: true, Data: not null })
        {
            return response?.Error?.Message ?? "Could not save the Econet discs.";
        }

        EconetDiscName = response.Data.DiscName;
        FillDiscs(response.Data.Discs, response.Data.DiscName);
        return null;
    }

    // The discs in the grid as the server takes them, with one replaced (or, with no replacement, removed) and a new one
    // added at the end.
    private List<EconetDiscDto> DiscList(EconetDiscDto? replacement, EconetDiscRow? editing)
    {
        List<EconetDiscDto> discs = new List<EconetDiscDto>();
        for (int i = 0; i < EconetDiscRows.Count; i++)
        {
            if (!ReferenceEquals(EconetDiscRows[i], editing))
            {
                discs.Add(EconetDiscRows[i].Dto);
            }
            else if (replacement != null)
            {
                discs.Add(replacement);
            }
        }

        if (editing == null && replacement != null)
        {
            discs.Add(replacement);
        }

        return discs;
    }

    // The ids of the mounted volumes, for the disc form's list; empty when they cannot be read.
    private async Task<List<string>> VolumeIdsAsync()
    {
        List<string> ids = new List<string>();
        ApiResponse<List<MountDto>>? mounts = await _connection.Api.GetMountsAsync();
        if (mounts is { Success: true, Data: not null })
        {
            for (int i = 0; i < mounts.Data.Count; i++)
            {
                ids.Add(mounts.Data[i].VolumeId);
            }
        }

        return ids;
    }

    private void FillDiscs(List<EconetDiscDto> discs, string defaultDisc)
    {
        string? chosen = SelectedEconetDisc?.Name;
        EconetDiscRows.Clear();
        EconetDiscNames.Clear();
        for (int i = 0; i < discs.Count; i++)
        {
            EconetDiscRow row = new EconetDiscRow(discs[i], string.Equals(discs[i].AcornName, defaultDisc, System.StringComparison.OrdinalIgnoreCase));
            EconetDiscRows.Add(row);
            EconetDiscNames.Add(row.Name);
            if (row.Name == chosen)
            {
                SelectedEconetDisc = row;
            }
        }

        // Set after the names are in the list, so the default-disc list shows it.
        EconetDiscName = defaultDisc;
        OnPropertyChanged(nameof(EconetDefaultDiscChoice));
        OnPropertyChanged(nameof(HasEconetDiscs));
    }

    /// <summary>
    /// Stops and starts the server so new settings take effect.
    /// </summary>
    /// <returns>
    /// A task that completes once the restart has been attempted.
    /// </returns>
    [RelayCommand]
    private async Task RestartServer()
    {
        if (!CanRestartServer)
        {
            // A remote server is not ours to restart. The button should already be disabled;
            // this is the guard behind it.
            _connection.RaiseError(_connection.Lifecycle.Description + " cannot be restarted from here.");
            return;
        }

        StatusMessage = "Stopping server...";

        ServerControlResult stop = await _connection.Lifecycle.StopAsync();

        if (!stop.Succeeded)
        {
            _connection.RaiseError(stop.Message);
            return;
        }

        StatusMessage = "Starting server...";

        ServerControlResult start = await _connection.Lifecycle.StartAsync();
        if (start.Succeeded)
            StatusMessage = start.Message;
        else
            _connection.RaiseError(start.Message);
    }
}

/// <summary>
/// Which module a <see cref="SettingsViewModel"/> page edits.
/// </summary>
public enum SettingsSection
{
    /// <summary>
    /// The TNFS server's settings.
    /// </summary>
    Tnfs,

    /// <summary>
    /// The Econet file server's settings.
    /// </summary>
    Econet,
}
