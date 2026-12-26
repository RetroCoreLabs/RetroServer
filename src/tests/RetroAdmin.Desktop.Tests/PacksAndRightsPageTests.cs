//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs
// RetroFS -- Accessing yesterday's data with today's standards
//

using RetroAdmin.Desktop.Services.ServerControl;
using RetroAdmin.Desktop.ViewModels;
using RetroIO.Management.Contracts;

namespace RetroAdmin.Desktop.Tests;

/// <summary>
/// The Norsk Data Disk Packs page and the Files and Rights page: what they send, and how they show the server's
/// coded values in plain words.
/// </summary>
[TestFixture]
public class PacksAndRightsPageTests
{
    /// <summary>
    /// Adding an image fills only the image, adding a folder only the folder, and the name goes in capitals.
    /// </summary>
    [Test]
    public void BuildAddRequest_FillsOnlyTheChosenKind()
    {
        CosmosPackAddRequest image = CosmosPacksViewModel.BuildAddRequest(true, @" D:\nd\sintran.img ", " p-two ", true, false);
        Assert.That(image.Image, Is.EqualTo(@"D:\nd\sintran.img"));
        Assert.That(image.Folder, Is.Empty);
        Assert.That(image.ArchiveMd5, Is.Empty);
        Assert.That(image.NameOverride, Is.EqualTo("P-TWO"));
        Assert.That(image.ReadOnly, Is.True);
        Assert.That(image.Security, Is.False);

        CosmosPackAddRequest folder = CosmosPacksViewModel.BuildAddRequest(false, "/srv/cosmos", string.Empty, false, true);
        Assert.That(folder.Folder, Is.EqualTo("/srv/cosmos"));
        Assert.That(folder.Image, Is.Empty);
        Assert.That(folder.NameOverride, Is.Empty);
        Assert.That(folder.ReadOnly, Is.False);
        Assert.That(folder.Security, Is.True);
    }

    /// <summary>
    /// Where a pack comes from is shown in plain words, and sizes the way people read them.
    /// </summary>
    [Test]
    public void PackKindAndSize_ArePlain()
    {
        Assert.That(CosmosPacksViewModel.DescribeKind("single"), Is.EqualTo("The file server's own storage"));
        Assert.That(CosmosPacksViewModel.DescribeKind("ARCHIVE"), Is.EqualTo("A floppy from the Norsk Data archive"));
        Assert.That(CosmosPacksViewModel.DescribeKind("tape"), Is.EqualTo("tape"));
        Assert.That(CosmosPacksViewModel.FormatSize(512), Is.EqualTo("512 bytes"));
        Assert.That(CosmosPacksViewModel.FormatSize(327680), Is.EqualTo("320 KB"));
        Assert.That(CosmosPacksViewModel.FormatSize(75L * 1024 * 1024), Is.EqualTo("75.0 MB"));
    }

    /// <summary>
    /// An archive image with no pack name is listed by its image name, and the detail line carries what tells
    /// two images with the same name apart.
    /// </summary>
    [Test]
    public void ArchiveRow_TellsSameNamesApart()
    {
        ArchiveRow named = new ArchiveRow(new ArchiveImageDto
        {
            Md5 = "0123", Id = "img-008d5872655b", PackName = "ND-COBOL", ImageName = "cobol-a", Product = "ND-250306",
            SizeBytes = 327680, Kind = "floppy",
        });
        Assert.That(named.Title, Is.EqualTo("ND-COBOL"));
        Assert.That(named.Details, Is.EqualTo("cobol-a   product ND-250306   320 KB floppy   id img-008d5872655b"));

        ArchiveRow unnamed = new ArchiveRow(new ArchiveImageDto { Md5 = "4567", Id = "img-1", ImageName = "ND-disk-00055c", SizeBytes = 1024, Kind = "floppy" });
        Assert.That(unnamed.Title, Is.EqualTo("ND-disk-00055c"));
        Assert.That(unnamed.Details, Does.StartWith("no pack name"));
    }

    /// <summary>
    /// Tick boxes and letters go both ways without loss, in the order R W A C D whatever order the server used.
    /// </summary>
    [Test]
    public void RightsLevel_LettersRoundTrip()
    {
        RightsLevelRow level = new RightsLevelRow("Owner");
        level.FromLetters("dcawr");
        Assert.That(level.ToLetters(), Is.EqualTo("RWACD"));

        level.FromLetters("RA");
        Assert.That(level.Read, Is.True);
        Assert.That(level.Write, Is.False);
        Assert.That(level.Append, Is.True);
        Assert.That(level.ToLetters(), Is.EqualTo("RA"));

        level.FromLetters(string.Empty);
        Assert.That(level.ToLetters(), Is.Empty);
    }

