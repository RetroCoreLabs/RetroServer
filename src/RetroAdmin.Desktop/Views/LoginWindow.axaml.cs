//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs
// RetroFS -- Accessing yesterday's data with today's standards
//

using Avalonia.Controls;

namespace RetroAdmin.Desktop.Views;

/// <summary>
/// Sign-in window shown before the shell.
/// </summary>
public partial class LoginWindow : Window
{
    /// <summary>
    /// Creates the window.
    /// </summary>
    public LoginWindow()
    {
        InitializeComponent();
    }

    // Close (and Esc, through IsCancel) closes the sign-in window, which ends the program: nothing
    // else is open before sign-in. Only the window can close itself, so this stays in the view.
    private void OnCloseClick(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        Close();
    }
}
