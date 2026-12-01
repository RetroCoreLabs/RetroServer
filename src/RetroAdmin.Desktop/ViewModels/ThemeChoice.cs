//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs
// RetroFS -- Accessing yesterday's data with today's standards
//

using System.Collections.Generic;
using RetroFrame.Avalonia.Themes;

namespace RetroAdmin.Desktop.ViewModels;

/// <summary>
/// One line in the theme picker: Follow Windows, or a theme with whether it is light or dark.
/// </summary>
/// <param name="Id">
/// The theme id, or <see cref="ThemeManager.FollowWindowsId"/>.
/// </param>
/// <param name="Name">
/// The text shown, for example "Dark: Nord".
/// </param>
public sealed record ThemeChoice(string Id, string Name)
{
    /// <summary>
    /// Lists Follow Windows first, then the light themes, then the dark ones (style guide section 9).
    /// </summary>
    /// <returns>
    /// Every choice, in picker order.
    /// </returns>
    public static ThemeChoice[] All()
    {
        IReadOnlyList<ThemeDefinition> themes = ThemeManager.Instance.Themes;
        List<ThemeChoice> choices = new List<ThemeChoice> { new ThemeChoice(ThemeManager.FollowWindowsId, "Follow Windows") };
        for (int pass = 0; pass < 2; pass++)
        {
            bool light = pass == 0;
            for (int i = 0; i < themes.Count; i++)
            {
                if (themes[i].IsLight == light)
                    choices.Add(new ThemeChoice(themes[i].Id, (light ? "Light: " : "Dark: ") + themes[i].DisplayName));
            }
        }

        return choices.ToArray();
    }

    /// <summary>
    /// Finds the choice with a theme id.
    /// </summary>
    /// <param name="choices">
    /// The choices to search.
    /// </param>
    /// <param name="id">
    /// The theme id.
    /// </param>
    /// <returns>
    /// The choice, or null when none has that id.
    /// </returns>
    public static ThemeChoice? Find(ThemeChoice[] choices, string id)
    {
        for (int i = 0; i < choices.Length; i++)
        {
            if (choices[i].Id == id)
                return choices[i];
        }

        return null;
    }
}
