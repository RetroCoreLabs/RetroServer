//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs
// RetroFS -- Accessing yesterday's data with today's standards
//

using System.Collections.Generic;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using RetroIO.Management.Contracts;
using RetroAdmin.Desktop.Services.ServerControl;

namespace RetroAdmin.Desktop.ViewModels;

/// <summary>
/// RetroServer's own XMSG node: every key of xmsgnode-config.json. Read at start, so a change applies after
/// RetroServer restarts. The program token is never shown; the page only says whether one is set.
/// </summary>
public partial class XmsgNodeSettingsViewModel : ViewModelBase
{
    private readonly ManagementConnection _connection;

    /// <summary>The kinds of storage the file server can serve from (the same list the server checks against).</summary>
    public IReadOnlyList<string> FileServerProviders { get; } = new[] { "native", "tnfs" };

    /// <summary>The ways the node can reach the ND machine (the same list the server checks against).</summary>
    public IReadOnlyList<string> Links { get; } = new[] { "ethernet", "hdlc" };

    /// <summary>The ways an HDLC line can be carried (the same list the server checks against).</summary>
    public IReadOnlyList<string> HdlcModes { get; } = new[] { "tcp_client", "tcp_server", "serial" };

    /// <summary>The serial speeds the server accepts; always 8 data bits, no parity, 1 stop bit.</summary>
    public IReadOnlyList<int> SerialSpeeds { get; } = new[] { 9600, 19200, 38400, 57600, 115200, 230400, 460800, 921600 };

    /// <summary>Gets a value indicating whether the node joins the Ethernet hub.</summary>
    public bool IsEthernet => !IsHdlc;

    /// <summary>Gets a value indicating whether the node uses one HDLC line.</summary>
    public bool IsHdlc => string.Equals(Link, "hdlc", System.StringComparison.OrdinalIgnoreCase);

    /// <summary>Gets a value indicating whether the HDLC line runs over a serial port.</summary>
    public bool IsSerial => IsHdlc && string.Equals(HdlcMode, "serial", System.StringComparison.OrdinalIgnoreCase);

    /// <summary>Gets a value indicating whether a host is asked for: only when RetroServer connects out over TCP.</summary>
    public bool ShowsHdlcHost => IsHdlc && string.Equals(HdlcMode, "tcp_client", System.StringComparison.OrdinalIgnoreCase);

    /// <summary>Gets a value indicating whether a TCP port is asked for: connecting out, or waiting on 127.0.0.1.</summary>
    public bool ShowsHdlcPort => IsHdlc && !IsSerial;

    /// <summary>The levels a program log line can be kept from (the same list the server checks against).</summary>
    public IReadOnlyList<string> LogLevels { get; } = new[] { "Trace", "Debug", "Information", "Warning", "Error", "Critical", "None" };

    [ObservableProperty]
    private bool _enabled;

    [ObservableProperty]
    private int _systemNumber;

    [ObservableProperty]
    private int _peerSystemNumber;

    [ObservableProperty]
    private string _ethernet = string.Empty;

    /// <summary>
    /// How the node reaches the ND machine: ethernet (the hub) or hdlc (one HDLC line). RetroIO c19823f.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsEthernet), nameof(IsHdlc), nameof(ShowsHdlcHost), nameof(ShowsHdlcPort), nameof(IsSerial))]
    private string _link = "ethernet";

    /// <summary>
    /// How the HDLC line is carried: tcp_client, tcp_server or serial.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowsHdlcHost), nameof(ShowsHdlcPort), nameof(IsSerial))]
    private string _hdlcMode = "tcp_client";

    [ObservableProperty]
    private string _hdlcHost = "127.0.0.1";

    [ObservableProperty]
    private int _hdlcPort = 10362;

    [ObservableProperty]
    private string _serialPort = string.Empty;

    [ObservableProperty]
    private int _serialSpeed = 115200;

    [ObservableProperty]
    private string _programBindAddress = "127.0.0.1";

    [ObservableProperty]
    private int _programPort = 5011;

    [ObservableProperty]
    private string _tokenState = string.Empty;

    /// <summary>A new token typed in; left empty, the stored one is kept.</summary>
    [ObservableProperty]
    private string _newToken = string.Empty;

    /// <summary>Ticked: the stored token is removed on save.</summary>
    [ObservableProperty]
    private bool _removeToken;

    [ObservableProperty]
    private string _programLogMinimum = "Information";

    [ObservableProperty]
    private string _motd = string.Empty;

    /// <summary>Ticked: the node serves files as the COSMOS file server (*FA-SERVER).</summary>
    [ObservableProperty]
    private bool _fileServerEnabled;

    /// <summary>The kind of storage: native (a folder on the server machine) or tnfs.</summary>
    [ObservableProperty]
    private string _fileServerProvider = "native";

    /// <summary>Where the files are: a folder, or tnfs://host:port/path.</summary>
    [ObservableProperty]
    private string _fileServerUri = string.Empty;

    /// <summary>A mounts.json volume to serve instead; filled in, the kind and place above are not sent.</summary>
    [ObservableProperty]
    private string _fileServerMountRef = string.Empty;

