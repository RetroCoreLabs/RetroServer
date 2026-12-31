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

    /// <summary>
    /// The kinds of storage the file server can serve from (the same list the server checks against).
    /// </summary>
    public IReadOnlyList<string> FileServerProviders { get; } = new[] { "native", "tnfs" };

    /// <summary>
    /// The two ways an HDLC line over TCP can be set up (the same list the server checks against).
    /// </summary>
    public IReadOnlyList<string> HdlcTcpModes { get; } = new[] { "tcp_client", "tcp_server" };

    /// <summary>
    /// The serial speeds the server accepts; always 8 data bits, no parity, 1 stop bit.
    /// </summary>
    public IReadOnlyList<int> SerialSpeeds { get; } = new[] { 9600, 19200, 38400, 57600, 115200, 230400, 460800, 921600 };

    /// <summary>
    /// Gets a value indicating whether a host is asked for: only when RetroServer connects out over TCP.
    /// </summary>
    public bool ShowsHdlcHost => string.Equals(HdlcTcpMode, "tcp_client", System.StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Gets the server's explanation of how one ND machine on several links is handled.
    /// </summary>
    public string LinksHelp { get; } = DescribeLinks();

    /// <summary>
    /// The levels a program log line can be kept from (the same list the server checks against).
    /// </summary>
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
    /// Ticked: the node joins the COSMOS Ethernet hub. The three ways to reach the ND machine are switched on
    /// independently, any number at once, all to the same machine.
    /// </summary>
    [ObservableProperty]
    private bool _ethernetEnabled = true;

    /// <summary>
    /// Ticked: the node uses an HDLC line carried over TCP.
    /// </summary>
    [ObservableProperty]
    private bool _hdlcTcpEnabled;

    /// <summary>
    /// Ticked: the node uses an HDLC line on a serial port.
    /// </summary>
    [ObservableProperty]
    private bool _hdlcSerialEnabled;

    /// <summary>
    /// How the HDLC line over TCP is set up: tcp_client (RetroServer connects out) or tcp_server (it waits on 127.0.0.1).
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowsHdlcHost))]
    private string _hdlcTcpMode = "tcp_client";

    [ObservableProperty]
    private string _hdlcHost = "127.0.0.1";

    [ObservableProperty]
    private int _hdlcPort = 10362;

    /// <summary>
    /// Whether the node tells an HDLC peer it has restarted, so the peer counts from 0 again (on by default).
    /// </summary>
    [ObservableProperty]
    private bool _hdlcAnnounceRestart = true;

    /// <summary>
    /// The telnet port of the login console; 0 = no console.
    /// </summary>
    [ObservableProperty]
    private int _consolePort;

    /// <summary>
    /// The address the login console listens on.
    /// </summary>
    [ObservableProperty]
    private string _consoleBindAddress = "127.0.0.1";

    /// <summary>
    /// How many console users may be connected at once, 1 to 64.
    /// </summary>
    [ObservableProperty]
    private int _consoleMaxUsers = 8;

    /// <summary>
    /// How many HDLC lines may call the node at once when it waits (tcp_server), 1 to 256; each line is one machine.
    /// </summary>
    [ObservableProperty]
    private int _hdlcMaxLines = 16;

    /// <summary>
    /// How many seconds a line that called the node has to bring its link up before it is closed, 1 to 3600.
    /// </summary>
    [ObservableProperty]
    private int _hdlcIdleSeconds = 60;

    /// <summary>
    /// Machines reached through a neighbour, as machine:neighbour pairs separated by commas (102:100). Empty for none.
    /// </summary>
    [ObservableProperty]
    private string _reachedThrough = string.Empty;

    /// <summary>
    /// Names for other machines, as name:machine pairs separated by commas (D102:102, ARCHIVE:102). Empty for none.
    /// </summary>
    /// <remarks>
    /// The console's connect command looks a name up here and puts that name in the connect letter, as real
    /// SINTRAN does with names set by DEF-REMOTE. A machine with no name here is called D and its number.
    /// </remarks>
    [ObservableProperty]
    private string _remoteNames = string.Empty;

    /// <summary>
    /// The list of HDLC lines over TCP: "in MACHINE" (the machine dials in) and "out MACHINE HOST:PORT" (the node dials
    /// out), separated by commas, each optionally ending with its link security (plain, tls, tls:PIN). Empty for none.
    /// </summary>
    [ObservableProperty]
    private string _hdlcLinks = string.Empty;

    /// <summary>
    /// The address the HDLC listener of the dial-in lines listens on; 127.0.0.1 is this computer only.
    /// </summary>
    [ObservableProperty]
    private string _hdlcBindAddress = "127.0.0.1";

    /// <summary>
    /// The user this node logs in as on its TLS dial-out lines (a user on the far server). Empty for no login.
    /// </summary>
    [ObservableProperty]
    private string _hdlcLoginUser = string.Empty;

    /// <summary>
    /// Says whether a password for the dial-out login is stored. The password itself is never sent back.
    /// </summary>
    [ObservableProperty]
    private string _hdlcLoginPasswordState = string.Empty;

    /// <summary>
    /// A new password for the dial-out login typed in; left empty, the stored one is kept.
    /// </summary>
    [ObservableProperty]
    private string _newHdlcLoginPasswordText = string.Empty;

    /// <summary>
    /// Ticked: the stored dial-out login password is removed on save.
    /// </summary>
    [ObservableProperty]
    private bool _removeHdlcLoginPassword;

    /// <summary>
    /// The node's TLS certificate with its private key (a .pfx file). Empty for none.
    /// </summary>
    [ObservableProperty]
    private string _tlsCertificatePath = string.Empty;

    /// <summary>
    /// Says whether a password for the certificate file is stored. The password itself is never sent back.
    /// </summary>
    [ObservableProperty]
    private string _tlsCertificatePasswordState = string.Empty;

    /// <summary>
    /// A new password for the certificate file typed in; left empty, the stored one is kept.
    /// </summary>
    [ObservableProperty]
    private string _newTlsCertificatePasswordText = string.Empty;

    /// <summary>
    /// Ticked: the stored certificate password is removed on save.
    /// </summary>
    [ObservableProperty]
    private bool _removeTlsCertificatePassword;

    /// <summary>
    /// Ticked: the port XMSG programs connect to speaks TLS with the certificate above.
    /// </summary>
    [ObservableProperty]
    private bool _programTlsEnabled;

    [ObservableProperty]
    private string _serialPort = string.Empty;

    [ObservableProperty]
    private int _serialSpeed = 115200;

    /// <summary>
    /// Ticked: every frame sent or received on any link is written to a log file.
    /// </summary>
    [ObservableProperty]
    private bool _frameLogEnabled;

    /// <summary>
    /// The frame log file. Empty means xmsg-frames.log in the node's state folder; a relative path is inside that folder.
    /// </summary>
    [ObservableProperty]
    private string _frameLogPath = string.Empty;

    /// <summary>
    /// How big one frame log file may grow before the next one is started, in bytes.
    /// </summary>
    [ObservableProperty]
    private long _frameLogMaxBytes = 10485760;

    /// <summary>
    /// How many frame log files are kept, 1 to 100.
    /// </summary>
    [ObservableProperty]
    private int _frameLogFiles = 3;

    [ObservableProperty]
    private string _programBindAddress = "127.0.0.1";

    [ObservableProperty]
    private int _programPort = 5011;

    [ObservableProperty]
    private string _tokenState = string.Empty;

    /// <summary>
    /// A new token typed in; left empty, the stored one is kept.
    /// </summary>
    [ObservableProperty]
    private string _newToken = string.Empty;

    /// <summary>
    /// Ticked: the stored token is removed on save.
    /// </summary>
    [ObservableProperty]
    private bool _removeToken;

    [ObservableProperty]
    private string _programLogMinimum = "Information";

    [ObservableProperty]
    private string _motd = string.Empty;

    /// <summary>
    /// Ticked: the node serves files as the COSMOS file server (*FA-SERVER).
    /// </summary>
    [ObservableProperty]
    private bool _fileServerEnabled;

    /// <summary>
    /// The kind of storage: native (a folder on the server machine) or tnfs.
    /// </summary>
    [ObservableProperty]
    private string _fileServerProvider = "native";

    /// <summary>
    /// Where the files are: a folder, or tnfs://host:port/path.
    /// </summary>
    [ObservableProperty]
    private string _fileServerUri = string.Empty;

    /// <summary>
    /// A mounts.json volume to serve instead; filled in, the kind and place above are not sent.
    /// </summary>
    [ObservableProperty]
    private string _fileServerMountRef = string.Empty;

    /// <summary>
    /// Where packed images and Norsk Data archive images are unpacked once and kept; empty means the server's own folder.
    /// </summary>
    [ObservableProperty]
    private string _imageCacheFolder = string.Empty;

    [ObservableProperty]
    private string _settingsMessage = string.Empty;

    /// <summary>
    /// Creates the page and starts the first load.
    /// </summary>
    /// <param name="connection">
    /// Connection to the server being managed.
    /// </param>
    public XmsgNodeSettingsViewModel(ManagementConnection connection)
    {
        _connection = connection;
        _ = LoadSettingsAsync();
    }

    /// <summary>
    /// Reads the settings from the server.
    /// </summary>
    /// <returns>
    /// A task that completes when the fields are filled.
    /// </returns>
    [RelayCommand]
    private async Task LoadSettingsAsync()
    {
        if (!_connection.IsAuthenticated)
        {
            _connection.RaiseError("Not connected.");
            return;
        }

        ApiResponse<XmsgNodeSettingsDto>? response = await _connection.Api.GetXmsgNodeSettingsAsync();
        if (response is not { Success: true, Data: not null })
        {
            _connection.RaiseError(response?.Error?.Message ?? "Could not read the XMSG node settings from the server.");
            return;
        }

        Fill(response.Data);
        SettingsMessage = string.Empty;
    }

    /// <summary>
    /// Saves the settings; the server checks them and writes xmsgnode-config.json.
    /// </summary>
    /// <returns>
    /// A task that completes when the server has answered.
    /// </returns>
    [RelayCommand]
    private async Task SaveSettingsAsync()
    {
        if (!_connection.IsAuthenticated)
        {
            _connection.RaiseError("Not connected.");
            return;
        }

        // The on/off switch belongs to the Modules page: send the server's current value, not the
        // one read when this tab opened, so a change made there since is not undone.
        ApiResponse<XmsgNodeSettingsDto>? now = await _connection.Api.GetXmsgNodeSettingsAsync();
        if (now is not { Success: true, Data: not null })
        {
            _connection.RaiseError(now?.Error?.Message ?? "Could not read the current settings from the server.");
            return;
        }

        Enabled = now.Data.Enabled;
        FileServerEnabled = now.Data.FileServerEnabled;
        ApiResponse<XmsgNodeSettingsDto>? response = await _connection.Api.UpdateXmsgNodeSettingsAsync(new XmsgNodeSettingsDto
        {
            Enabled = Enabled,
            SystemNumber = SystemNumber,
            PeerSystemNumber = PeerSystemNumber,
            Ethernet = Ethernet,
            EthernetEnabled = EthernetEnabled,
            HdlcTcpEnabled = HdlcTcpEnabled,
            HdlcSerialEnabled = HdlcSerialEnabled,
            HdlcTcpMode = HdlcTcpMode,
            HdlcHost = string.IsNullOrWhiteSpace(HdlcHost) ? null : HdlcHost.Trim(),
            HdlcPort = HdlcPort,
            HdlcMaxLines = HdlcMaxLines,
            HdlcIdleSeconds = HdlcIdleSeconds,
            HdlcAnnounceRestart = HdlcAnnounceRestart,
            ReachedThrough = ReachedThrough.Trim(),
            RemoteNames = RemoteNames.Trim(),
            HdlcLinks = HdlcLinks.Trim(),
            HdlcBindAddress = HdlcBindAddress.Trim(),
            // Empty removes the stored login user and the stored certificate path (the server's rule).
            HdlcLoginUser = HdlcLoginUser.Trim(),
            TlsCertificatePath = TlsCertificatePath.Trim(),
            // The server's rule for both passwords: null keeps the stored one, empty removes it.
            NewHdlcLoginPassword = RemoveHdlcLoginPassword ? string.Empty : (NewHdlcLoginPasswordText.Length == 0 ? null : NewHdlcLoginPasswordText),
            NewTlsCertificatePassword = RemoveTlsCertificatePassword ? string.Empty : (NewTlsCertificatePasswordText.Length == 0 ? null : NewTlsCertificatePasswordText),
            ProgramTlsEnabled = ProgramTlsEnabled,
            // Empty removes the stored port name (the server's rule).
            SerialPort = SerialPort.Trim(),
            SerialSpeed = SerialSpeed,
            FrameLogEnabled = FrameLogEnabled,
            FrameLogPath = FrameLogPath,
            FrameLogMaxBytes = FrameLogMaxBytes,
            FrameLogFiles = FrameLogFiles,
            ProgramBindAddress = ProgramBindAddress,
            ProgramPort = ProgramPort,
            ConsolePort = ConsolePort,
            ConsoleBindAddress = ConsoleBindAddress.Trim(),
            ConsoleMaxUsers = ConsoleMaxUsers,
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
            _connection.RaiseError(response?.Error?.Message ?? "Could not save the XMSG node settings.");
            return;
        }

        Fill(response.Data);
        SettingsMessage = "Saved. Restart RetroServer to use them.";
    }

    // The server's help text for the links. The three switches share it word for word apart from their first
    // sentence, so one is shown, not all three.
    private static string DescribeLinks()
    {
        System.Reflection.PropertyInfo? property = typeof(XmsgNodeSettingsDto).GetProperty(nameof(XmsgNodeSettingsDto.HdlcTcpEnabled));
        System.ComponentModel.DescriptionAttribute? d = property == null
            ? null
            : System.Reflection.CustomAttributeExtensions.GetCustomAttribute<System.ComponentModel.DescriptionAttribute>(property);
        string text = d?.Description ?? string.Empty;

        // Drop the first sentence, which is about the TCP line alone.
        int dot = text.IndexOf(". ", System.StringComparison.Ordinal);
        return dot < 0 ? text : text.Substring(dot + 2);
    }

    private void Fill(XmsgNodeSettingsDto s)
    {
        Enabled = s.Enabled;
        SystemNumber = s.SystemNumber;
        PeerSystemNumber = s.PeerSystemNumber;
        Ethernet = s.Ethernet;
        EthernetEnabled = s.EthernetEnabled ?? false;
        HdlcTcpEnabled = s.HdlcTcpEnabled ?? false;
        HdlcSerialEnabled = s.HdlcSerialEnabled ?? false;
        HdlcTcpMode = string.IsNullOrEmpty(s.HdlcTcpMode) ? "tcp_client" : s.HdlcTcpMode;
        HdlcHost = s.HdlcHost ?? "127.0.0.1";
        HdlcPort = s.HdlcPort == 0 ? 10362 : s.HdlcPort;
        HdlcMaxLines = s.HdlcMaxLines == 0 ? 16 : s.HdlcMaxLines;
        HdlcIdleSeconds = s.HdlcIdleSeconds == 0 ? 60 : s.HdlcIdleSeconds;
        HdlcAnnounceRestart = s.HdlcAnnounceRestart ?? true;
        ReachedThrough = s.ReachedThrough ?? string.Empty;
        RemoteNames = s.RemoteNames ?? string.Empty;
        HdlcLinks = s.HdlcLinks ?? string.Empty;
        HdlcBindAddress = string.IsNullOrEmpty(s.HdlcBindAddress) ? "127.0.0.1" : s.HdlcBindAddress;
        HdlcLoginUser = s.HdlcLoginUser ?? string.Empty;
        HdlcLoginPasswordState = s.HdlcLoginPasswordSet ? "A password is set." : "No password is set.";
        NewHdlcLoginPasswordText = string.Empty;
        RemoveHdlcLoginPassword = false;
        TlsCertificatePath = s.TlsCertificatePath ?? string.Empty;
        TlsCertificatePasswordState = s.TlsCertificatePasswordSet ? "A password is set." : "No password is set.";
        NewTlsCertificatePasswordText = string.Empty;
        RemoveTlsCertificatePassword = false;
        ProgramTlsEnabled = s.ProgramTlsEnabled ?? false;
        SerialPort = s.SerialPort ?? string.Empty;
        SerialSpeed = s.SerialSpeed == 0 ? 115200 : s.SerialSpeed;
        FrameLogEnabled = s.FrameLogEnabled ?? false;
        FrameLogPath = s.FrameLogPath ?? string.Empty;
        FrameLogMaxBytes = s.FrameLogMaxBytes == 0 ? 10485760 : s.FrameLogMaxBytes;
        FrameLogFiles = s.FrameLogFiles == 0 ? 3 : s.FrameLogFiles;
        ProgramBindAddress = s.ProgramBindAddress;
        ProgramPort = s.ProgramPort;
        ConsolePort = s.ConsolePort ?? 0;
        ConsoleBindAddress = string.IsNullOrEmpty(s.ConsoleBindAddress) ? "127.0.0.1" : s.ConsoleBindAddress;
        ConsoleMaxUsers = s.ConsoleMaxUsers is int max && max > 0 ? max : 8;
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
