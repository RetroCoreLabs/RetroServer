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
using RetroAdmin.Desktop.Services.ServerControl;

namespace RetroAdmin.Desktop.ViewModels;

/// <summary>
/// The Modules page: one on/off switch for every module RetroServer can run, saved together with Save, undone with
/// Cancel.
/// </summary>
/// <remarks>
/// Each switch is a field of that module's own settings on the server; there is no separate "modules" setting.
///  - TNFS and Econet take a partial save, so only the switch is sent.
///  - The XMSG hub, the XMSG node and DriveWire take their whole settings block, so it is read, the switch changed and
///    the block sent back. The COSMOS file server is a switch inside the XMSG node's block.
///  - Dial-up takes its whole settings block too.
/// The server starts or stops a module as soon as its switch is saved, without a restart (RetroIO's
/// ProtocolServerSwitches). A module that cannot start makes the save fail with the reason, and the page shows it.
/// </remarks>
public partial class ModulesViewModel : ViewModelBase
{
    /// <summary>
    /// Key of the TNFS module.
    /// </summary>
    public const string Tnfs = "TNFS";

    /// <summary>
    /// Key of the Econet module.
    /// </summary>
    public const string Econet = "Econet";

    /// <summary>
    /// Key of the DriveWire module.
    /// </summary>
    public const string DriveWire = "DriveWire";

    /// <summary>
    /// Key of the XMSG hub module.
    /// </summary>
    public const string XmsgHub = "XmsgHub";

    /// <summary>
    /// Key of the XMSG node module.
    /// </summary>
    public const string XmsgNode = "XmsgNode";

    /// <summary>
    /// Key of the COSMOS file server module (today a part of the XMSG node).
    /// </summary>
    public const string CosmosFileServer = "CosmosFileServer";

    /// <summary>
    /// Key of the dial-up module.
    /// </summary>
    public const string DialUp = "DialUp";

    /// <summary>
    /// Key of the X.25 switch module.
    /// </summary>
    public const string X25Switch = "X25Switch";

    private readonly ManagementConnection _connection;

    // The last blocks read, sent back with only the switch changed.
    private XmsgHubSettingsDto? _hub;
    private XmsgNodeSettingsDto? _node;
    private DriveWireSettingsDto? _driveWire;
    private DialUpSettingsDto? _dialUp;
    private X25SwitchSettingsDto? _x25;

    [ObservableProperty]
    private string _settingsMessage = string.Empty;

    /// <summary>
    /// Initializes a new instance of the <see cref="ModulesViewModel"/> class and starts the first read.
    /// </summary>
    /// <param name="connection">
    /// Connection to the server being managed.
    /// </param>
    public ModulesViewModel(ManagementConnection connection)
    {
        _connection = connection;
        Modules.Add(new ModuleRow(Tnfs, "TNFS", "TNFS file server for 8-bit machines over the network."));
        Modules.Add(new ModuleRow(Econet, "Econet", "Acorn Econet file server over AUN (BBC Micro, Master)."));
        Modules.Add(new ModuleRow(DriveWire, "DriveWire", "DriveWire disk server for the Tandy Color Computer."));
        Modules.Add(new ModuleRow(XmsgHub, "XMSG hub", "The Norsk Data COSMOS Ethernet that ND machines and nodes join."));
        Modules.Add(new ModuleRow(XmsgNode, "XMSG node", "RetroServer as a Norsk Data XMSG machine on the hub or an HDLC line."));
        Modules.Add(new ModuleRow(CosmosFileServer, "COSMOS file server", "Serves files to ND machines as *FA-SERVER. Runs inside the XMSG node, so needs it on."));
        Modules.Add(new ModuleRow(DialUp, "Dial-up", "Dial-up internet for old machines with a modem."));
        Modules.Add(new ModuleRow(X25Switch, "X.25 switch", "An X.25 packet switch: lines to old machines and other switches, calls routed between them. Switched on for the first time, it gets a configuration file with no ports yet; add ports on its Settings page."));
        _ = LoadAsync();
    }

    /// <summary>
    /// The modules have been saved; the side panel shows the pages of those now on.
    /// </summary>
    /// <param name="on">
    /// Keys of the modules switched on.
    /// </param>
    public delegate void ModulesSaved(IReadOnlyCollection<string> on);