    /// <summary>
    /// Going up from a folder gives the folder above, and the top stays the top.
    /// </summary>
    [Test]
    public void UpFrom_GoesOneFolderUp()
    {
        Assert.That(FileRightsViewModel.UpFrom("home/BOB/games"), Is.EqualTo("home/BOB"));
        Assert.That(FileRightsViewModel.UpFrom("home"), Is.Empty);
        Assert.That(FileRightsViewModel.UpFrom(string.Empty), Is.Empty);
    }

    /// <summary>
    /// The two ways rights work are said in plain words, a grant line keeps who it is for and its letters,
    /// and a group friend is shown as a group with its group id for removal.
    /// </summary>
    [Test]
    public void ModelGrantsAndGroupFriends_AreShownPlainly()
    {
        Assert.That(FileRightsViewModel.DescribeModel(RightsModelNames.NorskData), Does.StartWith("Norsk Data rights"));
        Assert.That(FileRightsViewModel.DescribeModel(RightsModelNames.OwnerOtherGrants), Does.Contain("added together"));

        GrantRow grant = new GrantRow(new RightsGrantDto { Kind = "group", Name = "staff", Rights = "wr" });
        Assert.That(grant.Title, Is.EqualTo("group staff"));
        grant.Directory = true;
        RightsGrantDto back = grant.ToDto();
        Assert.That(back.Kind, Is.EqualTo("group"));
        Assert.That(back.Name, Is.EqualTo("staff"));
        Assert.That(back.Rights, Is.EqualTo("RWD"));

        FriendRow group = new FriendRow(new FriendDto { Kind = "group", GroupId = "g1", GroupName = "staff", Rights = "R" });
        Assert.That(group.Id, Is.EqualTo("g1"));
        Assert.That(group.Text, Is.EqualTo("group staff (every member)"));
        FriendRow user = new FriendRow(new FriendDto { Kind = "user", UserId = "u2", Username = "ALICE", Rights = "RWA" });
        Assert.That(user.Id, Is.EqualTo("u2"));
        Assert.That(user.Text, Is.EqualTo("ALICE"));
    }

    /// <summary>
    /// The picker goes up one folder at a time, stops at an allowed top folder, and keeps a drive's own backslash.
    /// </summary>
    [Test]
    public void Picker_UpFrom_StopsAtTheTopFolders()
    {
        List<HostFolderRootDto> roots = new List<HostFolderRootDto> { new HostFolderRootDto { Path = @"D:\nd" } };
        Assert.That(ServerFilePickerViewModel.UpFrom(@"D:\nd\floppies\sintran", roots), Is.EqualTo(@"D:\nd\floppies"));
        Assert.That(ServerFilePickerViewModel.UpFrom(@"D:\nd\floppies", roots), Is.EqualTo(@"D:\nd"));
        Assert.That(ServerFilePickerViewModel.UpFrom(@"D:\nd", roots), Is.Empty);
        Assert.That(ServerFilePickerViewModel.UpFrom(@"D:\nd\", roots), Is.Empty);
        Assert.That(ServerFilePickerViewModel.UpFrom(@"E:\data", new List<HostFolderRootDto>()), Is.EqualTo(@"E:\"));
        Assert.That(ServerFilePickerViewModel.UpFrom("/srv/nd/a", new List<HostFolderRootDto> { new HostFolderRootDto { Path = "/srv/nd" } }), Is.EqualTo("/srv/nd"));
    }

    /// <summary>
    /// Opening a file in the picker closes it and puts the file's full path into the add form's path box.
    /// </summary>
    [Test]
    public async Task Picker_FileGoesIntoThePathBox()
    {
        await using ManagementConnection connection = new ManagementConnection(new ServerConnectionSettings
        {
            Mode = ServerConnectionMode.Remote,
            Address = "http://127.0.0.1:1",
        });
        PackAddFormViewModel page = new PackAddFormViewModel(connection, new CosmosPacksViewModel(connection));
        page.Picker.IsOpen = true;
        PickerEntryRow file = new PickerEntryRow(new HostFolderEntryDto { Name = "sintran.img", FullPath = @"D:\nd\sintran.img", Size = 327680 });

        await page.Picker.OpenEntryCommand.ExecuteAsync(file);

        Assert.That(page.Path, Is.EqualTo(@"D:\nd\sintran.img"));
        Assert.That(page.Picker.IsOpen, Is.False);
        Assert.That(file.Details, Does.StartWith("320 KB"));
    }

    /// <summary>
    /// Where the shown rights come from is said in plain words.
    /// </summary>
    [Test]
    public void DescribeSource_IsPlain()
    {
        Assert.That(FileRightsViewModel.DescribeSource("sintran"), Does.Contain("writes them into the image"));
        Assert.That(FileRightsViewModel.DescribeSource("default"), Does.Contain("Nothing set yet"));
        Assert.That(FileRightsViewModel.DescribeSource("stored"), Is.EqualTo("Set on this file or folder."));
    }
}
