//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs
// RetroFS -- Accessing yesterday's data with today's standards
//

using System;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using RetroFrame.Avalonia.Controls;

namespace RetroAdmin.Desktop.Views;

/// <summary>
/// What a page's view gives its view model so the view model can open a form or ask before a removal: both open as
/// blocking windows owned by RetroAdmin's main window.
/// </summary>
public static class FormHost
{
    /// <summary>
    /// Shows a form in a <see cref="FormWindow"/> owned by the window a control is in.
    /// </summary>
    /// <param name="from">
    /// A control on the page.
    /// </param>
    /// <param name="form">
    /// The form's view model, shown through the app's page templates.
    /// </param>
    /// <param name="heading">
    /// What the form does.
    /// </param>
    /// <param name="mainButton">
    /// The words of the main button.
    /// </param>
    /// <param name="save">
    /// Runs the save; null when it worked, else why not.
    /// </param>
    /// <returns>
    /// True when the save worked; false for Cancel, or when the control is in no window.
    /// </returns>
    public static Task<bool> ShowAsync(Visual from, object form, string heading, string mainButton, Func<Task<string?>> save)
    {
        if (TopLevel.GetTopLevel(from) is not Window owner)
        {
            return Task.FromResult(false);
        }

        FormWindow window = new FormWindow(heading, new ContentControl { Content = form }, mainButton, save);
        return window.ShowForAsync(owner);
    }

    /// <summary>
    /// Asks before a removal: the remove button in the danger style, and Keep (UI style guide sections 6 and 7).
    /// </summary>
    /// <param name="from">
    /// A control on the page.
    /// </param>
    /// <param name="heading">
    /// The question.
    /// </param>
    /// <param name="text">
    /// What happens, in one plain sentence.
    /// </param>
    /// <param name="button">
    /// The words of the remove button.
    /// </param>
    /// <returns>
    /// True when the remove button was pressed.
    /// </returns>
    public static Task<bool> ConfirmRemoveAsync(Visual from, string heading, string text, string button)
    {
        if (TopLevel.GetTopLevel(from) is not Window owner)
        {
            return Task.FromResult(false);
        }

        return Dialogs.ConfirmAsync(owner, new DialogRequest
        {
            AppName = "RetroAdmin",
            Kind = DialogKind.Delete,
            Heading = heading,
            Text = text,
            Buttons = new[] { button },
            Cancel = "Keep",
        });
    }

    /// <summary>
    /// Asks a question before an action that is not a removal (a restart): the action's button, and Cancel.
    /// </summary>
    /// <param name="from">
    /// A control on the page.
    /// </param>
    /// <param name="heading">
    /// The question.
    /// </param>
    /// <param name="text">
    /// What happens, in plain words.
    /// </param>
    /// <param name="button">
    /// The words of the action's button.
    /// </param>
    /// <returns>
    /// True when the action's button was pressed.
    /// </returns>
    public static Task<bool> ConfirmAsync(Visual from, string heading, string text, string button)
    {
        if (TopLevel.GetTopLevel(from) is not Window owner)
        {
            return Task.FromResult(false);
        }

        return Dialogs.ConfirmAsync(owner, new DialogRequest
        {
            AppName = "RetroAdmin",
            Kind = DialogKind.Question,
            Heading = heading,
            Text = text,
            Buttons = new[] { button },
            Cancel = "Cancel",
        });
    }
}