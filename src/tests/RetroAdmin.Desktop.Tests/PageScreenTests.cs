//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs
// RetroFS -- Accessing yesterday's data with today's standards
//

using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Headless;
using Avalonia.Headless.NUnit;
using Avalonia.Markup.Xaml.Templates;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using RetroAdmin.Desktop.Services;
using RetroAdmin.Desktop.Services.ServerControl;
using RetroFrame.Avalonia.Themes;
using RetroAdmin.Desktop.ViewModels;
using RetroAdmin.Desktop.Views;
using RetroIO.Management.Contracts;

[assembly: AvaloniaTestApplication(typeof(RetroAdmin.Desktop.Tests.HeadlessApp))]

namespace RetroAdmin.Desktop.Tests;

/// <summary>
/// Starts the real RetroAdmin application (its theme, styles and page templates) on Avalonia's headless
/// platform, drawing with Skia so a page can be saved as a picture.
/// </summary>
public static class HeadlessApp
{
    /// <summary>
    /// Builds the application for the headless tests.
    /// </summary>
    /// <returns>
    /// The builder Avalonia.Headless.NUnit starts the tests with.
    /// </returns>
    public static AppBuilder BuildAvaloniaApp()
    {
        return AppBuilder.Configure<App>()
            .UseSkia()
            .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false });
    }
}

/// <summary>
/// Draws RetroAdmin pages off-screen with sample data, checks that each page gets its own view, and saves a
/// picture of each, in every theme, so a person can look at it (folder <c>page-screens</c> beside the test output,
/// one file per page and theme, named page-theme.png).
/// </summary>
/// <remarks>
/// The view models are built against a connection to a server that is not there, so nothing is read from or
/// sent to a server; the sample data is put straight into each page. What these tests catch: a page with no
/// view (the window would show the page's class name instead), and a page that throws while it is drawn.
/// What they cannot catch: whether a page looks good. That is what the saved pictures are for.
/// </remarks>
[TestFixture]
public class PageScreenTests
{
    private const int Width = 1280;
    private const int Height = 1000;

    /// <summary>
    /// Every page the main window can show has a view registered in App.axaml. A page without one shows its
    /// class name as text instead of the page.
    /// </summary>
    [AvaloniaTest]
    public void EveryPage_HasAView()
    {
        Application app = Application.Current!;
        List<string> missing = new List<string>();
        Type[] types = typeof(ViewModelBase).Assembly.GetTypes();
        for (int i = 0; i < types.Length; i++)
        {
            Type type = types[i];
            if (type.IsAbstract || !typeof(ViewModelBase).IsAssignableFrom(type)
                || type == typeof(ViewModelBase) || type == typeof(MainWindowViewModel) || type == typeof(LoginViewModel))
            {
                // The main window and the sign-in window are windows of their own, not pages inside the main window.
                continue;
            }

            if (!HasTemplate(app, type))
            {
                missing.Add(type.Name);
            }
        }

        Assert.That(missing, Is.Empty, "Pages with no view in App.axaml: the window would show their class name");
    }

    /// <summary>
    /// The Who Sees What page, filled in.
    /// </summary>
    [AvaloniaTest]
    public void WhoSeesWhat_Draws()
    {
        StorageFoldersViewModel page = new StorageFoldersViewModel(Offline());
        StorageFolderStorageDto shared = new StorageFolderStorageDto
        {
            Id = "shared", Name = "Shared storage", Backend = "Local", UsedBy = "TNFS, Econet", HasFolders = true,
        };
        page.Storages.Add(shared);
        page.Storages.Add(new StorageFolderStorageDto { Id = "mount:games", Name = "games", Backend = "native", UsedBy = "TNFS" });
        page.SelectedStorage = shared;
        page.HasStorage = true;
        page.HomeFolderPattern = "home/{user}";
        page.PublicFolder = "public";
        page.MappedFolders.Add(new MappedFolderRow { Name = "games", Path = "shared/games" });
        page.MappedFolders.Add(new MappedFolderRow { Name = "manuals", Path = "shared/docs/manuals" });
        page.DefaultUser = "guest";
        page.CheckRights = true;
        StorageFoldersViewModel.FillGroups(page.DefaultUserGroups, new[] { "admins", "beebs", "visitors" }, new[] { "visitors" });
        page.SettingsMessage = string.Empty;

        Draw(page, typeof(StorageFoldersView), "1-who-sees-what");
    }

