//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs
// RetroFS -- Accessing yesterday's data with today's standards
//

using Avalonia.Controls;

namespace RetroAdmin.Desktop.Views;

/// <summary>
/// RetroAdmin's own settings page; everything is in its view model.
/// </summary>
public partial class AdminSettingsView : UserControl
{
    /// <summary>
    /// Initializes a new instance of the <see cref="AdminSettingsView"/> class.
    /// </summary>
    public AdminSettingsView()
    {
        InitializeComponent();

        // Storage (UI style guide section 17): RetroAdmin's folders, their sizes, and Move home folder. Made here, as
        // the page needs the app's folders, which a XAML line cannot give.
        Tab.Sections.Add(new RetroFrame.Avalonia.Controls.SettingsSection
        {
            Title = "Storage",
            Content = new RetroFrame.Avalonia.Controls.StorageSettings(RetroAdmin.Desktop.Services.ServerControl.SettingsFolder.Folders),
        });
    }
}
