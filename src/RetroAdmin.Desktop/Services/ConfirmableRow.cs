//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs
// RetroFS -- Accessing yesterday's data with today's standards
//

using System.Collections.Generic;
using CommunityToolkit.Mvvm.ComponentModel;

namespace RetroAdmin.Desktop.Services;

/// <summary>
/// A grid row that can be deleted, with the question that comes before every delete.
/// </summary>
/// <remarks>
/// UI style guide section 7: something that cannot be undone is always confirmed first. In a grid row the
/// question is an inline strip, "Delete this X? [Delete] [Keep]", right where Delete was pressed. Only one row
/// asks at a time. The page's delete command refuses a row that is not asking, so no caller (a button, a
/// shortcut or the MCP server) can skip the question.
/// </remarks>
public partial class ConfirmableRow : ObservableObject
{
    // True while the row shows its "Delete this? [Delete] [Keep]" strip instead of the Delete button.
    [ObservableProperty]
    private bool _isConfirmingDelete;

    /// <summary>
    /// Makes <paramref name="row"/> ask before it is deleted, and stops every other row in the list asking.
    /// </summary>
    /// <typeparam name="T">
    /// The row type.
    /// </typeparam>
    /// <param name="rows">
    /// Every row in the list.
    /// </param>
    /// <param name="row">
    /// The row whose Delete was pressed.
    /// </param>
    public static void AskOnly<T>(IList<T> rows, T row)
        where T : ConfirmableRow
    {
        for (int i = 0; i < rows.Count; i++)
            rows[i].IsConfirmingDelete = ReferenceEquals(rows[i], row);
    }
}
