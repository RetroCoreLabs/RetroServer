//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs
// RetroFS -- Accessing yesterday's data with today's standards
//

using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using RetroAdmin.Desktop.ViewModels;
using RetroFrame.Avalonia.Controls;

namespace RetroAdmin.Desktop.Views;

/// <summary>
/// The X.25 switch settings page; everything but the restart question is in its view model.
/// </summary>
public partial class X25SwitchSettingsView : UserControl
{
    /// <summary>
    /// Initializes a new instance of the <see cref="X25SwitchSettingsView"/> class.
    /// </summary>
    public X25SwitchSettingsView()
    {
        InitializeComponent();
        DataContextChanged += (_, _) => Hook();
        AttachedToVisualTree += (_, _) => Hook();
    }

    // The view model asks through this, so the question is a real dialog box owned by RetroAdmin's window.
    private void Hook()
    {
        if (DataContext is X25SwitchSettingsViewModel vm)
        {
            vm.AskRestart = AskRestartAsync;
        }
    }

    private async Task<bool> AskRestartAsync(string question)
    {
        if (TopLevel.GetTopLevel(this) is not Window owner)
        {
            return false;
        }

        return await Dialogs.ConfirmAsync(owner, new DialogRequest
        {
            AppName = "RetroAdmin",
            Kind = DialogKind.Question,
            Heading = "Restart the X.25 switch?",
            Text = question,
            Buttons = new[] { "Restart now" },
            Cancel = "Later",
        });
    }
}
