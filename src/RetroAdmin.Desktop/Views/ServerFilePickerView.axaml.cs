//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs
// RetroFS -- Accessing yesterday's data with today's standards
//

using Avalonia.Controls;
using Avalonia.Input;
using RetroAdmin.Desktop.ViewModels;

namespace RetroAdmin.Desktop.Views;

/// <summary>
/// The picker for a folder or a disk image on the server computer.
/// </summary>
public partial class ServerFilePickerView : UserControl
{
    /// <summary>
    /// Creates the view.
    /// </summary>
    public ServerFilePickerView()
    {
        InitializeComponent();
    }

    // Double-click opens a folder or takes a file, as in Explorer.
    private void OnEntryDoubleTapped(object? sender, TappedEventArgs e)
    {
        if (DataContext is ServerFilePickerViewModel picker && picker.SelectedEntry is PickerEntryRow entry)
        {
            picker.OpenEntryCommand.Execute(entry);
        }
    }
}