    /// <summary>
    /// The Files and Rights page, with a folder listed and one file chosen.
    /// </summary>
    [AvaloniaTest]
    public void FilesAndRights_Draws()
    {
        FileRightsViewModel page = new FileRightsViewModel(Offline());
        StorageFolderStorageDto shared = new StorageFolderStorageDto { Id = "shared", Name = "Shared storage", Backend = "Local" };
        page.Storages.Add(shared);
        page.SelectedStorage = shared;
        page.CurrentPath = "home/BOB";
        page.CheckingRights = true;
        page.CheckingText = "The servers check these rights on this storage.";
        page.Users.Add(new UserDto { UserId = "u1", Username = "BOB" });
        page.Users.Add(new UserDto { UserId = "u2", Username = "ALICE" });
        page.Users.Add(new UserDto { UserId = "u3", Username = "CARL" });
        page.Entries.Add(Entry("games", "home/BOB/games", true, "BOB", "RWACD/RWA/R"));
        page.Entries.Add(Entry("letters", "home/BOB/letters", true, "BOB", "RWACD/-/-"));
        page.Entries.Add(Entry("ELITE", "home/BOB/ELITE", false, "BOB", "RWACD/RWA/R L"));
        page.Entries.Add(Entry("README", "home/BOB/README", false, string.Empty, "RWACD/RWA/R"));
        RightsEntryRow chosen = page.Entries[2];
        page.SelectedEntry = chosen;
        page.Owner = "BOB";
        page.Levels[0].FromLetters("RWACD");
        page.Levels[1].FromLetters("RWA");
        page.Levels[2].FromLetters("R");
        page.Locked = true;
        page.SourceText = FileRightsViewModel.DescribeSource("acorn");
        page.Friends.Add(new FriendRow(new FriendDto { UserId = "u2", Username = "ALICE", Rights = "RWA" }));
        page.Friends.Add(new FriendRow(new FriendDto { Kind = "group", GroupId = "g1", GroupName = "staff", Rights = "R" }));
        page.Model = RightsModelNames.OwnerOtherGrants;
        page.Grants.Add(new GrantRow(new RightsGrantDto { Kind = "user", Name = "CARL", Rights = "RW" }));
        page.Grants.Add(new GrantRow(new RightsGrantDto { Kind = "group", Name = "games-club", Rights = "R" }));
        page.Message = string.Empty;
        page.FriendsMessage = string.Empty;

        Draw(page, typeof(FileRightsView), "2-files-and-rights");
    }

    /// <summary>
    /// The Files and Rights page on a Norsk Data pack: one level each, no grants card.
    /// </summary>
    [AvaloniaTest]
    public void FilesAndRights_NorskData_Draws()
    {
        FileRightsViewModel page = new FileRightsViewModel(Offline());
        StorageFolderStorageDto pack = new StorageFolderStorageDto { Id = "cosmos", Name = "COSMOS pack PACK-ONE", Backend = "SINTRAN image" };
        page.Storages.Add(pack);
        page.SelectedStorage = pack;
        page.CurrentPath = "BOB";
        page.CheckingRights = true;
        page.CheckingText = "The servers check these rights on this storage.";
        page.Users.Add(new UserDto { UserId = "u1", Username = "BOB" });
        page.Entries.Add(Entry("DATA:SYMB", "BOB/DATA:SYMB", false, "BOB", "RWACD/RWA/R"));
        page.Entries.Add(Entry("GAME:PROG", "BOB/GAME:PROG", false, "BOB", "RWACD/R/-"));
        page.SelectedEntry = page.Entries[0];
        page.Owner = "BOB";
        page.Levels[0].FromLetters("RWACD");
        page.Levels[1].FromLetters("RWA");
        page.Levels[2].FromLetters("R");
        page.SourceText = FileRightsViewModel.DescribeSource("sintran");
        page.Model = RightsModelNames.NorskData;
        page.Friends.Add(new FriendRow(new FriendDto { UserId = "u2", Username = "ALICE", Rights = "RWA" }));
        page.Message = string.Empty;
        page.FriendsMessage = string.Empty;

        Draw(page, typeof(FileRightsView), "2b-files-and-rights-norsk-data");
    }

