//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs
// RetroFS -- Accessing yesterday's data with today's standards
//

using System;
using System.Collections.Generic;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using RetroFrame.Avalonia.Controls;

namespace RetroAdmin.Desktop.ViewModels;

/// <summary>
/// The parts of a Server page, shown as tabs at the top of the page the way a module's Monitor and Settings are.
/// </summary>
/// <remarks>
/// The layout of every Server page (Ronny, 2026-12-26): the heading, then a row of tabs when the page has more than
/// one part, then the chosen part, which scrolls when the window is too short for it. One part is shown at a time.
/// The view draws the row with <c>SectionTabRow</c> and shows a part while its <see cref="PageSection.IsSelected"/>
/// is true.
/// </remarks>
public sealed class PageSections
{
    /// <summary>
    /// Creates the tabs; the first one is chosen.
    /// </summary>
    /// <param name="sections">
    /// The tabs, in the order they are shown.
    /// </param>
    /// <exception cref="ArgumentException">
    /// Thrown when no tab is given.
    /// </exception>
    public PageSections(params PageSection[] sections)
    {
        if (sections == null || sections.Length == 0)
        {
            throw new ArgumentException("A page has at least one part.", nameof(sections));
        }

        Items = sections;
        for (int i = 0; i < sections.Length; i++)
        {
            sections[i].Owner = this;
        }

        Select(sections[0].Key);
    }

    /// <summary>
    /// Gets the tabs, in the order they are shown.
    /// </summary>
    public IReadOnlyList<PageSection> Items { get; }

    /// <summary>
    /// Gets the key of the chosen tab.
    /// </summary>
    public string Current { get; private set; } = string.Empty;

    /// <summary>
    /// Shows one tab's part, as a click on the tab does.
    /// </summary>
    /// <param name="key">
    /// The tab's key.
    /// </param>
    /// <exception cref="ArgumentException">
    /// Thrown when no tab has that key.
    /// </exception>
    public void Select(string key)
    {
        bool found = false;
        for (int i = 0; i < Items.Count; i++)
        {
            found |= Items[i].Key == key;
        }

        if (!found)
        {
            throw new ArgumentException("No part called " + key, nameof(key));
        }

        Current = key;
        for (int i = 0; i < Items.Count; i++)
        {
            Items[i].IsSelected = Items[i].Key == key;
        }
    }
}

/// <summary>
/// One part of a Server page: a tab at the top of the page.
/// </summary>
public sealed partial class PageSection : ObservableObject
{
    [ObservableProperty]
    private bool _isSelected;

    /// <summary>
    /// Creates the tab.
    /// </summary>
    /// <param name="key">
    /// The tab's key.
    /// </param>
    /// <param name="title">
    /// The text on the tab.
    /// </param>
    /// <param name="icon">
    /// The tab's line icon, one of <see cref="LineIcons"/>.
    /// </param>
    public PageSection(string key, string title, string icon)
    {
        Key = key;
        Title = title;
        Icon = icon;
    }

    /// <summary>
    /// Gets the tab's key.
    /// </summary>
    public string Key { get; }

    /// <summary>
    /// Gets the text on the tab.
    /// </summary>
    public string Title { get; }

    /// <summary>
    /// Gets the tab's line icon.
    /// </summary>
    public string Icon { get; }

    /// <summary>
    /// Gets or sets the set of tabs this one belongs to.
    /// </summary>
    internal PageSections? Owner { get; set; }

    /// <summary>
    /// Shows this tab's part.
    /// </summary>
    [RelayCommand]
    private void Open() => Owner?.Select(Key);
}
