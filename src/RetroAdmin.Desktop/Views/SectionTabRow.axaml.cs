//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs
// RetroFS -- Accessing yesterday's data with today's standards
//

using Avalonia.Controls;

namespace RetroAdmin.Desktop.Views;

/// <summary>
/// The row of tabs at the top of a Server page; its data context is the page's <c>PageSections</c>.
/// </summary>
public partial class SectionTabRow : UserControl
{
    /// <summary>
    /// Initialises the row.
    /// </summary>
    public SectionTabRow()
    {
        InitializeComponent();
    }
}