    /// <summary>
    /// The Norsk Data Disk Packs page, with packs listed, one chosen, and an archive search done.
    /// </summary>
    [AvaloniaTest]
    public void DiskPacks_Draws()
    {
        CosmosPacksViewModel page = new CosmosPacksViewModel(Offline());
        page.FileServerOn = true;
        page.Packs.Add(new PackRow(new CosmosPackDto
        {
            Name = "PACK-ONE", Kind = "single", Source = "cosmos", ReadOnly = false, Security = true, IsDefault = true, Saved = false,
        }));
        page.Packs.Add(new PackRow(new CosmosPackDto
        {
            Name = "PACK-TWO", Kind = "image", Source = @"D:\nd\images\sintran-k.img", ReadOnly = true, Security = true, Saved = true,
        }));
        page.Packs.Add(new PackRow(new CosmosPackDto
        {
            Name = "ND-COBOL", Kind = "archive", Source = "9e107d9d372bb6826bd81d3542a419d6", ReadOnly = true, AlwaysReadOnly = true,
            Security = false, Saved = true,
        }));
        page.SelectedPack = page.Packs[1];
        page.SearchText = "COBOL";
        page.SearchResults.Add(new ArchiveRow(new ArchiveImageDto
        {
            Md5 = "9e107d9d372bb6826bd81d3542a419d6", Id = "img-008d5872655b", PackName = "ND-COBOL",
            ImageName = "8_nd_f17b_cobol-100-h03pre_fe", Product = string.Empty, SizeBytes = 327680, Kind = "floppy",
        }));
        page.SearchResults.Add(new ArchiveRow(new ArchiveImageDto
        {
            Md5 = "e4d909c290d0fb1ca068ffaddf22cbd0", Id = "img-3f1a22b0c9d1", PackName = "ND-COBOL",
            ImageName = "ND-disk-00213", Product = "ND-210042", SizeBytes = 655360, Kind = "floppy",
        }));
        page.SelectedImage = page.SearchResults[1];
        page.SearchMessage = "2 images found.";
        page.Message = string.Empty;

        Draw(page, typeof(CosmosPacksView), "3-norsk-data-disk-packs");
    }

    /// <summary>
    /// The Norsk Data Disk Packs page asking before a pack is removed.
    /// </summary>
    [AvaloniaTest]
    public void DiskPacks_RemoveQuestion_Draws()
    {
        CosmosPacksViewModel page = new CosmosPacksViewModel(Offline());
        page.FileServerOn = true;
        page.Packs.Add(new PackRow(new CosmosPackDto { Name = "PACK-ONE", Kind = "folder", Source = @"D:\cosmos", Security = true, IsDefault = true, Saved = true }));
        page.SelectedPack = page.Packs[0];
        page.ConfirmingRemove = true;
        page.Message = string.Empty;

        Draw(page, typeof(CosmosPacksView), "4-norsk-data-disk-packs-remove");
    }

    /// <summary>
    /// The Norsk Data Disk Packs page with the picker open on a folder of disk images.
    /// </summary>
    [AvaloniaTest]
    public void DiskPacks_Picker_Draws()
    {
        CosmosPacksViewModel page = new CosmosPacksViewModel(Offline());
        page.FileServerOn = true;
        page.Packs.Add(new PackRow(new CosmosPackDto { Name = "PACK-ONE", Kind = "folder", Source = @"D:\cosmos", Security = true, IsDefault = true, Saved = true }));
        page.AddFromImage = true;
        page.Picker.PickFolder = false;
        page.Picker.CurrentPath = @"D:\nd\floppies";
        page.Picker.Roots.Add(new HostFolderRootDto { Path = @"D:\nd", Exists = true });
        page.Picker.Roots.Add(new HostFolderRootDto { Path = @"C:\ProgramData\RetroServer", Exists = true });
        page.Picker.Entries.Add(new PickerEntryRow(new HostFolderEntryDto { Name = "sintran-k", FullPath = @"D:\nd\floppies\sintran-k", IsFolder = true }));
        page.Picker.Entries.Add(new PickerEntryRow(new HostFolderEntryDto { Name = "COBOL-100.img", FullPath = @"D:\nd\floppies\COBOL-100.img", Size = 1261568, ModifiedUtc = new DateTime(2023, 10, 20, 12, 0, 0, DateTimeKind.Utc) }));
        page.Picker.Entries.Add(new PickerEntryRow(new HostFolderEntryDto { Name = "NOTIS-WP-1.img.gz", FullPath = @"D:\nd\floppies\NOTIS-WP-1.img.gz", Size = 95570, ModifiedUtc = new DateTime(2026, 8, 11, 15, 36, 0, DateTimeKind.Utc) }));
        page.Picker.SelectedEntry = page.Picker.Entries[1];
        page.Picker.Message = string.Empty;
        page.Picker.IsOpen = true;
        page.Message = string.Empty;

        Draw(page, typeof(CosmosPacksView), "5-norsk-data-disk-packs-picker");
    }

