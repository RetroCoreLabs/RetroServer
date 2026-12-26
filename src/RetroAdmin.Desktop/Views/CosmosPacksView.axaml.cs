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
/// The Norsk Data disk packs page; everything but opening the forms and the remove question is in its view model.
/// </summary>
public partial class CosmosPacksView : UserControl
{
    /// <summary>
    /// Initialises the page.
    /// </summary>
    public CosmosPacksView()
    {
        InitializeComponent();
        DataContextChanged += (_, _) => Hook();
        AttachedToVisualTree += (_, _) => Hook();
    }

    // The view model asks through these, so the forms and the question are blocking windows owned by RetroAdmin's window.
    private void Hook()
    {
        if (DataContext is CosmosPacksViewModel vm)
        {
            vm.ShowForm = (form, heading, button, save) => FormHost.ShowAsync(this, form, heading, button, save);
            vm.ConfirmRemove = (heading, text, button) => FormHost.ConfirmRemoveAsync(this, heading, text, button);
        }
    }

    // A double click on a row opens it for editing, as Edit does.
    private void OnRowDoubleTapped(object? sender, TappedEventArgs e)
    {
        if (DataContext is CosmosPacksViewModel vm && vm.SelectedPack != null)
        {
            vm.EditCommand.Execute(vm.SelectedPack);
        }
    }
}
