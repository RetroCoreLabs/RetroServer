//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs
// RetroFS -- Accessing yesterday's data with today's standards
//

using RetroAdmin.Desktop.ViewModels;
using RetroIO.Management.Contracts;

namespace RetroAdmin.Desktop.Tests;

/// <summary>
/// The Users page's rename: what the server changed, and what it could not, in plain words.
/// </summary>
[TestFixture]
public class UserRenameTests
{
    /// <summary>
    /// The result line counts the moved folders and changed owners, and each thing not changed gets its own line.
    /// </summary>
    [Test]
    public void DescribeRename_SaysWhatChanged()
    {
        RenameUserResultDto result = new RenameUserResultDto
        {
            OldName = "BOB",
            NewName = "ROBERT",
            FoldersMoved = new List<string> { "cosmos: users/BOB -> users/ROBERT" },
            OwnersChanged = 12,
        };
        result.NotChanged.Add(new RenameUserProblemDto { Storage = "azure", Path = "users/BOB", Reason = "read-only" });

        string text = UsersViewModel.DescribeRename(result);

        Assert.That(text, Is.EqualTo("BOB is now ROBERT: 1 folder moved, 12 file owners changed.\nNot changed on azure: users/BOB (read-only)\nMoved: cosmos: users/BOB -> users/ROBERT"));
    }
}
