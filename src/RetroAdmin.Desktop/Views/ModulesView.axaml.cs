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
/// The Modules page; everything is in its view model.
/// </summary>
public partial class ModulesView : UserControl
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ModulesView"/> class.
    /// </summary>
    public ModulesView()
    {
        InitializeComponent();
        DataContextChanged += (_, _) => Hook();
        AttachedToVisualTree += (_, _) => Hook();
    }

    // The view model asks "restart now?" through this, so the question is a real window owned by RetroAdmin's.
    private void Hook()
    {
        if (DataContext is ModulesViewModel vm)
        {
            vm.ConfirmRestart = (heading, text, button) => FormHost.ConfirmAsync(this, heading, text, button);
        }
    }
}