    /// <summary>
    /// The folder the pictures are saved in.
    /// </summary>
    /// <returns>
    /// The folder, made when missing.
    /// </returns>
    public static string ScreensFolder()
    {
        string folder = Path.Combine(TestContext.CurrentContext.WorkDirectory, "page-screens");
        Directory.CreateDirectory(folder);
        return folder;
    }

    private static bool HasTemplate(Application app, Type viewModel)
    {
        object? sample = null;
        ConstructorInfo? ctor = viewModel.GetConstructor(Type.EmptyTypes);
        for (int i = 0; i < app.DataTemplates.Count; i++)
        {
            if (app.DataTemplates[i] is DataTemplate template && template.DataType == viewModel)
            {
                return true;
            }

            if (app.DataTemplates[i] is not DataTemplate && ctor != null)
            {
                sample ??= ctor.Invoke(null);
                if (app.DataTemplates[i].Match(sample))
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static ManagementConnection Offline()
    {
        // Nothing listens here: every page sees "not connected" and reads nothing.
        return new ManagementConnection(new ServerConnectionSettings
        {
            Mode = ServerConnectionMode.Remote,
            Address = "https://localhost:5098",
            AllowUntrustedCertificate = true,
        });
    }

    private static RightsEntryRow Entry(string name, string path, bool folder, string owner, string summary)
    {
        return new RightsEntryRow(new RightsEntryDto { Name = name, Path = path, IsDirectory = folder, Owner = owner, Summary = summary });
    }

    private static void Draw(ViewModelBase page, Type expectedView, string name)
    {
        ThemeManager themes = ThemeManager.Instance;
        string before = themes.CurrentId;
        try
        {
            IReadOnlyList<ThemeDefinition> all = themes.Themes;
            for (int i = 0; i < all.Count; i++)
            {
                // persist: false, so the user's saved theme choice is never written by a test.
                themes.Apply(all[i].Id, persist: false);
                DrawOnce(page, expectedView, name + "-" + all[i].Id);
            }
        }
        finally
        {
            themes.Apply(before, persist: false);
        }
    }

    private static void DrawOnce(ViewModelBase page, Type expectedView, string name)
    {
        // First at the normal size, to check the page and measure how tall it is. A headless window keeps the
        // size it was opened with, so the picture is taken in a second window opened at the full height.
        Window first = Open(page, Height);
        ContentControl host = (ContentControl)first.Content!;
        Control? shown = host.Presenter?.Child;
        Assert.That(shown, Is.InstanceOf(expectedView), name + ": the page is not drawn by its own view");

        double height = Height;
        ScrollViewer? scroller = FindScroller(shown!);
        if (scroller?.Content is Control content)
        {
            content.Measure(new Size(Width - 40, double.PositiveInfinity));
            height = Math.Max(Height, content.DesiredSize.Height + 60);
        }

        first.Close();

        Window window = Open(page, height);
        // Released once saved: each picture holds native memory, and one per page per theme (22 themes) ran out.
        using WriteableBitmap? frame = window.CaptureRenderedFrame();
        Assert.That(frame, Is.Not.Null, name + ": nothing was drawn");
        frame!.Save(Path.Combine(ScreensFolder(), name + ".png"), global::Avalonia.Media.Imaging.PngBitmapEncoderOptions.Default);
        window.Close();
    }

    private static Window Open(ViewModelBase page, double height)
    {
        Window window = new Window
        {
            Width = Width,
            Height = height,
            Content = new ContentControl { Content = page, Margin = new Thickness(20) },
        };
        if (Application.Current!.TryGetResource("UiWindowBrush", Application.Current.ActualThemeVariant, out object? brush) && brush is IBrush background)
        {
            window.Background = background;
        }

        window.Show();
        Dispatcher.UIThread.RunJobs();
        return window;
    }
    private static ScrollViewer? FindScroller(Control control)
    {
        if (control is ScrollViewer scroller)
        {
            return scroller;
        }

        if (control is UserControl user && user.Content is Control content)
        {
            return FindScroller(content);
        }

        return null;
    }
}
