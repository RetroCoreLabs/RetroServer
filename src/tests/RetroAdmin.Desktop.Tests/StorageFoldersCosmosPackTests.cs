//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs
// RetroFS -- Accessing yesterday's data with today's standards
//

using RetroAdmin.Desktop.ViewModels;

namespace RetroAdmin.Desktop.Tests;

/// <summary>
/// COSMOS file server packs in the storage list (RetroIO 9833dde): their folders are fixed by the file server.
/// </summary>
[TestFixture]
public class StorageFoldersCosmosPackTests
{
    /// <summary>
    /// Only an id that starts with cosmos-pack: is a pack, in any case.
    /// </summary>
    [Test]
    public void IsCosmosPackId_KnowsAPackById()
    {
        Assert.That(StorageFoldersViewModel.IsCosmosPackId("cosmos-pack:PACK-ONE"), Is.True);
        Assert.That(StorageFoldersViewModel.IsCosmosPackId("COSMOS-PACK:PACK-ONE"), Is.True);
        Assert.That(StorageFoldersViewModel.IsCosmosPackId("tnfs"), Is.False);
        Assert.That(StorageFoldersViewModel.IsCosmosPackId("PACK-ONE"), Is.False);
        Assert.That(StorageFoldersViewModel.IsCosmosPackId(null), Is.False);
    }

    /// <summary>
    /// The line after a dry run says nothing changed; after a move it says to restart the server.
    /// </summary>
    [Test]
    public void LayoutMoveLine_IsPlain()
    {
        Assert.That(StorageFoldersViewModel.DescribeLayoutMove(false, 3, 1), Is.EqualTo("Dry run: 3 would be moved, 1 would stay where they are. Nothing was changed."));
        Assert.That(StorageFoldersViewModel.DescribeLayoutMove(true, 3, 1), Does.Contain("Restart the server"));
    }
}
