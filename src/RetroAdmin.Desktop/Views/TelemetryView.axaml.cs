//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs
// RetroFS -- Accessing yesterday's data with today's standards
//

using System;
using Avalonia.Controls;

namespace RetroAdmin.Desktop.Views;

/// <summary>
/// The Telemetry page: every part's metrics and log.
/// </summary>
public partial class TelemetryView : UserControl
{
    /// <summary>
    /// Initialises the page.
    /// </summary>
    public TelemetryView()
    {
        InitializeComponent();
    }

    // No stop when the page leaves the screen: with page tabs the same page comes back when its tab is picked again,
    // so the main window stops it when its tab closes (MainWindowViewModel.PageClosed). Before tabs, leaving the page
    // stopped it here, and every visit made a new one.
}
