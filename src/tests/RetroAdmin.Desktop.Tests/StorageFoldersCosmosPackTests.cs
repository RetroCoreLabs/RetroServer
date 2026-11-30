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
}
