//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs
// RetroFS -- Accessing yesterday's data with today's standards
//

using System;
using System.Collections.Generic;
using Avalonia.Threading;

namespace RetroAdmin.Desktop.Services.Ui;

/// <summary>
/// RetroAdmin's named window actions (open a page, close a tab, change the theme ...), one list used by the menu, the
/// buttons, the keys and the MCP server.
/// </summary>
/// <remarks>
/// <para><b>Why</b></para>
/// The UI style guide asks for every window action to be a named command, ui.thing.verb, so that an MCP client can do
/// everything a person at the window can do, and see the same state. An action that only a click handler knows about
/// is out of reach for MCP; putting each one here once is what keeps the two the same.
/// <para><b>Names</b></para>
/// A command is named with dots (ui.page.open). MCP tool names may not hold dots for every client (the Claude API
/// accepts letters, digits, underscore and dash only), so the MCP server offers it as ui_page_open; see
/// <see cref="ToolName"/>.
/// <para><b>Thread</b></para>
/// Every command runs on the window's thread, whoever calls it, so an MCP call changes the window exactly as a click
/// does.
/// </remarks>
public sealed class UiCommands
{
    private readonly List<UiCommand> _commands = new List<UiCommand>();

    /// <summary>
    /// Runs one command.
    /// </summary>
    /// <param name="argument">
    /// The command's one argument, or null when it takes none.
    /// </param>
    /// <returns>
    /// What happened, in words or JSON, for the caller to read.
    /// </returns>
    /// <exception cref="ArgumentException">
    /// Thrown, with a message fit to show, when the argument is wrong or the action is refused.
    /// </exception>
    public delegate string UiAction(string? argument);

    /// <summary>
    /// Gets or sets the commands of the main window on screen, or null before sign-in. The MCP server reads it at every
    /// call.
    /// </summary>
    public static UiCommands? Current { get; set; }

    /// <summary>
    /// Gets every command, in the order they were added.
    /// </summary>
    public IReadOnlyList<UiCommand> All => _commands;

    /// <summary>
    /// Turns a command name into its MCP tool name, for example ui.page.open into ui_page_open.
    /// </summary>
    /// <param name="name">
    /// The command name.
    /// </param>
    /// <returns>
    /// The tool name.
    /// </returns>
    public static string ToolName(string name) => name.Replace('.', '_');

    /// <summary>
    /// Adds a command.
    /// </summary>
    /// <param name="command">
    /// The command.
    /// </param>
    /// <exception cref="InvalidOperationException">
    /// Thrown when a command of that name is already there.
    /// </exception>
    public void Add(UiCommand command)
    {
        ArgumentNullException.ThrowIfNull(command);
        if (Find(command.Name) != null)
            throw new InvalidOperationException($"Two window commands are called {command.Name}.");
        _commands.Add(command);
    }

    /// <summary>
    /// Finds a command by its name or its MCP tool name.
    /// </summary>
    /// <param name="name">
    /// The name, ui.page.open or ui_page_open.
    /// </param>
    /// <returns>
    /// The command, or null when there is none.
    /// </returns>
    public UiCommand? Find(string name)
    {
        for (int i = 0; i < _commands.Count; i++)
        {
            if (_commands[i].Name == name || ToolName(_commands[i].Name) == name)
                return _commands[i];
        }

        return null;
    }

    /// <summary>
    /// Runs a command on the window's thread.
    /// </summary>
    /// <param name="name">
    /// The name, ui.page.open or ui_page_open.
    /// </param>
    /// <param name="argument">
    /// The command's argument, or null.
    /// </param>
    /// <returns>
    /// What happened.
    /// </returns>
    /// <exception cref="ArgumentException">
    /// Thrown when there is no such command, the argument is wrong, or the action is refused.
    /// </exception>
    public string Run(string name, string? argument)
    {
        UiCommand command = Find(name) ?? throw new ArgumentException($"There is no window command called {name}.");
        if (command.ArgumentName != null && string.IsNullOrWhiteSpace(argument))
            throw new ArgumentException($"{command.Name} needs {command.ArgumentName}: {command.ArgumentHelp}");
        if (Dispatcher.UIThread.CheckAccess())
            return command.Run(argument);
        return Dispatcher.UIThread.Invoke(() => command.Run(argument));
    }
}

/// <summary>
/// One named window action.
/// </summary>
/// <param name="Name">
/// The name, ui.thing.verb.
/// </param>
/// <param name="Description">
/// What it does, in plain words; the MCP tool's description.
/// </param>
/// <param name="ArgumentName">
/// The name of its one argument, or null when it takes none.
/// </param>
/// <param name="ArgumentHelp">
/// What the argument is, or null.
/// </param>
/// <param name="Run">
/// Does it.
/// </param>
public sealed record UiCommand(string Name, string Description, string? ArgumentName, string? ArgumentHelp, UiCommands.UiAction Run);