    /// <summary>
    /// Raised after a save the server accepted, and after the first read.
    /// </summary>
    public event ModulesSaved? Saved;

    /// <summary>
    /// Gets every module, in the order shown.
    /// </summary>
    public ObservableCollection<ModuleRow> Modules { get; } = new ObservableCollection<ModuleRow>();

    /// <summary>
    /// Gets the keys of the modules switched on as last read or saved.
    /// </summary>
    /// <returns>
    /// The keys.
    /// </returns>
    public List<string> SavedOn()
    {
        List<string> on = new List<string>();
        for (int i = 0; i < Modules.Count; i++)
        {
            if (Modules[i].SavedEnabled)
                on.Add(Modules[i].Key);
        }

        return on;
    }

    /// <summary>
    /// Reads every module's switch from the server.
    /// </summary>
    /// <returns>
    /// A task that completes when every switch is read.
    /// </returns>
    [RelayCommand]
    private async Task LoadAsync()
    {
        if (!_connection.IsAuthenticated)
        {
            _connection.RaiseError("Not connected.");
            return;
        }

        ApiResponse<TnfsSettingsDto>? tnfs = await _connection.Api.GetTnfsSettingsAsync();
        ApiResponse<EconetSettingsDto>? econet = await _connection.Api.GetEconetSettingsAsync();
        ApiResponse<DriveWireSettingsDto>? driveWire = await _connection.Api.GetDriveWireSettingsAsync();
        ApiResponse<XmsgHubSettingsDto>? hub = await _connection.Api.GetXmsgHubSettingsAsync();
        ApiResponse<XmsgNodeSettingsDto>? node = await _connection.Api.GetXmsgNodeSettingsAsync();
        ApiResponse<DialUpSettingsDto>? dialUp = await _connection.Api.GetDialUpSettingsAsync();
        ApiResponse<X25SwitchSettingsDto>? x25 = await _connection.Api.GetX25SwitchSettingsAsync();
        if (tnfs is not { Success: true, Data: not null } || econet is not { Success: true, Data: not null }
            || driveWire is not { Success: true, Data: not null } || hub is not { Success: true, Data: not null }
            || node is not { Success: true, Data: not null } || dialUp is not { Success: true, Data: not null }
            || x25 is not { Success: true, Data: not null })
        {
            _connection.RaiseError("Could not read the module switches from the server.");
            return;
        }

        _driveWire = driveWire.Data;
        _hub = hub.Data;
        _node = node.Data;
        _dialUp = dialUp.Data;
        _x25 = x25.Data;
        Find(Tnfs).Read(tnfs.Data.Enabled);
        Find(Econet).Read(econet.Data.Enabled);
        Find(DriveWire).Read(driveWire.Data.Enabled);
        Find(XmsgHub).Read(hub.Data.Enabled);
        Find(XmsgNode).Read(node.Data.Enabled);
        Find(CosmosFileServer).Read(node.Data.FileServerEnabled);
        Find(DialUp).Read(dialUp.Data.Enabled);
        Find(X25Switch).Read(x25.Data.Enabled);
        await ReadRunStatesAsync();
        SettingsMessage = string.Empty;
        Saved?.Invoke(SavedOn());
    }

