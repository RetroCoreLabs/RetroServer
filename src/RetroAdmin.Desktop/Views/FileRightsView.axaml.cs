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
/// The Files and Rights page. A double click on a folder opens it; everything else is in the view model.
/// </summary>
public partial class FileRightsView : UserControl
{
    /// <summary>
    /// Initialises the page.
    /// </summary>
    public FileRightsView()
    {
        InitializeComponent();
        AddHandler(DoubleTappedEvent, OnDoubleTapped);
    }

    private void OnDoubleTapped(object? sender, TappedEventArgs e)
    {
        if (DataContext is FileRightsViewModel page && page.SelectedEntry is { IsDirectory: true } entry)
        {
            page.OpenCommand.Execute(entry);
        }
    }
}
