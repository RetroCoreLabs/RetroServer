//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs
// RetroFS -- Accessing yesterday's data with today's standards
//

using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Reflection;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using RetroAdmin.Desktop.Services;
using RetroAdmin.Desktop.Services.ServerControl;
using RetroIO.Management.Contracts;

namespace RetroAdmin.Desktop.ViewModels;

/// <summary>
/// The "Who sees what" page: per storage, each user's home folder, the public folder, other folders to show,
/// and the user a machine that gives no user name is treated as.
/// </summary>
/// <remarks>
/// The settings and their rules are RetroIO's (management API <c>api/v1/storage-folders</c>). The explaining
/// text under each field is the server's own description of that field, read from the data it sends, so the
/// page and the server never disagree about what a setting means. A save applies to every new TNFS mount and
/// Econet login at once; a machine already connected keeps its folders until it connects again.
/// </remarks>
public partial class StorageFoldersViewModel : ViewModelBase
{
    private const string ExampleUser = "BOB";

    private readonly ManagementConnection _connection;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsCosmosPack), nameof(CanEditFolders), nameof(IsSharedStorage))]
    private StorageFolderStorageDto? _selectedStorage;

    [ObservableProperty]
    private string _storageInfo = string.Empty;

    [ObservableProperty]
    private string _homeFolderPattern = string.Empty;

    [ObservableProperty]
    private string _homeFolderExample = string.Empty;

    [ObservableProperty]
    private string _publicFolder = string.Empty;

    [ObservableProperty]
    private string _defaultUser = string.Empty;

    [ObservableProperty]
    private bool _checkRights;

    // The one root folder every file server uses on the shared storage; empty = each server keeps its own (used after a restart).
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanApplyMove))]
    private string _root = string.Empty;

    // What the last dry run or move said.
    [ObservableProperty]
    private string _layoutMessage = string.Empty;

    // The root the last dry run was made for; the move is only offered for that same root.
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanApplyMove))]
    private string _previewedRoot = string.Empty;

    // How many moves the last dry run found.
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanApplyMove))]
    private int _previewedMoves;

    /// <summary>
    /// Gets a value indicating whether the move can be made: a dry run for the root now in the box found something to move.
    /// </summary>
    public bool CanApplyMove => PreviewedMoves > 0 && PreviewedRoot.Length > 0 && string.Equals(PreviewedRoot, Root.Trim(), System.StringComparison.Ordinal);

    [ObservableProperty]
    private string _settingsMessage = string.Empty;

    [ObservableProperty]
    private bool _hasStorage;

    /// <summary>
    /// Creates the page and starts the first load.
    /// </summary>
    /// <param name="connection">
    /// Connection to the server being managed.
    /// </param>
    public StorageFoldersViewModel(ManagementConnection connection)
    {
        _connection = connection;
        _ = LoadStoragesAsync();
    }

    /// <summary>
    /// Gets the storages that have folder settings.
    /// </summary>
    public ObservableCollection<StorageFolderStorageDto> Storages { get; } = new();

    /// <summary>
    /// Gets the other folders to show, one row each.
    /// </summary>
    public ObservableCollection<MappedFolderRow> MappedFolders { get; } = new();

    /// <summary>
    /// Gets the group tick boxes for the default user: the server's groups, plus any listed name it does not know.
    /// </summary>
    public ObservableCollection<GroupChoice> DefaultUserGroups { get; } = new();

    /// <summary>
    /// Gets the server's explanation of the page as a whole.
    /// </summary>
    public string PageHelp { get; } = DescribeType(typeof(StorageFolderSettingsDto));

    /// <summary>
    /// Gets the server's explanation of the home folder pattern.
    /// </summary>
    public string HomeFolderHelp { get; } = Describe(typeof(StorageFolderSettingsDto), nameof(StorageFolderSettingsDto.HomeFolderPattern));

    /// <summary>
    /// Gets the server's explanation of the public folder.
    /// </summary>
    public string PublicFolderHelp { get; } = Describe(typeof(StorageFolderSettingsDto), nameof(StorageFolderSettingsDto.PublicFolder));

    /// <summary>
    /// Gets the server's explanation of the other folders.
    /// </summary>
    public string MappedFoldersHelp { get; } = Describe(typeof(StorageFolderSettingsDto), nameof(StorageFolderSettingsDto.MappedFolders));

    /// <summary>
    /// Gets the server's explanation of a folder's shown name.
    /// </summary>
    public string MappedNameHelp { get; } = Describe(typeof(StorageMappedFolderDto), nameof(StorageMappedFolderDto.Name));

    /// <summary>
    /// Gets the server's explanation of a folder's path.
    /// </summary>
    public string MappedPathHelp { get; } = Describe(typeof(StorageMappedFolderDto), nameof(StorageMappedFolderDto.Path));

    /// <summary>
    /// Gets the server's explanation of the default user.
    /// </summary>
    public string DefaultUserHelp { get; } = Describe(typeof(StorageFolderSettingsDto), nameof(StorageFolderSettingsDto.DefaultUser));

    /// <summary>
    /// Gets the server's explanation of the rights check.
    /// </summary>
    public string CheckRightsHelp { get; } = Describe(typeof(StorageFolderSettingsDto), nameof(StorageFolderSettingsDto.CheckRights));

    /// <summary>
    /// Gets the server's own words for the one root folder of the shared storage.
    /// </summary>
    public string RootHelp { get; } = Describe(typeof(StorageFolderSettingsDto), nameof(StorageFolderSettingsDto.Root));

    /// <summary>
    /// Gets a value indicating whether the chosen storage is the shared storage, the only one with a root folder.
    /// </summary>
    public bool IsSharedStorage => string.Equals(SelectedStorage?.Id, "shared", System.StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Gets the moves the last dry run or move listed: from the old folders into the users/NAME layout.
    /// </summary>
    public ObservableCollection<StorageLayoutMoveItemDto> LayoutMoves { get; } = new ObservableCollection<StorageLayoutMoveItemDto>();

    /// <summary>
    /// Gets the server's explanation of the default user's groups.
    /// </summary>
    public string DefaultUserGroupsHelp { get; } = Describe(typeof(StorageFolderSettingsDto), nameof(StorageFolderSettingsDto.DefaultUserGroups));

    /// <summary>
    /// Works out what a home folder pattern gives for one user, as the page shows it.
    /// </summary>
    /// <param name="pattern">
    /// The pattern, with {user} standing for the user name.
    /// </param>
    /// <param name="user">
    /// The user name to put in.
    /// </param>
    /// <returns>
    /// A line such as "For user BOB: home/BOB", or a plain note when the pattern is empty or lacks {user}.
    /// </returns>
    /// <remarks>
    /// This only shows the pattern to the reader. Whether a pattern is allowed is decided by the server on save.
    /// </remarks>
    public static string ExampleFor(string pattern, string user)
    {
        string trimmed = (pattern ?? string.Empty).Trim();
        if (trimmed.Length == 0)
        {
            return "No home folders on this storage.";
        }

        if (trimmed.IndexOf("{user}", StringComparison.OrdinalIgnoreCase) < 0)
        {
            return "The pattern needs {user} where the user name goes.";
        }

        return "For user " + user + ": " + trimmed.Replace("{user}", user, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Turns the server's word for where a storage keeps its files into plain words for the page.
    /// </summary>
    /// <param name="backend">
    /// The server's value: Local or Azure for the shared storage, native, tnfs or ndfs for a volume or disc.
    /// </param>
    /// <returns>
    /// The plain words, or the value as it came when it is not one of those (RetroIO may name the volume a disc
    /// is made from).
    /// </returns>
    /// <remarks>
    /// The values are those listed in the description of <see cref="StorageFolderStorageDto.Backend"/>.
    /// </remarks>
    public static string DescribeBackend(string backend)
    {
        string value = (backend ?? string.Empty).Trim();
        if (string.Equals(value, "Local", StringComparison.OrdinalIgnoreCase)
            || string.Equals(value, "native", StringComparison.OrdinalIgnoreCase))
        {
            return "a folder on this computer";
        }

        if (string.Equals(value, "Azure", StringComparison.OrdinalIgnoreCase))
        {
            return "an Azure blob container";
        }

        if (string.Equals(value, "tnfs", StringComparison.OrdinalIgnoreCase))
        {
            return "another TNFS server";
        }

        if (string.Equals(value, "ndfs", StringComparison.OrdinalIgnoreCase))
        {
            return "a Norsk Data disk image";
        }

        return value;
    }

    /// <summary>
    /// Builds the settings to send from what the page shows.
    /// </summary>
    /// <param name="homeFolderPattern">
    /// The home folder pattern box.
    /// </param>
    /// <param name="publicFolder">
    /// The public folder box.
    /// </param>
    /// <param name="rows">
    /// The other-folder rows; a row with both boxes empty is left out.
    /// </param>
    /// <param name="defaultUser">
    /// The default user box.
    /// </param>
    /// <param name="groups">
    /// The group tick boxes; ticked ones are sent by name.
    /// </param>
    /// <param name="checkRights">
    /// Whether the servers check file rights on this storage.
    /// </param>
    /// <returns>
    /// The settings, trimmed. Every rule (no {user}, leaving the served folder, repeated names) is the server's.
    /// </returns>
    public static StorageFolderSettingsDto BuildSettings(
        string homeFolderPattern,
        string publicFolder,
        IList<MappedFolderRow> rows,
        string defaultUser,
        IList<GroupChoice> groups,
        bool checkRights)
    {
        StorageFolderSettingsDto settings = new StorageFolderSettingsDto
        {
            HomeFolderPattern = (homeFolderPattern ?? string.Empty).Trim(),
            PublicFolder = (publicFolder ?? string.Empty).Trim(),
            DefaultUser = (defaultUser ?? string.Empty).Trim(),
            CheckRights = checkRights,
        };

        for (int i = 0; i < rows.Count; i++)
        {
            string name = (rows[i].Name ?? string.Empty).Trim();
            string path = (rows[i].Path ?? string.Empty).Trim();
            if (name.Length == 0 && path.Length == 0)
            {
                continue;
            }

            settings.MappedFolders.Add(new StorageMappedFolderDto { Name = name, Path = path });
        }

        for (int i = 0; i < groups.Count; i++)
        {
            if (groups[i].IsChecked)
            {
                settings.DefaultUserGroups.Add(groups[i].GroupName);
            }
        }

        return settings;
    }

    /// <summary>
    /// Fills the group tick boxes: every known group, ticked when listed, and every listed name the server
    /// does not know as an extra ticked box so it is not lost on the next save.
    /// </summary>
    /// <param name="choices">
    /// The tick boxes to fill; cleared first.
    /// </param>
    /// <param name="knownGroups">
    /// The names of the groups the server has.
    /// </param>
    /// <param name="listed">
    /// The group names saved for the default user.
    /// </param>
    public static void FillGroups(IList<GroupChoice> choices, IList<string> knownGroups, IList<string> listed)
    {
        choices.Clear();
        for (int i = 0; i < knownGroups.Count; i++)
        {
            choices.Add(new GroupChoice
            {
                GroupId = knownGroups[i],
                GroupName = knownGroups[i],
                IsChecked = Contains(listed, knownGroups[i]),
            });
        }

        for (int i = 0; i < listed.Count; i++)
        {
            if (!Contains(knownGroups, listed[i]))
            {
                choices.Add(new GroupChoice { GroupId = listed[i], GroupName = listed[i], IsChecked = true });
            }
        }
    }

    /// <summary>
    /// Reads the list of storages and the settings of the first one.
    /// </summary>
    /// <returns>
    /// A task that completes when the page is filled.
    /// </returns>
    [RelayCommand]
    private async Task LoadStoragesAsync()
    {
        if (!_connection.IsAuthenticated)
        {
            _connection.RaiseError("Not connected.");
            return;
        }

        ApiResponse<List<StorageFolderStorageDto>>? response = await _connection.Api.GetStorageFolderStoragesAsync();
        if (response is not { Success: true, Data: not null })
        {
            _connection.RaiseError(response?.Error?.Message ?? "Could not read the list of storages from the server.");
            return;
        }

        string? keep = SelectedStorage?.Id;
        Storages.Clear();
        StorageFolderStorageDto? pick = null;
        for (int i = 0; i < response.Data.Count; i++)
        {
            Storages.Add(response.Data[i]);
            if (pick == null || string.Equals(response.Data[i].Id, keep, StringComparison.Ordinal))
            {
                pick = response.Data[i];
            }
        }

        if (pick == null)
        {
            HasStorage = false;
            _connection.RaiseError("The server has no storage with these settings.");
            return;
        }

        if (ReferenceEquals(SelectedStorage, pick))
        {
            await LoadSettingsAsync();
        }
        else
        {
            SelectedStorage = pick;
        }
    }

    /// <summary>
    /// Reads the settings of the chosen storage.
    /// </summary>
    /// <returns>
    /// A task that completes when the fields are filled.
    /// </returns>
    [RelayCommand]
    private async Task LoadSettingsAsync()
    {
        StorageFolderStorageDto? storage = SelectedStorage;
        if (storage == null || !_connection.IsAuthenticated)
        {
            return;
        }

        ApiResponse<StorageFolderSettingsDto>? response = await _connection.Api.GetStorageFolderSettingsAsync(storage.Id);
        if (response is not { Success: true, Data: not null })
        {
            _connection.RaiseError(response?.Error?.Message ?? "Could not read the folder settings of " + storage.Name + ".");
            return;
        }

        // Another storage was chosen while this one's answer was on its way: that one fills the fields.
        if (!ReferenceEquals(SelectedStorage, storage))
        {
            return;
        }

        await FillAsync(response.Data);
        SettingsMessage = string.Empty;
        HasStorage = true;
    }

    /// <summary>
    /// Sends the settings; the server checks them, saves them, and uses them for new connections at once.
    /// </summary>
    /// <returns>
    /// A task that completes when the server has answered.
    /// </returns>
    [RelayCommand]
    private async Task SaveSettingsAsync()
    {
        StorageFolderStorageDto? storage = SelectedStorage;
        if (storage == null || !_connection.IsAuthenticated)
        {
            _connection.RaiseError("Not connected.");
            return;
        }

        StorageFolderSettingsDto settings = BuildSettings(HomeFolderPattern, PublicFolder, MappedFolders, DefaultUser, DefaultUserGroups, CheckRights);

        // Only the shared storage has a root folder.
        settings.Root = IsSharedStorage ? Root.Trim() : string.Empty;
        ApiResponse<StorageFolderSettingsDto>? response = await _connection.Api.UpdateStorageFolderSettingsAsync(storage.Id, settings);
        if (response is not { Success: true, Data: not null })
        {
            _connection.RaiseError("Not saved: " + (response?.Error?.Message ?? "the server did not answer."));
            return;
        }

        await FillAsync(response.Data);
        SettingsMessage = "Saved. New logins and mounts use it now; machines already connected get it when they connect again.";
    }

    /// <summary>
    /// Lists what moving the files into the users/NAME layout under the root would do, changing nothing.
    /// </summary>
    /// <returns>
    /// A task that completes when the server has answered.
    /// </returns>
    [RelayCommand]
    private async Task PreviewLayoutMoveAsync()
    {
        await RunLayoutMoveAsync(false);
    }

    /// <summary>
    /// Moves the files into the users/NAME layout under the root. The server never overwrites and never touches disk images.
    /// </summary>
    /// <returns>
    /// A task that completes when the server has answered.
    /// </returns>
    [RelayCommand]
    private async Task ApplyLayoutMoveAsync()
    {
        if (!CanApplyMove)
        {
            _connection.RaiseError("Make a dry run for this root first.");
            return;
        }

        await RunLayoutMoveAsync(true);
    }

    /// <summary>
    /// Adds an empty row for another folder.
    /// </summary>
    [RelayCommand]
    private void AddMappedFolder()
    {
        MappedFolders.Add(new MappedFolderRow());
    }

    /// <summary>
    /// Takes a row out of the list; nothing changes on the server until Save.
    /// </summary>
    /// <param name="row">
    /// The row to take out.
    /// </param>
    [RelayCommand]
    private void RemoveMappedFolder(MappedFolderRow? row)
    {
        if (row != null)
        {
            MappedFolders.Remove(row);
        }
    }

    /// <summary>
    /// Gets a value indicating whether the chosen storage is a COSMOS file server pack. Its folders are fixed by the
    /// file server (every user's folder is the pack folder and the user name), and only the rights check can be
    /// changed; the server refuses any other change.
    /// </summary>
    public bool IsCosmosPack => IsCosmosPackId(SelectedStorage?.Id);

    /// <summary>
    /// Gets a value indicating whether the folder fields can be changed: not on a COSMOS pack.
    /// </summary>
    public bool CanEditFolders => !IsCosmosPack;

    /// <summary>
    /// Tells whether a storage id names a COSMOS file server pack.
    /// </summary>
    /// <param name="id">
    /// The storage id from the server's list.
    /// </param>
    /// <returns>
    /// True when <paramref name="id"/> starts with cosmos-pack: (any case).
    /// </returns>
    public static bool IsCosmosPackId(string? id)
    {
        return id != null && id.StartsWith("cosmos-pack:", System.StringComparison.OrdinalIgnoreCase);
    }

    partial void OnSelectedStorageChanged(StorageFolderStorageDto? value)
    {
        // The fields and Save come back when they hold this storage's own settings. They were on screen all the time, and
        // a Save pressed before the answer came sent what stood there: nothing, or the settings of the storage chosen before.
        HasStorage = false;
        StorageInfo = value == null
            ? string.Empty
            : "Kept in: " + DescribeBackend(value.Backend) + ".   Used by: " + value.UsedBy + ".   "
              + (value.HasFolders ? "Folders are set." : "No folders set: every server shows it as before.");
        _ = LoadSettingsAsync();
    }

    partial void OnHomeFolderPatternChanged(string value)
    {
        HomeFolderExample = ExampleFor(value, ExampleUser);
    }

    private static bool Contains(IList<string> list, string name)
    {
        for (int i = 0; i < list.Count; i++)
        {
            if (string.Equals(list[i], name, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    private static string Describe(Type type, string property)
    {
        PropertyInfo? info = type.GetProperty(property);
        DescriptionAttribute? description = info?.GetCustomAttribute<DescriptionAttribute>();
        return description?.Description ?? string.Empty;
    }

    private static string DescribeType(Type type)
    {
        DescriptionAttribute? description = type.GetCustomAttribute<DescriptionAttribute>();
        return description?.Description ?? string.Empty;
    }

    // Asks the server for a dry run or the real move, and lists what it said.
    private async Task RunLayoutMoveAsync(bool apply)
    {
        string root = Root.Trim();
        if (root.Length == 0)
        {
            _connection.RaiseError("Type the root folder first.");
            return;
        }

        if (!_connection.IsAuthenticated)
        {
            _connection.RaiseError("Not connected.");
            return;
        }

        ApiResponse<StorageLayoutMoveResultDto>? answer = await _connection.Api.MoveToStorageLayoutAsync(new StorageLayoutMoveRequest { Apply = apply, Root = root });
        LayoutMoves.Clear();
        if (answer is not { Success: true, Data: not null })
        {
            _connection.RaiseError("Not done: " + (answer?.Error?.Message ?? "the server did not answer."));
            PreviewedMoves = 0;
            return;
        }

        List<StorageLayoutMoveItemDto> items = answer.Data.Items;
        for (int i = 0; i < items.Count; i++)
        {
            LayoutMoves.Add(items[i]);
        }

        LayoutMessage = DescribeLayoutMove(apply, answer.Data.MoveCount, answer.Data.NotMovedCount);

        // After a real move the dry run is used up: a new one is needed before moving again.
        PreviewedRoot = apply ? string.Empty : root;
        PreviewedMoves = apply ? 0 : answer.Data.MoveCount;
    }

    /// <summary>
    /// Says in words what a dry run or a move found.
    /// </summary>
    /// <param name="applied">
    /// True for the real move, false for a dry run.
    /// </param>
    /// <param name="moves">
    /// How many folders or files are (or would be) moved.
    /// </param>
    /// <param name="notMoved">
    /// How many are left where they are, each with its reason in the list.
    /// </param>
    /// <returns>
    /// The line shown under the buttons.
    /// </returns>
    public static string DescribeLayoutMove(bool applied, int moves, int notMoved)
    {
        string head = applied
            ? moves + " moved, " + notMoved + " left where they are. Restart the server so every file server uses the new layout."
            : "Dry run: " + moves + " would be moved, " + notMoved + " would stay where they are. Nothing was changed.";
        return head;
    }

    private async Task FillAsync(StorageFolderSettingsDto s)
    {
        HomeFolderPattern = s.HomeFolderPattern;
        HomeFolderExample = ExampleFor(s.HomeFolderPattern, ExampleUser);
        PublicFolder = s.PublicFolder;
        DefaultUser = s.DefaultUser;
        CheckRights = s.CheckRights;
        Root = s.Root ?? string.Empty;

        MappedFolders.Clear();
        for (int i = 0; i < s.MappedFolders.Count; i++)
        {
            MappedFolders.Add(new MappedFolderRow { Name = s.MappedFolders[i].Name, Path = s.MappedFolders[i].Path });
        }

        List<string> known = new List<string>();
        ApiResponse<GroupListResponse>? groups = await _connection.Api.GetGroupsAsync();
        if (groups is { Success: true, Data: not null })
        {
            List<GroupDto> list = groups.Data.Groups;
            for (int i = 0; i < list.Count; i++)
            {
                known.Add(list[i].GroupName);
            }
        }

        FillGroups(DefaultUserGroups, known, s.DefaultUserGroups);
    }
}

/// <summary>
/// One other folder a storage shows: the name users see and the folder it is.
/// </summary>
public partial class MappedFolderRow : ObservableObject
{
    [ObservableProperty]
    private string _name = string.Empty;

    [ObservableProperty]
    private string _path = string.Empty;
}