    /// <summary>
    /// Sends every changed switch to the server.
    /// </summary>
    /// <returns>
    /// A task that completes when the server has answered every change.
    /// </returns>
    [RelayCommand]
    private async Task SaveAsync()
    {
        if (!_connection.IsAuthenticated || _hub == null || _node == null || _driveWire == null || _dialUp == null || _x25 == null)
        {
            _connection.RaiseError("Not connected.");
            return;
        }

        // The line from the last save goes at once: left standing, it said "Saved" while this save was still being sent
        // and the server had not started or stopped anything yet (found by LiveServerWindowTests, whose wait
        // for the line ended before the dial-up server had been switched on).
        SettingsMessage = "Saving...";
        ModuleRow fa = Find(CosmosFileServer);
        ModuleRow node = Find(XmsgNode);
        if (fa.Enabled && fa.IsChanged && !node.Enabled)
        {
            // The COSMOS file server runs inside the XMSG node, so switching it on switches the node on with it
            // (a file server switched on must really serve). The node's switch shows it before the save.
            node.Enabled = true;
        }
        else if (fa.Enabled && !node.Enabled)
        {
            // The node switched off while the file server stays on: the file server cannot run without it.
            SettingsMessage = string.Empty;
            _connection.RaiseError("The COSMOS file server runs inside the XMSG node: switch the XMSG node on too, or the file server off.");
            return;
        }

        string? failed = null;
        ModuleRow row = Find(Tnfs);
        if (row.IsChanged)
        {
            ApiResponse<TnfsSettingsDto>? r = await _connection.Api.UpdateTnfsSettingsAsync(new UpdateTnfsSettingsRequest { Enabled = row.Enabled });
            failed ??= Accept(row, r is { Success: true }, r?.Error?.Message);
        }

        row = Find(Econet);
        if (row.IsChanged)
        {
            ApiResponse<EconetSettingsDto>? r = await _connection.Api.UpdateEconetSettingsAsync(new UpdateEconetSettingsRequest { Enabled = row.Enabled });
            failed ??= Accept(row, r is { Success: true }, r?.Error?.Message);
        }

        // The blocks below are saved whole, so each is read again just before it is sent: the copy read when this page
        // opened may be old by now (the module's own Settings page, another RetroAdmin or the API may have saved since),
        // and sending it back wrote those changes over with the old values. Found by LiveServerWindowTests:
        // the XMSG node's system numbers, set after the page opened, went back to 0 on the next switch.
        row = Find(DriveWire);
        if (row.IsChanged)
        {
            ApiResponse<DriveWireSettingsDto>? now = await _connection.Api.GetDriveWireSettingsAsync();
            _driveWire = now is { Success: true, Data: not null } ? now.Data : null;
            ApiResponse<DriveWireSettingsDto>? r = null;
            if (_driveWire != null)
            {
                _driveWire.Enabled = row.Enabled;
                r = await _connection.Api.UpdateDriveWireSettingsAsync(_driveWire);
            }

            failed ??= Accept(row, r is { Success: true }, r?.Error?.Message ?? now?.Error?.Message);
        }

        row = Find(XmsgHub);
        if (row.IsChanged)
        {
            ApiResponse<XmsgHubSettingsDto>? now = await _connection.Api.GetXmsgHubSettingsAsync();
            _hub = now is { Success: true, Data: not null } ? now.Data : null;
            ApiResponse<XmsgHubSettingsDto>? r = null;
            if (_hub != null)
            {
                _hub.Enabled = row.Enabled;
                r = await _connection.Api.UpdateXmsgHubSettingsAsync(_hub);
            }

            failed ??= Accept(row, r is { Success: true }, r?.Error?.Message ?? now?.Error?.Message);
        }

        // The node and its file server are one settings block: one save carries both switches.
        row = Find(XmsgNode);
        if (row.IsChanged || fa.IsChanged)
        {
            ApiResponse<XmsgNodeSettingsDto>? now = await _connection.Api.GetXmsgNodeSettingsAsync();
            _node = now is { Success: true, Data: not null } ? now.Data : null;
            ApiResponse<XmsgNodeSettingsDto>? r = null;
            if (_node != null)
            {
                _node.Enabled = row.Enabled;
                _node.FileServerEnabled = fa.Enabled;
                r = await _connection.Api.UpdateXmsgNodeSettingsAsync(_node);
            }

            bool ok = r is { Success: true };
            failed ??= Accept(row, ok, r?.Error?.Message ?? now?.Error?.Message);
            failed ??= Accept(fa, ok, r?.Error?.Message ?? now?.Error?.Message);
        }

        row = Find(DialUp);
        if (row.IsChanged)
        {
            ApiResponse<DialUpSettingsDto>? now = await _connection.Api.GetDialUpSettingsAsync();
            _dialUp = now is { Success: true, Data: not null } ? now.Data : null;
            ApiResponse<DialUpSettingsDto>? r = null;
            if (_dialUp != null)
            {
                _dialUp.Enabled = row.Enabled;
                r = await _connection.Api.UpdateDialUpSettingsAsync(_dialUp);
            }

            failed ??= Accept(row, r is { Success: true }, r?.Error?.Message ?? now?.Error?.Message);
        }

        row = Find(X25Switch);
        if (row.IsChanged)
        {
            ApiResponse<X25SwitchSettingsDto>? now = await _connection.Api.GetX25SwitchSettingsAsync();
            _x25 = now is { Success: true, Data: not null } ? now.Data : null;
            ApiResponse<X25SwitchSettingsDto>? r = null;
            if (_x25 != null)
            {
                _x25.Enabled = row.Enabled;
                r = await _connection.Api.UpdateX25SwitchSettingsAsync(_x25);
            }

            failed ??= Accept(row, r is { Success: true }, r?.Error?.Message ?? now?.Error?.Message);
        }

        // Each row says how its module runs: read again now, as the save has just started or stopped some of them (a row
        // kept the word from before the save, "Stopped" beside a module switched on and running).
        await ReadRunStatesAsync();
        if (failed != null)
        {
            SettingsMessage = string.Empty;
            _connection.RaiseError(failed);
            return;
        }

        // The server starts or stops each module as soon as its switch is saved, with no server restart.
        SettingsMessage = "Saved. Each module is started or stopped now.";
        Saved?.Invoke(SavedOn());
    }

