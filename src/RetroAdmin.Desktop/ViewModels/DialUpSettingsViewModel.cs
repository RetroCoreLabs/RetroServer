//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs
// RetroFS -- Accessing yesterday's data with today's standards
//

using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using RetroIO.Management.Contracts;
using RetroAdmin.Desktop.Services.ServerControl;

namespace RetroAdmin.Desktop.ViewModels;

/// <summary>
/// The dial-up settings page: every key of dialup-config.json. The server reads the file at start, so a change applies
/// after RetroServer restarts.
/// </summary>
/// <remarks>
/// Until 2026-12-02 dial-up had no page at all; the management calls came from RetroIO that day (commit d9cfaf8).
/// The server refuses a port outside 1 to 65535, a bad address, fewer than 1 call, a bad network and a prefix length
/// outside 8 to 27; its message is shown in the red strip.
/// </remarks>
public partial class DialUpSettingsViewModel : ViewModelBase
{
    private readonly ManagementConnection _connection;

    // Kept only to send back: the on/off switch belongs to the Modules page.
    private bool _enabled;

    [ObservableProperty]
    private int _port;

    [ObservableProperty]
    private string _bindAddress = string.Empty;

    [ObservableProperty]
    private int _maxCalls;

    [ObservableProperty]
    private string _network = string.Empty;

    [ObservableProperty]
    private int _prefixLength;

    [ObservableProperty]
    private string _greeting = string.Empty;

    [ObservableProperty]
    private string _settingsMessage = string.Empty;

    /// <summary>
    /// Initializes a new instance of the <see cref="DialUpSettingsViewModel"/> class and starts the first read.
    /// </summary>
    /// <param name="connection">
    /// Connection to the server being managed.
    /// </param>
    public DialUpSettingsViewModel(ManagementConnection connection)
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

        ApiResponse<DialUpSettingsDto>? response = await _connection.Api.GetDialUpSettingsAsync();
        if (response is not { Success: true, Data: not null })
        {
            _connection.RaiseError(response?.Error?.Message ?? "Could not read the dial-up settings from the server.");
            return;
        }

        Fill(response.Data);
        SettingsMessage = string.Empty;
    }

    /// <summary>
    /// Saves the settings; the server checks them and writes dialup-config.json.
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

        // The save writes every field, the on/off switch too. That switch belongs to the Modules page: send the
        // server's current value, not the one read when this tab opened.
        ApiResponse<DialUpSettingsDto>? now = await _connection.Api.GetDialUpSettingsAsync();
        if (now is not { Success: true, Data: not null })
        {
            _connection.RaiseError(now?.Error?.Message ?? "Could not read the current settings from the server.");
            return;
        }

        _enabled = now.Data.Enabled;
        ApiResponse<DialUpSettingsDto>? response = await _connection.Api.UpdateDialUpSettingsAsync(new DialUpSettingsDto
        {
            Enabled = _enabled,
            Port = Port,
            BindAddress = BindAddress.Trim(),
            MaxCalls = MaxCalls,
            Network = Network.Trim(),
            PrefixLength = PrefixLength,
            Greeting = Greeting,
        });

        if (response is not { Success: true, Data: not null })
        {
            _connection.RaiseError(response?.Error?.Message ?? "Could not save the dial-up settings.");
            return;
        }

        Fill(response.Data);
        SettingsMessage = "Saved. Restart RetroServer to use them.";
    }

    private void Fill(DialUpSettingsDto s)
    {
        _enabled = s.Enabled;
        Port = s.Port;
        BindAddress = s.BindAddress;
        MaxCalls = s.MaxCalls;
        Network = s.Network;
        PrefixLength = s.PrefixLength;
        Greeting = s.Greeting;
    }
}
