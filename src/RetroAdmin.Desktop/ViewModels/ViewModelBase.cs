//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs
// RetroFS -- Accessing yesterday's data with today's standards"
//

using System.ComponentModel;
using System.Reflection;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace RetroAdmin.Desktop.ViewModels;

/// <summary>
/// The base of every page: says whether the page is waiting on the server.
/// </summary>
/// <remarks>
/// The UI style guide asks for a busy marker whenever the app is waiting. Every page talks to the server through its
/// async commands (Save, Reload, Create ...), and each such command knows when it is running. So the page is busy
/// while any of its async commands runs; no page has to set a flag by hand, and a new command is covered by itself.
/// The window shows the marker for the page on screen.
/// </remarks>
public class ViewModelBase : ObservableObject
{
    private bool _watching;
    private int _running;

    /// <summary>
    /// Gets a value indicating whether one of the page's commands is waiting on the server.
    /// </summary>
    public bool IsBusy => _running > 0;

    /// <summary>
    /// Starts following the page's async commands. Called by the window when the page first shows; calling it again
    /// does nothing.
    /// </summary>
    public void WatchCommands()
    {
        if (_watching)
            return;
        _watching = true;

        // Reflection once per page, not on any hot path. The generated command properties make their command on first
        // read, so reading them here is what creates them.
        PropertyInfo[] properties = GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance);
        for (int i = 0; i < properties.Length; i++)
        {
            if (!typeof(IAsyncRelayCommand).IsAssignableFrom(properties[i].PropertyType) || properties[i].GetIndexParameters().Length != 0)
                continue;
            if (properties[i].GetValue(this) is IAsyncRelayCommand command)
            {
                if (command.IsRunning)
                    _running++;
                command.PropertyChanged += OnCommandChanged;
            }
        }

        OnPropertyChanged(nameof(IsBusy));
    }

    private void OnCommandChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(IAsyncRelayCommand.IsRunning) || sender is not IAsyncRelayCommand command)
            return;
        _running += command.IsRunning ? 1 : -1;
        if (_running < 0)
            _running = 0;
        OnPropertyChanged(nameof(IsBusy));
    }
}