    /// <summary>
    /// Puts every switch back as last read or saved.
    /// </summary>
    /// <summary>
    /// Gets or sets how the page asks "restart now?" before a restart; set by the view so the question is a real window
    /// owned by RetroAdmin's. Null: no restart is done.
    /// </summary>
    public RestartQuestion? ConfirmRestart { get; set; }

    /// <summary>
    /// Asks, then stops and starts one module on the server with the settings saved now (api/v1/server/protocols/
    /// {name}/restart), and shows how it went on the module's row.
    /// </summary>
    /// <param name="row">
    /// The module.
    /// </param>
    /// <returns>
    /// A task that completes when the server has answered.
    /// </returns>
    [RelayCommand]
    private async Task RestartAsync(ModuleRow? row)
    {
        if (row?.ServerName == null || !_connection.IsAuthenticated)
            return;

        RestartQuestion? ask = ConfirmRestart;
        if (ask == null || !await ask(
            $"Restart {row.Name} now?",
            $"{row.Name} stops and starts again with the settings saved now. Machines and users connected to it are cut off; the rest of RetroServer keeps running.",
            "Restart"))
            return;

        ApiResponse<ProtocolServerStateDto>? answer = await _connection.Api.RestartProtocolAsync(row.ServerName);
        if (answer is { Success: true, Data: not null })
        {
            row.ShowRunState(answer.Data.State, answer.Data.FailureReason);
            SettingsMessage = row.Name + " restarted.";
        }
        else
        {
            // The row first, then the line: the line stood alone for a moment while the row still said Running.
            await ReadRunStatesAsync();
            SettingsMessage = row.Name + " did not start again: " + (answer?.Error?.Message ?? "the server did not answer.");
        }
    }

    // Each row's run state as the server has it now (Running, Stopped, Failed with the reason).
    private async Task ReadRunStatesAsync()
    {
        ApiResponse<List<ProtocolServerStateDto>>? servers = await _connection.Api.GetProtocolServersAsync();
        if (servers is not { Success: true, Data: not null })
            return;

        for (int i = 0; i < Modules.Count; i++)
        {
            for (int j = 0; j < servers.Data.Count; j++)
            {
                if (servers.Data[j].Name == Modules[i].ServerName && Modules[i].Key != CosmosFileServer)
                {
                    Modules[i].ShowRunState(servers.Data[j].State, servers.Data[j].FailureReason);
                    break;
                }
            }
        }
    }

    [RelayCommand]
    private void Cancel()
    {
        for (int i = 0; i < Modules.Count; i++)
            Modules[i].Enabled = Modules[i].SavedEnabled;
        SettingsMessage = string.Empty;
    }

    // A save the server accepted makes the switch the saved state; a refusal leaves it changed and names it.
    private static string? Accept(ModuleRow row, bool ok, string? error)
    {
        if (!ok)
            return row.Name + ": " + (error ?? "the server refused the change.");

        row.SavedEnabled = row.Enabled;
        return null;
    }

