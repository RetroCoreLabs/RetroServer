//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs
// RetroFS -- Accessing yesterday's data with today's standards"
//

using System;
using Avalonia.Controls;
using RetroAdmin.Desktop.Services.Ui;
using RetroAdmin.Desktop.ViewModels;
using RetroFrame.Avalonia.Controls;

namespace RetroAdmin.Desktop.Views;

/// <summary>
/// RetroAdmin's main window: RetroFrame's frame with page tabs in the work area.
/// </summary>
/// <remarks>
/// The view model decides which page a key means; the tabs (a control) live here. This file only passes messages
/// between the two: the view model opens a page, the tabs show it; the tabs show or close a tab, the view model hears it.
/// </remarks>
public partial class MainWindow : Window
{
    private MainWindowViewModel? _shell;

    /// <summary>
    /// Initializes a new instance of the <see cref="MainWindow"/> class.
    /// </summary>
    public MainWindow()
    {
        InitializeComponent();
        PageTabs tabs = this.FindControl<PageTabs>("Tabs")!;
        tabs.Selected += key => _shell?.PageShown(key);
        tabs.Closed += key => _shell?.PageClosed(key);
    }

    /// <inheritdoc/>
    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (_shell != null)
        {
            _shell.PageOpened -= OnPageOpened;
            _shell.AllowedPagesChanged -= OnAllowedPagesChanged;
            _shell.PageCloseRequested -= OnPageCloseRequested;
        }

        _shell = DataContext as MainWindowViewModel;
        if (_shell != null)
        {
            _shell.PageOpened += OnPageOpened;
            _shell.AllowedPagesChanged += OnAllowedPagesChanged;
            _shell.PageCloseRequested += OnPageCloseRequested;

            // The side panel belongs to the frame, so its command is added here.
            if (_shell.Commands.Find("ui.sidepanel.cycle") == null)
            {
                _shell.Commands.Add(new UiCommand("ui.sidepanel.cycle", "Steps the side panel through open, narrow strip and hidden, as its button in the title row and Ctrl+B do.", null, null, _ =>
                {
                    AppFrame frame = this.FindControl<AppFrame>("Frame")!;
                    frame.CycleSidePanel();
                    return $"The side panel is {frame.SidePanelState}.";
                }));
            }

            // Every start opens with Overview only; tabs are not remembered (Ronny, 2026-12-02).
            _shell.NavigateCommand.Execute(MainWindowViewModel.OverviewKey);
        }
    }

    // A command closed a tab.
    private void OnPageCloseRequested(string key)
    {
        this.FindControl<PageTabs>("Tabs")!.Close(key);
    }

    // A module was switched off: its tabs close.
    private void OnAllowedPagesChanged(System.Collections.Generic.ICollection<string> keep)
    {
        this.FindControl<PageTabs>("Tabs")!.CloseAllExcept(keep);
    }

    private void OnPageOpened(string key, string title, object page, bool pinned)
    {
        this.FindControl<PageTabs>("Tabs")!.Open(key, title, page, pinned);
    }
}
