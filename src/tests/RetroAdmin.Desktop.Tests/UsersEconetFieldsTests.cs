//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs
// RetroFS -- Accessing yesterday's data with today's standards
//

using RetroAdmin.Desktop.ViewModels;

namespace RetroAdmin.Desktop.Tests;

/// <summary>
/// The Users page's Econet free space box (RetroIO c4144cd).
/// </summary>
[TestFixture]
public class UsersEconetFieldsTests
{
    /// <summary>
    /// A number is read with or without thousands marks, and an empty or wrong box sends nothing, so the server keeps its value.
    /// </summary>
    [Test]
    public void ParseFreeSpace_ReadsBytesOrNothing()
    {
        Assert.That(UsersViewModel.ParseFreeSpace("263172"), Is.EqualTo(263172u));
        Assert.That(UsersViewModel.ParseFreeSpace("263,172"), Is.EqualTo(263172u));
        Assert.That(UsersViewModel.ParseFreeSpace(" 1 000 "), Is.EqualTo(1000u));
        Assert.That(UsersViewModel.ParseFreeSpace(string.Empty), Is.Null);
        Assert.That(UsersViewModel.ParseFreeSpace("lots"), Is.Null);
        Assert.That(UsersViewModel.ParseFreeSpace("-5"), Is.Null);
    }
}