    private ModuleRow Find(string key)
    {
        for (int i = 0; i < Modules.Count; i++)
        {
            if (Modules[i].Key == key)
                return Modules[i];
        }

        throw new KeyNotFoundException(key);
    }
}

/// <summary>
/// One module on the Modules page: its switch, and whether it differs from what the server has.
/// </summary>
public partial class ModuleRow : ObservableObject
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsChanged))]
    private bool _enabled;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsChanged))]
    [NotifyPropertyChangedFor(nameof(CanRestart))]
    private bool _savedEnabled;

    /// <summary>
    /// Initializes a new instance of the <see cref="ModuleRow"/> class.
    /// </summary>
    /// <param name="key">
    /// The module's key.
    /// </param>
    /// <param name="name">
    /// The name shown.
    /// </param>
    /// <param name="description">
    /// One line on what the module does.
    /// </param>
    public ModuleRow(string key, string name, string description)
    {
        Key = key;
        Name = name;
        Description = description;
    }

    /// <summary>
    /// Gets the module's key.
    /// </summary>
    public string Key { get; }

    /// <summary>
    /// Gets the name shown.
    /// </summary>
    public string Name { get; }

    /// <summary>
    /// Gets one line on what the module does.
    /// </summary>
    public string Description { get; }

    /// <summary>
    /// Gets or sets a value indicating whether the switch can be changed here.
    /// </summary>
    public bool CanChange { get; init; } = true;

    /// <summary>
    /// Gets or sets a note shown under the description, or empty.
    /// </summary>
    public string Note { get; init; } = string.Empty;

    /// <summary>
    /// Gets a value indicating whether the note is shown.
    /// </summary>
    public bool HasNote => Note.Length != 0;

    /// <summary>
    /// Gets a value indicating whether the switch differs from what the server has.
    /// </summary>
    public bool IsChanged => Enabled != SavedEnabled;

    /// <summary>
    /// Gets the module's name in api/v1/server/protocols, or null when it has no switch of its own there.
    /// </summary>
    public string? ServerName => Key switch
    {
        ModulesViewModel.Tnfs => "tnfs",
        ModulesViewModel.Econet => "econet",
        ModulesViewModel.DriveWire => "drivewire",
        ModulesViewModel.XmsgHub => "xmsghub",
        ModulesViewModel.XmsgNode => "xmsgnode",
        ModulesViewModel.DialUp => "dialup",
        ModulesViewModel.X25Switch => "x25switch",

        // The COSMOS file server runs inside the XMSG node; it is restarted with the node.
        _ => null,
    };

    /// <summary>
    /// Gets how the module runs now, in words: "Running", "Stopped", or "Failed: " and the reason.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasFailed))]
    [NotifyPropertyChangedFor(nameof(HasRunState))]
    private string _runState = string.Empty;

    /// <summary>
    /// Gets a value indicating whether the module's last start failed.
    /// </summary>
    public bool HasFailed => RunState.StartsWith("Failed", System.StringComparison.Ordinal);

    /// <summary>
    /// Gets a value indicating whether the run state is known.
    /// </summary>
    public bool HasRunState => RunState.Length != 0;

    /// <summary>
    /// Gets a value indicating whether the module can be restarted: it has a switch on the server and is on.
    /// </summary>
    public bool CanRestart => ServerName != null && SavedEnabled;

    /// <summary>
    /// Shows the run state the server gave.
    /// </summary>
    /// <param name="state">
    /// Running, Stopped, Starting or Failed.
    /// </param>
    /// <param name="reason">
    /// Why it failed, or empty.
    /// </param>
    public void ShowRunState(string state, string? reason)
    {
        RunState = state == "Failed" && !string.IsNullOrEmpty(reason) ? "Failed: " + reason : state;
    }

    /// <summary>
    /// Sets the switch to what the server has.
    /// </summary>
    /// <param name="on">
    /// Whether the module is on in the server's settings.
    /// </param>
    public void Read(bool on)
    {
        SavedEnabled = on;
        Enabled = on;
    }
}
