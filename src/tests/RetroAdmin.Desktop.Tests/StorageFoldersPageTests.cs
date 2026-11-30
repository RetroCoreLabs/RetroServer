//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs
// RetroFS -- Accessing yesterday's data with today's standards
//

using System.Collections.Generic;
using RetroAdmin.Desktop.Services;
using RetroAdmin.Desktop.ViewModels;
using RetroIO.Management.Contracts;

namespace RetroAdmin.Desktop.Tests;

/// <summary>
/// The "Who sees what" page: the home folder example line, what is sent on save, and the group tick boxes.
/// </summary>
[TestFixture]
public class StorageFoldersPageTests
{
    /// <summary>
    /// The example line puts the user name where {user} is, and says plainly when there is nothing to show.
    /// </summary>
    [Test]
    public void ExampleFor_ShowsThePatternForOneUser()
    {
        Assert.That(StorageFoldersViewModel.ExampleFor("home/{user}", "BOB"), Is.EqualTo("For user BOB: home/BOB"));
        Assert.That(StorageFoldersViewModel.ExampleFor("  users/{USER}/files ", "BOB"), Is.EqualTo("For user BOB: users/BOB/files"));
        Assert.That(StorageFoldersViewModel.ExampleFor(string.Empty, "BOB"), Is.EqualTo("No home folders on this storage."));
        Assert.That(StorageFoldersViewModel.ExampleFor("home", "BOB"), Does.Contain("needs {user}"));
    }

    /// <summary>
    /// Every kind of storage the server names is shown in plain words; anything else is shown as it came.
    /// </summary>
    [Test]
    public void DescribeBackend_UsesPlainWords()
    {
        Assert.That(StorageFoldersViewModel.DescribeBackend("Local"), Is.EqualTo("a folder on this computer"));
        Assert.That(StorageFoldersViewModel.DescribeBackend("native"), Is.EqualTo("a folder on this computer"));
        Assert.That(StorageFoldersViewModel.DescribeBackend("Azure"), Is.EqualTo("an Azure blob container"));
        Assert.That(StorageFoldersViewModel.DescribeBackend("tnfs"), Is.EqualTo("another TNFS server"));
        Assert.That(StorageFoldersViewModel.DescribeBackend("NDFS"), Is.EqualTo("a Norsk Data disk image"));
        Assert.That(StorageFoldersViewModel.DescribeBackend("volume games"), Is.EqualTo("volume games"));
    }

    /// <summary>
    /// Save sends trimmed text, leaves out a fully empty folder row, keeps a half-filled one for the server to
    /// refuse with its reason, and sends the ticked groups by name.
    /// </summary>
    [Test]
    public void BuildSettings_SendsWhatThePageShows()
    {
        List<MappedFolderRow> rows = new List<MappedFolderRow>
        {
            new MappedFolderRow { Name = " games ", Path = " shared/games " },
            new MappedFolderRow { Name = " ", Path = string.Empty },
            new MappedFolderRow { Name = "docs", Path = string.Empty },
        };
        List<GroupChoice> groups = new List<GroupChoice>
        {
            new GroupChoice { GroupId = "beebs", GroupName = "beebs", IsChecked = true },
            new GroupChoice { GroupId = "cosmos", GroupName = "cosmos" },
        };

        StorageFolderSettingsDto sent = StorageFoldersViewModel.BuildSettings(" home/{user} ", " public ", rows, " guest ", groups, true);

        Assert.That(sent.HomeFolderPattern, Is.EqualTo("home/{user}"));
        Assert.That(sent.PublicFolder, Is.EqualTo("public"));
        Assert.That(sent.DefaultUser, Is.EqualTo("guest"));
        Assert.That(sent.MappedFolders.Count, Is.EqualTo(2));
        Assert.That(sent.MappedFolders[0].Name, Is.EqualTo("games"));
        Assert.That(sent.MappedFolders[0].Path, Is.EqualTo("shared/games"));
        Assert.That(sent.MappedFolders[1].Name, Is.EqualTo("docs"));
        Assert.That(sent.MappedFolders[1].Path, Is.EqualTo(string.Empty));
        Assert.That(sent.DefaultUserGroups, Is.EqualTo(new[] { "beebs" }));
        Assert.That(sent.CheckRights, Is.True);
    }

    /// <summary>
    /// Known groups are ticked when listed (any letter case), and a listed name the server does not know is kept
    /// as an extra ticked box, so saving the page does not drop it.
    /// </summary>
    [Test]
    public void FillGroups_TicksListedGroupsAndKeepsUnknownOnes()
    {
        List<GroupChoice> choices = new List<GroupChoice> { new GroupChoice { GroupName = "old" } };

        StorageFoldersViewModel.FillGroups(choices, new[] { "admins", "beebs" }, new[] { "BEEBS", "visitors" });

        Assert.That(choices.Count, Is.EqualTo(3));
        Assert.That(choices[0].GroupName, Is.EqualTo("admins"));
        Assert.That(choices[0].IsChecked, Is.False);
        Assert.That(choices[1].GroupName, Is.EqualTo("beebs"));
        Assert.That(choices[1].IsChecked, Is.True);
        Assert.That(choices[2].GroupName, Is.EqualTo("visitors"));
        Assert.That(choices[2].IsChecked, Is.True);
    }
}
