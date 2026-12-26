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
/// The TNFS or Econet settings page; everything but opening the disc form and the remove question is in its view model.
/// </summary>
public partial class SettingsView : UserControl
{
    /// <summary>
    /// Initializes a new instance of the <see cref="SettingsView"/> class.
    /// </summary>
    public SettingsView()
    {
        InitializeComponent();
        DataContextChanged += (_, _) => Hook();
        AttachedToVisualTree += (_, _) => Hook();
    }

    // The view model asks through these, so the disc form and the question are real blocking windows owned by
    // RetroAdmin's window.
    private void Hook()
    {
        if (DataContext is SettingsViewModel vm)
        {
            vm.ShowForm = (form, heading, button, save) => FormHost.ShowAsync(this, form, heading, button, save);
            vm.ConfirmRemove = (heading, text, button) => FormHost.ConfirmRemoveAsync(this, heading, text, button);
        }
    }

    // A double click on a disc opens it for editing, as Edit disc does.
    private void OnDiscDoubleTapped(object? sender, TappedEventArgs e)
    {
        if (DataContext is SettingsViewModel vm && vm.SelectedEconetDisc != null)
        {
            vm.EditEconetDiscCommand.Execute(vm.SelectedEconetDisc);
        }
    }
}
