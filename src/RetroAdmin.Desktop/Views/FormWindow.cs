//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs
// RetroFS -- Accessing yesterday's data with today's standards
//

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace RetroAdmin.Desktop.Views;

/// <summary>
/// One blocking window with a short form in it: add or change one thing (a volume, a disk pack, a user, a group), with
/// the main button and Cancel at the bottom right.
/// </summary>
/// <remarks>
/// <para>
/// Why a blocking window and not a tab: the UI style guide (section 4) keeps tabs for settings that are saved as a
/// whole and for tools; one item added or changed is a short job with one answer, which is the "short question" kind:
/// a blocking window, centred on its owner, with the buttons at the bottom (section 6). The disk-pack and restart
/// questions already use RetroFrame's blocking windows the same way. RetroFrame's helper has no form in it, so this
/// window is built the same way here, with the same look: title the app name, margin 16, a line and the buttons at the
/// bottom right, main action first, Enter for the main button, Esc and the window's X for Cancel.
/// </para>
/// <para>
/// The main button runs the save. When the server refuses, its reason is shown in a red line in the window and the
/// window stays open with everything typed kept (section 7: nothing is lost). It closes only when the save worked.
/// </para>
/// <para>
/// <see cref="Open"/> lists the windows open now, so the tests (and an MCP client) can find one and press its buttons.
/// </para>
/// </remarks>
public sealed class FormWindow : Window
{
    /// <summary>
    /// The width of every form window.
    /// </summary>
    public const double FormWidth = 560;

    private static readonly List<FormWindow> s_open = new List<FormWindow>();

    private readonly Func<Task<string?>> _save;
    private readonly Button _main;
    private readonly Button _cancel;
    private readonly TextBlock _problem;
    private bool _saving;

    /// <summary>
    /// Initializes a new instance of the <see cref="FormWindow"/> class.
    /// </summary>
    /// <param name="heading">
    /// What the form does, such as "Add a volume".
    /// </param>
    /// <param name="form">
    /// The fields.
    /// </param>
    /// <param name="mainButton">
    /// The words of the main button, such as "Create" or "Save".
    /// </param>
    /// <param name="save">
    /// Runs the save; gives null when it worked, else why not, in plain words.
    /// </param>
    public FormWindow(string heading, Control form, string mainButton, Func<Task<string?>> save)
    {
        ArgumentNullException.ThrowIfNull(form);
        _save = save ?? throw new ArgumentNullException(nameof(save));
        Heading = heading;
        Title = "RetroAdmin";
        Width = FormWidth;
        SizeToContent = SizeToContent.Height;
        CanResize = false;
        ShowInTaskbar = false;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        TextBlock title = new TextBlock { Text = heading, FontSize = 15, FontWeight = FontWeight.SemiBold, TextWrapping = TextWrapping.Wrap, Name = "FormHeading" };
        _problem = new TextBlock { TextWrapping = TextWrapping.Wrap, IsVisible = false, Name = "FormProblem" };
        _problem.Bind(TextBlock.ForegroundProperty, _problem.GetResourceObservable("UiFaultBrush"));

        StackPanel top = new StackPanel { Spacing = 10, Margin = new Thickness(16) };
        top.Children.Add(title);
        top.Children.Add(_problem);
        top.Children.Add(form);

        // Main action first, right-aligned (section 6); at least 80 wide.
        StackPanel row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(16, 12) };
        _main = new Button { Content = mainButton, IsDefault = true, MinWidth = 80, Name = "Form_" + mainButton };
        _main.Classes.Add("accent");
        AutomationProperties.SetName(_main, mainButton);
        _main.Click += async (_, _) => await SaveAsync();
        _cancel = new Button { Content = "Cancel", IsCancel = true, MinWidth = 80, Name = "Form_Cancel" };
        AutomationProperties.SetName(_cancel, "Cancel");
        _cancel.Click += (_, _) => Close(false);
        row.Children.Add(_main);
        row.Children.Add(_cancel);

        Border bottom = new Border { Child = row };
        bottom.Classes.Add("dialog-buttons");

        DockPanel root = new DockPanel();
        DockPanel.SetDock(bottom, Dock.Bottom);
        root.Children.Add(bottom);
        root.Children.Add(top);
        Content = root;
    }

    /// <summary>
    /// Gets the form windows open now, the newest last.
    /// </summary>
    public static IReadOnlyList<FormWindow> Open => s_open;

    /// <summary>
    /// Gets what the form does.
    /// </summary>
    public string Heading { get; }

    /// <summary>
    /// Gets the server's reason for refusing the last save; empty when there is none.
    /// </summary>
    public string Problem => _problem.Text ?? string.Empty;

    /// <summary>
    /// Shows the window, blocking its owner, and waits until it is closed.
    /// </summary>
    /// <param name="owner">
    /// The window it belongs to.
    /// </param>
    /// <returns>
    /// True when the save worked; false for Cancel, Esc or the window's X.
    /// </returns>
    public async Task<bool> ShowForAsync(Window owner)
    {
        s_open.Add(this);
        return await ShowDialog<bool>(owner);
    }

    /// <summary>
    /// Presses the main button, as a person would, and waits for the save.
    /// </summary>
    /// <returns>
    /// A task that ends when the save has been answered.
    /// </returns>
    public Task PressMainAsync()
    {
        return SaveAsync();
    }

    /// <summary>
    /// Presses Cancel, as a person would.
    /// </summary>
    public void PressCancel()
    {
        Close(false);
    }

    /// <inheritdoc/>
    protected override void OnClosed(EventArgs e)
    {
        s_open.Remove(this);
        base.OnClosed(e);
    }

    private async Task SaveAsync()
    {
        if (_saving)
        {
            return;
        }

        // The button that started the work waits until it is answered (section 7).
        _saving = true;
        _main.IsEnabled = false;
        try
        {
            string? problem = await _save();
            if (problem == null)
            {
                Close(true);
                return;
            }

            _problem.Text = problem;
            _problem.IsVisible = true;
        }
        finally
        {
            _saving = false;
            _main.IsEnabled = true;
        }
    }
}
