//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs
// RetroFS -- Accessing yesterday's data with today's standards
//

using System;
using System.Collections.Generic;
using Avalonia.Controls.Primitives;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using RetroFrame.Avalonia.Controls;

namespace RetroAdmin.Desktop.ViewModels;

/// <summary>
/// One module's page: its icon, name and state on top, and its views (Monitor, Settings) as tabs under them.
/// </summary>
/// <remarks>
/// UI style guide section 3, one row per thing: a module is one side panel row and one window tab; its views are tabs
/// inside its page. A view's page is made when it is first shown and lives as long as the module's tab.
/// </remarks>
public sealed partial class ModulePageViewModel : ViewModelBase, IDisposable
{
    private readonly PageMaker _make;
    private readonly DashboardViewModel.PageOpener _open;
    private readonly Dictionary<string, object> _pages = new Dictionary<string, object>();

    [ObservableProperty]
    private object? _currentPage;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(BodyScroll))]
    private string _currentKey;

    /// <summary>
    /// Initializes a new instance of the <see cref="ModulePageViewModel"/> class.
    /// </summary>
    /// <param name="card">
    /// The module's card on Overview, for its name, icon and state.
    /// </param>
    /// <param name="views">
    /// The module's views, the first shown first.
    /// </param>
    /// <param name="make">
    /// Makes a view's page.
    /// </param>
    /// <param name="open">
    /// Opens a page by its key, as the side panel does.
    /// </param>
    public ModulePageViewModel(OverviewCard card, IReadOnlyList<ModuleView> views, PageMaker make, DashboardViewModel.PageOpener open)
    {
        Card = card;
        Views = views;
        _make = make;
        _open = open;
        _currentKey = views[0].Key;
        for (int i = 0; i < views.Count; i++)
            views[i].Opener = open;
    }

    /// <summary>
    /// Makes the page of a key.
    /// </summary>
    /// <param name="key">
    /// Key of the page.
    /// </param>
    /// <returns>
    /// The page's view model.
    /// </returns>
    public delegate object PageMaker(string key);

    /// <summary>
    /// Gets the module's card on Overview.
    /// </summary>
    public OverviewCard Card { get; }

    /// <summary>
    /// Gets the module's views.
    /// </summary>
    public IReadOnlyList<ModuleView> Views { get; }

    /// <summary>
    /// Gets a value indicating whether there is more than one view to choose between.
    /// </summary>
    public bool HasTabs => Views.Count > 1;

    /// <summary>
    /// Gets whether the page scrolls the view: a settings view is a long form with no scrolling of its own; a monitor
    /// fills the space and scrolls its own lists.
    /// </summary>
    public ScrollBarVisibility BodyScroll => Find(CurrentKey).IsForm ? ScrollBarVisibility.Auto : ScrollBarVisibility.Disabled;

    /// <summary>
    /// Shows one of the module's views.
    /// </summary>
    /// <param name="key">
    /// Key of the view.
    /// </param>
    public void Show(string key)
    {
        if (!_pages.TryGetValue(key, out object? page))
        {
            page = _make(key);
            _pages[key] = page;
        }

        CurrentKey = key;
        CurrentPage = page;
        for (int i = 0; i < Views.Count; i++)
            Views[i].IsSelected = Views[i].Key == key;
    }

    /// <summary>
    /// Lets go of every view's page; one that polls the server stops.
    /// </summary>
    public void Dispose()
    {
        using (Dictionary<string, object>.ValueCollection.Enumerator e = _pages.Values.GetEnumerator())
        {
            while (e.MoveNext())
            {
                if (e.Current is IDisposable done)
                    done.Dispose();
            }
        }

        _pages.Clear();
        GC.SuppressFinalize(this);
    }

    [RelayCommand]
    private void OpenView(string key) => _open(key);

    private ModuleView Find(string key)
    {
        for (int i = 0; i < Views.Count; i++)
        {
            if (Views[i].Key == key)
                return Views[i];
        }

        throw new KeyNotFoundException(key);
    }
}

/// <summary>
/// One view of a module: a tab inside the module's page.
/// </summary>
public sealed partial class ModuleView : ObservableObject
{
    [ObservableProperty]
    private bool _isSelected;

    /// <summary>
    /// Initializes a new instance of the <see cref="ModuleView"/> class.
    /// </summary>
    /// <param name="key">
    /// Key of the view's page.
    /// </param>
    /// <param name="title">
    /// The text on its tab.
    /// </param>
    /// <param name="isForm">
    /// True for a settings form or another view with no scrolling of its own, which the module's page scrolls.
    /// </param>
    public ModuleView(string key, string title, bool isForm)
    {
        Key = key;
        Title = title;
        IsForm = isForm;
    }

    /// <summary>
    /// Gets the key of the view's page.
    /// </summary>
    public string Key { get; }

    /// <summary>
    /// Gets the text on its tab.
    /// </summary>
    public string Title { get; }

    /// <summary>
    /// Gets the icon on its tab.
    /// </summary>
    public string Icon => IsForm ? LineIcons.Gear : LineIcons.Pulse;

    /// <summary>
    /// Gets a value indicating whether it is a settings form.
    /// </summary>
    public bool IsForm { get; }

    /// <summary>
    /// Gets or sets what opens a page by its key; the module's page sets it.
    /// </summary>
    internal DashboardViewModel.PageOpener? Opener { get; set; }

    /// <summary>
    /// Shows this view, as a click on its tab does.
    /// </summary>
    /// <remarks>
    /// The tab's button bound its owner page's command through $parent[UserControl] until 2026-12-25. When the
    /// module's tab was replaced by another page that lookup found nothing and Avalonia logged a binding error each time
    /// (found by LiveServerWindowTests, which fail on binding errors). The command on the tab's own item has no lookup.
    /// </remarks>
    [RelayCommand]
    private void Open() => Opener?.Invoke(Key);
}
