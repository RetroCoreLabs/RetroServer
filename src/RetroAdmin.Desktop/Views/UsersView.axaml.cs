//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs
// RetroFS -- Accessing yesterday's data with today's standards
//

using Avalonia.Controls;
using RetroAdmin.Desktop.ViewModels;

namespace RetroAdmin.Desktop.Views;

/// <summary>
/// The Users and Groups page; everything but opening the create forms is in its view model.
/// </summary>
public partial class UsersView : UserControl
{
    /// <summary>
    /// Initialises the page.
    /// </summary>
    public UsersView()
    {
        InitializeComponent();
        DataContextChanged += (_, _) => Hook();
        AttachedToVisualTree += (_, _) => Hook();
    }

    // The page asks through this, so the forms are blocking windows owned by RetroAdmin's window.
    private void Hook()
    {
        if (DataContext is UsersViewModel vm)
        {
            vm.ShowForm = (form, heading, button, save) => FormHost.ShowAsync(this, form, heading, button, save);
        }
    }
}