    /// <summary>
    /// Where packed images and Norsk Data archive images are unpacked once and kept; empty means the server's own folder.
    /// </summary>
    [ObservableProperty]
    private string _imageCacheFolder = string.Empty;

    [ObservableProperty]
    private string _settingsMessage = string.Empty;

    /// <summary>Creates the page and starts the first load.</summary>
    /// <param name="connection">Connection to the server being managed.</param>
    public XmsgNodeSettingsViewModel(ManagementConnection connection)
    {
        _connection = connection;
        _ = LoadSettingsAsync();
    }

    /// <summary>Reads the settings from the server.</summary>
    /// <returns>A task that completes when the fields are filled.</returns>
    [RelayCommand]
    private async Task LoadSettingsAsync()
    {
        if (!_connection.IsAuthenticated)
        {
            SettingsMessage = "Not connected.";
            return;
        }

        ApiResponse<XmsgNodeSettingsDto>? response = await _connection.Api.GetXmsgNodeSettingsAsync();
        if (response is not { Success: true, Data: not null })
        {
            SettingsMessage = response?.Error?.Message ?? "Could not read the XMSG node settings from the server.";
            return;
        }

        Fill(response.Data);
        SettingsMessage = string.Empty;
    }

    /// <summary>Saves the settings; the server checks them and writes xmsgnode-config.json.</summary>
    /// <returns>A task that completes when the server has answered.</returns>
    [RelayCommand]
    private async Task SaveSettingsAsync()
    {
        if (!_connection.IsAuthenticated)
        {
            SettingsMessage = "Not connected.";
            return;
        }

        ApiResponse<XmsgNodeSettingsDto>? response = await _connection.Api.UpdateXmsgNodeSettingsAsync(new XmsgNodeSettingsDto
        {
            Enabled = Enabled,
            SystemNumber = SystemNumber,
            PeerSystemNumber = PeerSystemNumber,
            Ethernet = Ethernet,
            Link = Link,
            HdlcMode = HdlcMode,
            HdlcHost = string.IsNullOrWhiteSpace(HdlcHost) ? null : HdlcHost.Trim(),
            HdlcPort = HdlcPort,
            // Empty removes the stored port name (the server's rule).
            SerialPort = SerialPort.Trim(),
            SerialSpeed = SerialSpeed,
            ProgramBindAddress = ProgramBindAddress,
            ProgramPort = ProgramPort,
            // The server's rule: null keeps the stored token, empty removes it.
            NewProgramToken = RemoveToken ? string.Empty : (NewToken.Length == 0 ? null : NewToken),
            ProgramLogMinimum = ProgramLogMinimum,
            Motd = string.IsNullOrWhiteSpace(Motd) ? null : Motd,
            FileServerEnabled = FileServerEnabled,
            // A mount reference replaces the inline kind and place; the server refuses both at once.
            FileServerMountRef = string.IsNullOrWhiteSpace(FileServerMountRef) ? null : FileServerMountRef.Trim(),
            ImageCacheFolder = string.IsNullOrWhiteSpace(ImageCacheFolder) ? null : ImageCacheFolder.Trim(),
            FileServerProvider = string.IsNullOrWhiteSpace(FileServerMountRef) && !string.IsNullOrWhiteSpace(FileServerUri) ? FileServerProvider : null,
            FileServerUri = string.IsNullOrWhiteSpace(FileServerMountRef) && !string.IsNullOrWhiteSpace(FileServerUri) ? FileServerUri.Trim() : null,
        });

        if (response is not { Success: true, Data: not null })
        {
            SettingsMessage = response?.Error?.Message ?? "Could not save the XMSG node settings.";
            return;
        }

        Fill(response.Data);
        SettingsMessage = "Saved. Restart RetroServer to use them.";
    }

    private void Fill(XmsgNodeSettingsDto s)
    {
        Enabled = s.Enabled;
        SystemNumber = s.SystemNumber;
        PeerSystemNumber = s.PeerSystemNumber;
        Ethernet = s.Ethernet;
        Link = string.IsNullOrEmpty(s.Link) ? "ethernet" : s.Link;
        HdlcMode = string.IsNullOrEmpty(s.HdlcMode) ? "tcp_client" : s.HdlcMode;
        HdlcHost = s.HdlcHost ?? "127.0.0.1";
        HdlcPort = s.HdlcPort == 0 ? 10362 : s.HdlcPort;
        SerialPort = s.SerialPort ?? string.Empty;
        SerialSpeed = s.SerialSpeed == 0 ? 115200 : s.SerialSpeed;
        ProgramBindAddress = s.ProgramBindAddress;
        ProgramPort = s.ProgramPort;
        TokenState = s.ProgramTokenSet
            ? "A token is set: programs must give it to connect."
            : "No token is set: any program that can reach the port may connect.";
        NewToken = string.Empty;
        RemoveToken = false;
        ProgramLogMinimum = s.ProgramLogMinimum;
        Motd = s.Motd ?? string.Empty;
        FileServerEnabled = s.FileServerEnabled;
        FileServerProvider = s.FileServerProvider ?? "native";
        FileServerUri = s.FileServerUri ?? string.Empty;
        FileServerMountRef = s.FileServerMountRef ?? string.Empty;
        ImageCacheFolder = s.ImageCacheFolder ?? string.Empty;
    }
}
