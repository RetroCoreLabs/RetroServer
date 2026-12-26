//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs
// RetroFS -- Accessing yesterday's data with today's standards
//

using System;
using System.Threading.Tasks;

namespace RetroAdmin.Desktop.ViewModels;

/// <summary>
/// Shows a form in a blocking window (Views.FormWindow) and waits until it is closed.
/// </summary>
/// <param name="form">
/// The form's view model; the window shows it through the app's page templates.
/// </param>
/// <param name="heading">
/// What the form does, such as "Add a volume".
/// </param>
/// <param name="mainButton">
/// The words of the main button, such as "Create" or "Save".
/// </param>
/// <param name="save">
/// Runs the save; gives null when it worked (the window closes), else why not (the window stays open and says so).
/// </param>
/// <returns>
/// True when the save worked; false for Cancel.
/// </returns>
public delegate Task<bool> ShowFormHandler(object form, string heading, string mainButton, Func<Task<string?>> save);

/// <summary>
/// Asks before something is removed, in a blocking window: the remove button (danger style) and Keep.
/// </summary>
/// <param name="heading">
/// The question, such as "Remove the volume work?".
/// </param>
/// <param name="text">
/// One plain sentence on what happens.
/// </param>
/// <param name="button">
/// The words of the remove button.
/// </param>
/// <returns>
/// True when the remove button was pressed.
/// </returns>
public delegate Task<bool> ConfirmRemoveHandler(string heading, string text, string button);

/// <summary>
/// Asks before a module is restarted: the question, what happens, and the words of the restart button.
/// </summary>
/// <param name="heading">
/// The question.
/// </param>
/// <param name="text">
/// What happens, in plain words.
/// </param>
/// <param name="button">
/// The words of the restart button.
/// </param>
/// <returns>
/// True when the restart button was pressed.
/// </returns>
public delegate Task<bool> RestartQuestion(string heading, string text, string button);
