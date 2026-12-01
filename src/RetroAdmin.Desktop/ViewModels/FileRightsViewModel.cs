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
using System.Text;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using RetroAdmin.Desktop.Services.ServerControl;
using RetroIO.Management.Contracts;

namespace RetroAdmin.Desktop.ViewModels;

/// <summary>
/// The "Files and Rights" page: browse any storage, see and change the owner and the owner, friend and other
/// rights of any file or folder, the extra grants where the storage has them, and keep the owner's friend list.
/// </summary>
/// <remarks>
/// The rights and their rules are RetroIO's (management API <c>api/v1/rights</c> and
/// <c>api/v1/users/{id}/friends</c>, RetroIO 2428c1c). The five letters are R read, W write, A append,
/// C common and D directory; the lock stops anyone but an administrator deleting, renaming or saving over.
/// <para><b>Two ways rights work (RetroIO 3a4b68f, Ronny's decision of 2026-11-30)</b></para>
/// The server says which one an entry uses:
///  - norsk-data: a SINTRAN disk image or a COSMOS pack. Owner, friends and everybody else, one level each, as SINTRAN
///    does; no grants, so the grants card is hidden.
///  - owner-other-grants: every other storage (Econet, TNFS and the rest). Owner and everybody else, plus any number of
///    grants, each giving one user or one group some letters; they add up.
/// A friend on a friend list may be a user or a group; a group takes one of the eight places.
/// </remarks>
public partial class FileRightsViewModel : ViewModelBase
{
    /// <summary>
    /// The five right letters in the order the page shows them.
    /// </summary>
    public const string Letters = "RWACD";

    private readonly ManagementConnection _connection;

    [ObservableProperty]
    private StorageFolderStorageDto? _selectedStorage;

    [ObservableProperty]
    private string _currentPath = string.Empty;

    [ObservableProperty]
    private string _checkingText = string.Empty;

    [ObservableProperty]
    private bool _checkingRights;

    [ObservableProperty]
    private RightsEntryRow? _selectedEntry;

    [ObservableProperty]
    private string _owner = string.Empty;

    [ObservableProperty]
    private bool _locked;

    [ObservableProperty]
    private string _sourceText = string.Empty;

    [ObservableProperty]
    private string _ownerFriendsTitle = string.Empty;

    [ObservableProperty]
    private string _friendToAddRights = "RWA";

    [ObservableProperty]
    private string _message = string.Empty;

    [ObservableProperty]
    private string _friendsMessage = string.Empty;

    [ObservableProperty]
    private string _model = string.Empty;

    [ObservableProperty]
    private WhoChoice? _grantToAdd;

    [ObservableProperty]
    private WhoChoice? _friendWhoToAdd;

    /// <summary>
    /// Creates the page and starts the first load.
    /// </summary>
    /// <param name="connection">
    /// Connection to the server being managed.
    /// </param>
    public FileRightsViewModel(ManagementConnection connection)
    {
        _connection = connection;
        _ = LoadStoragesAsync();
    }

    /// <summary>
    /// Gets the storages that can be browsed.
    /// </summary>
    public ObservableCollection<StorageFolderStorageDto> Storages { get; } = new();

    /// <summary>
    /// Gets the files and folders in the current folder.
    /// </summary>
    public ObservableCollection<RightsEntryRow> Entries { get; } = new();

    /// <summary>
    /// Gets the three rights levels of the chosen entry: owner, friend, other.
    /// </summary>
    public ObservableCollection<RightsLevelRow> Levels { get; } = new()
    {
        new RightsLevelRow("Owner"),
        new RightsLevelRow("Friends"),
        new RightsLevelRow("Everybody else"),
    };

    /// <summary>
    /// Gets the owner's friends.
    /// </summary>
    public ObservableCollection<FriendRow> Friends { get; } = new();

    /// <summary>
    /// Gets the users known to the server, to find the owner's friend list.
    /// </summary>
    public ObservableCollection<UserDto> Users { get; } = new();

    /// <summary>
    /// Gets every user and every group, for a new grant or a new friend.
    /// </summary>
    public ObservableCollection<WhoChoice> UsersAndGroups { get; } = new();

    /// <summary>
    /// Gets the extra grants of the chosen entry (only on the owner-other-grants model).
    /// </summary>
    public ObservableCollection<GrantRow> Grants { get; } = new();

    /// <summary>
    /// Gets the server's explanation of the two ways rights work.
    /// </summary>
    public string ModelHelp { get; } = Describe(typeof(FileRightsDto), nameof(FileRightsDto.Model));

    /// <summary>
    /// Gets the server's explanation of grants.
    /// </summary>
    public string GrantsHelp { get; } = Describe(typeof(FileRightsDto), nameof(FileRightsDto.Grants));

    /// <summary>
    /// Gets a value indicating whether the chosen entry uses the Norsk Data rights (owner, friend, other only).
    /// </summary>
    public bool IsNorskData => string.Equals(Model, RightsModelNames.NorskData, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Gets a value indicating whether the chosen entry can have grants.
    /// </summary>
    public bool HasGrants => HasEntry && !IsNorskData;

    /// <summary>
    /// Gets the way rights work on the chosen entry, in plain words.
    /// </summary>
    public string ModelText => DescribeModel(Model);

    /// <summary>
    /// Gets the server's explanation of what the letters mean.
    /// </summary>
    public string LettersHelp { get; } = DescribeType(typeof(RightsFolderDto));

    /// <summary>
    /// Gets the server's explanation of the friend level.
    /// </summary>
    public string FriendLevelHelp { get; } = Describe(typeof(FileRightsDto), nameof(FileRightsDto.FriendRights));

    /// <summary>
    /// Gets the server's explanation of the lock.
    /// </summary>
    public string LockedHelp { get; } = Describe(typeof(FileRightsDto), nameof(FileRightsDto.Locked));

    /// <summary>
    /// Gets the server's explanation of the owner.
    /// </summary>
    public string OwnerHelp { get; } = Describe(typeof(FileRightsDto), nameof(FileRightsDto.Owner));

    /// <summary>
    /// Gets the server's explanation of a friend list.
    /// </summary>
    public string FriendsHelp { get; } = DescribeType(typeof(FriendDto));

    /// <summary>
    /// Gets a value indicating whether an entry is chosen.
    /// </summary>
    public bool HasEntry => SelectedEntry != null;

    /// <summary>
    /// Gets a value indicating whether the owner is a known user, so their friend list can be shown.
    /// </summary>
    public bool HasOwnerUser => FindUser(Owner) != null;

    /// <summary>
    /// Gets the folder being shown, as the page writes it.
    /// </summary>
    public string PathText => CurrentPath.Length == 0 ? "/ (top)" : "/" + CurrentPath;

    /// <summary>
    /// Turns tick boxes into the letters the server reads.
    /// </summary>
    /// <param name="read">
    /// R, read.
    /// </param>
    /// <param name="write">
    /// W, write.
    /// </param>
    /// <param name="append">
    /// A, append.
    /// </param>
    /// <param name="common">
    /// C, common.
    /// </param>
    /// <param name="directory">
    /// D, directory.
    /// </param>
    /// <returns>
    /// The ticked letters in the order R W A C D; empty when none is ticked.
    /// </returns>
    public static string ToLetters(bool read, bool write, bool append, bool common, bool directory)
    {
        StringBuilder text = new StringBuilder(5);
        if (read)
        {
            text.Append('R');
        }

        if (write)
        {
            text.Append('W');
        }

        if (append)
        {
            text.Append('A');
        }

        if (common)
        {
            text.Append('C');
        }

        if (directory)
        {
            text.Append('D');
        }

        return text.ToString();
    }

    /// <summary>
    /// Says whether a letter is in the server's letters, in any order and letter case.
    /// </summary>
    /// <param name="letters">
    /// The letters, for example RWA.
    /// </param>
    /// <param name="letter">
    /// The letter to look for.
    /// </param>
    /// <returns>
    /// True when the letter is there.
    /// </returns>
    public static bool Has(string letters, char letter)
    {
        string text = letters ?? string.Empty;
        for (int i = 0; i < text.Length; i++)
        {
            if (char.ToUpperInvariant(text[i]) == letter)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Turns the server's word for where shown rights come from into plain words.
    /// </summary>
    /// <param name="source">
    /// The server's value: stored, acorn, sintran or default.
    /// </param>
    /// <returns>
    /// The plain words, or the value as it came when it is none of those.
    /// </returns>
    public static string DescribeSource(string source)
    {
        switch ((source ?? string.Empty).Trim().ToLowerInvariant())
        {
            case "stored":
                return "Set on this file or folder.";
            case "acorn":
                return "From the Acorn (Econet) access of the file.";
            case "sintran":
                return "From the SINTRAN disk image. A save writes them into the image; the lock is not kept there, and the owner is always the user whose folder holds the file.";
            case "default":
                return "Nothing set yet, so the SINTRAN defaults for a new file are shown.";
            default:
                return source ?? string.Empty;
        }
    }

    /// <summary>
    /// Turns the server's word for how rights work into plain words.
    /// </summary>
    /// <param name="model">
    /// The server's value: norsk-data or owner-other-grants.
    /// </param>
    /// <returns>
    /// The plain words, or the value as it came when it is neither.
    /// </returns>
    public static string DescribeModel(string model)
    {
        string text = (model ?? string.Empty).Trim();
        if (string.Equals(text, RightsModelNames.NorskData, StringComparison.OrdinalIgnoreCase))
        {
            return "Norsk Data rights: each user is the owner, a friend of the owner, or everybody else, and gets that one level, as SINTRAN does.";
        }

        if (string.Equals(text, RightsModelNames.OwnerOtherGrants, StringComparison.OrdinalIgnoreCase))
        {
            return "Owner, everybody else and grants: a user gets the owner letters if they own it, the letters of every grant naming them or one of their groups, and the everybody-else letters, all added together.";
        }

        return text;
    }

    /// <summary>
    /// The folder above a path.
    /// </summary>
    /// <param name="path">
    /// A path with / between the names.
    /// </param>
    /// <returns>
    /// The folder above, or empty at the top.
    /// </returns>
    public static string UpFrom(string path)
    {
        string text = (path ?? string.Empty).TrimEnd('/');
        int slash = text.LastIndexOf('/');
        return slash < 0 ? string.Empty : text.Substring(0, slash);
    }

    /// <summary>
    /// Reads the storages and opens the first one.
    /// </summary>
    /// <returns>
    /// A task that completes when the list is filled.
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

        Storages.Clear();
        for (int i = 0; i < response.Data.Count; i++)
        {
            Storages.Add(response.Data[i]);
        }

        ApiResponse<UserListResponse>? users = await _connection.Api.GetUsersAsync();
        Users.Clear();
        if (users is { Success: true, Data: not null })
        {
            List<UserDto> list = users.Data.Users;
            for (int i = 0; i < list.Count; i++)
            {
                Users.Add(list[i]);
            }
        }

        ApiResponse<GroupListResponse>? groups = await _connection.Api.GetGroupsAsync();
        UsersAndGroups.Clear();
        for (int i = 0; i < Users.Count; i++)
        {
            UsersAndGroups.Add(new WhoChoice("user", Users[i].UserId, Users[i].Username));
        }

        if (groups is { Success: true, Data: not null })
        {
            List<GroupDto> list = groups.Data.Groups;
            for (int i = 0; i < list.Count; i++)
            {
                UsersAndGroups.Add(new WhoChoice("group", list[i].GroupId, list[i].GroupName));
            }
        }

        SelectedStorage = Storages.Count > 0 ? Storages[0] : null;
    }

    /// <summary>
    /// Lists the current folder.
    /// </summary>
    /// <returns>
    /// A task that completes when the list is filled.
    /// </returns>
    [RelayCommand]
    private async Task LoadFolderAsync()
    {
        StorageFolderStorageDto? storage = SelectedStorage;
        if (storage == null || !_connection.IsAuthenticated)
        {
            return;
        }

        ApiResponse<RightsFolderDto>? response = await _connection.Api.GetRightsFolderAsync(storage.Id, CurrentPath);
        Entries.Clear();
        SelectedEntry = null;
        if (response is not { Success: true, Data: not null })
        {
            _connection.RaiseError(response?.Error?.Message ?? "Could not list this folder.");
            return;
        }

        CheckingRights = response.Data.CheckingRights;
        CheckingText = response.Data.CheckingRights
            ? "The servers check these rights on this storage."
            : "These rights are kept and shown, but not checked yet on this storage: every user may do everything, as before.";
        for (int i = 0; i < response.Data.Entries.Count; i++)
        {
            Entries.Add(new RightsEntryRow(response.Data.Entries[i]));
        }

        Message = string.Empty;
    }

    /// <summary>
    /// Switches the rights check on the chosen storage on or off, as the tick box now shows it.
    /// </summary>
    /// <returns>
    /// A task that completes when the server has answered and the folder is listed again.
    /// </returns>
    /// <remarks>
    /// The switch is one of the storage's folder settings (the Who Sees What page has the same tick box). The
    /// other settings are read first and sent back unchanged, so only the switch moves.
    /// </remarks>
    [RelayCommand]
    private async Task SetCheckRightsAsync()
    {
        StorageFolderStorageDto? storage = SelectedStorage;
        if (storage == null || !_connection.IsAuthenticated)
        {
            _connection.RaiseError("Not connected.");
            return;
        }

        bool wanted = CheckingRights;
        ApiResponse<StorageFolderSettingsDto>? current = await _connection.Api.GetStorageFolderSettingsAsync(storage.Id);
        if (current is not { Success: true, Data: not null })
        {
            _connection.RaiseError("Not changed: " + (current?.Error?.Message ?? "could not read the storage's settings."));
            await LoadFolderAsync();
            return;
        }

        current.Data.CheckRights = wanted;
        ApiResponse<StorageFolderSettingsDto>? saved = await _connection.Api.UpdateStorageFolderSettingsAsync(storage.Id, current.Data);
        if (saved is not { Success: true, Data: not null })
        {
            _connection.RaiseError("Not changed: " + (saved?.Error?.Message ?? "the server did not answer."));
            await LoadFolderAsync();
            return;
        }

        await LoadFolderAsync();
        Message = wanted ? "Rights are checked on " + storage.Name + " now." : "Rights are no longer checked on " + storage.Name + ".";
    }

    /// <summary>
    /// Opens a folder in the list.
    /// </summary>
    /// <param name="entry">
    /// The folder to open; a file is ignored.
    /// </param>
    /// <returns>
    /// A task that completes when the folder is listed.
    /// </returns>
    [RelayCommand]
    private async Task OpenAsync(RightsEntryRow? entry)
    {
        if (entry == null || !entry.IsDirectory)
        {
            return;
        }

        CurrentPath = entry.Path;
        await LoadFolderAsync();
    }

    /// <summary>
    /// Goes up one folder.
    /// </summary>
    /// <returns>
    /// A task that completes when the folder is listed.
    /// </returns>
    [RelayCommand]
    private async Task UpAsync()
    {
        if (CurrentPath.Length == 0)
        {
            return;
        }

        CurrentPath = UpFrom(CurrentPath);
        await LoadFolderAsync();
    }

    /// <summary>
    /// Saves the owner, the three levels and the lock of the chosen entry.
    /// </summary>
    /// <returns>
    /// A task that completes when the server has answered.
    /// </returns>
    [RelayCommand]
    private async Task SaveRightsAsync()
    {
        StorageFolderStorageDto? storage = SelectedStorage;
        RightsEntryRow? entry = SelectedEntry;
        if (storage == null || entry == null || !_connection.IsAuthenticated)
        {
            return;
        }

        FileRightsDto rights = new FileRightsDto
        {
            Owner = (Owner ?? string.Empty).Trim(),
            OwnerRights = Levels[0].ToLetters(),
            FriendRights = Levels[1].ToLetters(),
            OtherRights = Levels[2].ToLetters(),
            Locked = Locked,

            // Null keeps what is stored: a Norsk Data entry has no grants, and sending a list there is refused.
            Grants = IsNorskData ? null : GrantsToSave(),
        };

        ApiResponse<FileRightsDto>? response = await _connection.Api.UpdateRightsAsync(storage.Id, entry.Path, rights);
        if (response is not { Success: true, Data: not null })
        {
            _connection.RaiseError("Not saved: " + (response?.Error?.Message ?? "the server did not answer."));
            return;
        }

        string path = entry.Path;
        ShowRights(response.Data);
        await LoadFolderAsync();
        SelectAgain(path);
        Message = "Saved the rights of " + entry.Name + ".";
    }

    /// <summary>
    /// Reads the chosen entry's rights again, undoing changes on the page.
    /// </summary>
    /// <returns>
    /// A task that completes when the rights are shown.
    /// </returns>
    [RelayCommand]
    private async Task LoadRightsAsync()
    {
        StorageFolderStorageDto? storage = SelectedStorage;
        RightsEntryRow? entry = SelectedEntry;
        if (storage == null || entry == null || !_connection.IsAuthenticated)
        {
            return;
        }

        ApiResponse<FileRightsDto>? response = await _connection.Api.GetRightsAsync(storage.Id, entry.Path);
        if (response is not { Success: true, Data: not null })
        {
            _connection.RaiseError(response?.Error?.Message ?? "Could not read the rights of " + entry.Name + ".");
            return;
        }

        ShowRights(response.Data);
    }

    /// <summary>
    /// Adds a grant line for the chosen user or group, with read ticked; saved with the rights.
    /// </summary>
    [RelayCommand]
    private void AddGrant()
    {
        WhoChoice? who = GrantToAdd;
        if (who == null)
        {
            _connection.RaiseError("Pick a user or a group to give rights to.");
            return;
        }

        for (int i = 0; i < Grants.Count; i++)
        {
            if (Grants[i].Kind == who.Kind && string.Equals(Grants[i].Name, who.Name, StringComparison.OrdinalIgnoreCase))
            {
                _connection.RaiseError(who.Text + " already has a grant here.");
                return;
            }
        }

        RightsGrantDto grant = new RightsGrantDto { Kind = who.Kind, Name = who.Name, Rights = "R" };
        Grants.Add(new GrantRow(grant));
        Message = "Tick what " + who.Text + " may do, then Save rights.";
    }

    /// <summary>
    /// Takes a grant line away; saved with the rights.
    /// </summary>
    /// <param name="grant">
    /// The line to take away.
    /// </param>
    [RelayCommand]
    private void RemoveGrant(GrantRow? grant)
    {
        if (grant != null)
        {
            Grants.Remove(grant);
        }
    }

    /// <summary>
    /// Adds or changes a friend of the owner.
    /// </summary>
    /// <returns>
    /// A task that completes when the server has answered.
    /// </returns>
    [RelayCommand]
    private async Task AddFriendAsync()
    {
        UserDto? owner = FindUser(Owner);
        WhoChoice? friend = FriendWhoToAdd;
        if (owner == null || friend == null || !_connection.IsAuthenticated)
        {
            _connection.RaiseError("Pick a user or a group to add.");
            return;
        }

        // A user id or a group id: the server tells them apart (RetroIO 3a4b68f).
        ApiResponse<FriendDto>? response = await _connection.Api.SetFriendAsync(owner.UserId, friend.Id, (FriendToAddRights ?? string.Empty).Trim().ToUpperInvariant());
        if (response is not { Success: true })
        {
            _connection.RaiseError("Not added: " + (response?.Error?.Message ?? "the server did not answer."));
            return;
        }

        await LoadFriendsAsync();
        FriendsMessage = friend.Text + " is a friend of " + owner.Username + " now.";
    }

    /// <summary>
    /// Takes a friend off the owner's list.
    /// </summary>
    /// <param name="friend">
    /// The friend to take off.
    /// </param>
    /// <returns>
    /// A task that completes when the server has answered.
    /// </returns>
    [RelayCommand]
    private async Task RemoveFriendAsync(FriendRow? friend)
    {
        UserDto? owner = FindUser(Owner);
        if (owner == null || friend == null || !_connection.IsAuthenticated)
        {
            return;
        }

        ApiResponse<object>? response = await _connection.Api.RemoveFriendAsync(owner.UserId, friend.Id);
        if (response is not { Success: true })
        {
            _connection.RaiseError("Not removed: " + (response?.Error?.Message ?? "the server did not answer."));
            return;
        }

        await LoadFriendsAsync();
        FriendsMessage = friend.Name + " is no longer a friend of " + owner.Username + ".";
    }

    partial void OnSelectedStorageChanged(StorageFolderStorageDto? value)
    {
        CurrentPath = string.Empty;
        _ = LoadFolderAsync();
    }

    partial void OnCurrentPathChanged(string value)
    {
        OnPropertyChanged(nameof(PathText));
    }

    partial void OnSelectedEntryChanged(RightsEntryRow? value)
    {
        OnPropertyChanged(nameof(HasEntry));
        OnPropertyChanged(nameof(HasGrants));
        FriendsMessage = string.Empty;
        if (value != null)
        {
            _ = LoadRightsAsync();
        }
    }

    partial void OnModelChanged(string value)
    {
        OnPropertyChanged(nameof(IsNorskData));
        OnPropertyChanged(nameof(HasGrants));
        OnPropertyChanged(nameof(ModelText));
    }

    partial void OnOwnerChanged(string value)
    {
        OnPropertyChanged(nameof(HasOwnerUser));
        UserDto? user = FindUser(value);
        OwnerFriendsTitle = user == null ? string.Empty : "Friends of " + user.Username;
        _ = LoadFriendsAsync();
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

    private UserDto? FindUser(string name)
    {
        string wanted = (name ?? string.Empty).Trim();
        if (wanted.Length == 0)
        {
            return null;
        }

        for (int i = 0; i < Users.Count; i++)
        {
            if (string.Equals(Users[i].Username, wanted, StringComparison.OrdinalIgnoreCase))
            {
                return Users[i];
            }
        }

        return null;
    }

    private async Task LoadFriendsAsync()
    {
        Friends.Clear();
        UserDto? owner = FindUser(Owner);
        if (owner == null || !_connection.IsAuthenticated)
        {
            return;
        }

        ApiResponse<List<FriendDto>>? response = await _connection.Api.GetFriendsAsync(owner.UserId);
        if (response is not { Success: true, Data: not null })
        {
            _connection.RaiseError(response?.Error?.Message ?? "Could not read the friends of " + owner.Username + ".");
            return;
        }

        for (int i = 0; i < response.Data.Count; i++)
        {
            Friends.Add(new FriendRow(response.Data[i]));
        }
    }

    private void ShowRights(FileRightsDto rights)
    {
        Owner = rights.Owner;
        Levels[0].FromLetters(rights.OwnerRights);
        Levels[1].FromLetters(rights.FriendRights);
        Levels[2].FromLetters(rights.OtherRights);
        Locked = rights.Locked;
        SourceText = DescribeSource(rights.Source);
        Model = rights.Model;
        Grants.Clear();
        List<RightsGrantDto>? grants = rights.Grants;
        for (int i = 0; grants != null && i < grants.Count; i++)
        {
            Grants.Add(new GrantRow(grants[i]));
        }
    }

    private List<RightsGrantDto> GrantsToSave()
    {
        List<RightsGrantDto> list = new List<RightsGrantDto>(Grants.Count);
        for (int i = 0; i < Grants.Count; i++)
        {
            list.Add(Grants[i].ToDto());
        }

        return list;
    }

    private void SelectAgain(string path)
    {
        for (int i = 0; i < Entries.Count; i++)
        {
            if (string.Equals(Entries[i].Path, path, StringComparison.Ordinal))
            {
                SelectedEntry = Entries[i];
                return;
            }
        }
    }
}

/// <summary>
/// One file or folder in the browser.
/// </summary>
public class RightsEntryRow
{
    /// <summary>
    /// Creates the row from what the server sent.
    /// </summary>
    /// <param name="entry">
    /// The entry.
    /// </param>
    public RightsEntryRow(RightsEntryDto entry)
    {
        Name = entry.Name;
        Path = entry.Path;
        IsDirectory = entry.IsDirectory;
        Owner = entry.Owner;
        Summary = entry.Summary;
    }

    /// <summary>
    /// Gets the name.
    /// </summary>
    public string Name { get; }

    /// <summary>
    /// Gets the path from the top of the storage.
    /// </summary>
    public string Path { get; }

    /// <summary>
    /// Gets a value indicating whether this is a folder.
    /// </summary>
    public bool IsDirectory { get; }

    /// <summary>
    /// Gets the owner's user name, or empty.
    /// </summary>
    public string Owner { get; }

    /// <summary>
    /// Gets the rights in short form, for example RWACD/RWA/R.
    /// </summary>
    public string Summary { get; }

    /// <summary>
    /// Gets the mark shown before the name.
    /// </summary>
    public string Icon => IsDirectory ? "📁" : "📄";

    /// <summary>
    /// Gets the owner as the list shows it.
    /// </summary>
    public string OwnerText => string.IsNullOrEmpty(Owner) ? "no owner" : Owner;
}

/// <summary>
/// One level of rights (owner, friends, everybody else) as five tick boxes.
/// </summary>
public partial class RightsLevelRow : ObservableObject
{
    [ObservableProperty]
    private bool _read;

    [ObservableProperty]
    private bool _write;

    [ObservableProperty]
    private bool _append;

    [ObservableProperty]
    private bool _common;

    [ObservableProperty]
    private bool _directory;

    /// <summary>
    /// Creates an empty level.
    /// </summary>
    /// <param name="title">
    /// The name of the level as the page shows it.
    /// </param>
    public RightsLevelRow(string title)
    {
        Title = title;
    }

    /// <summary>
    /// Gets the name of the level.
    /// </summary>
    public string Title { get; }

    /// <summary>
    /// Ticks the boxes from the server's letters.
    /// </summary>
    /// <param name="letters">
    /// The letters, for example RWA.
    /// </param>
    public void FromLetters(string letters)
    {
        Read = FileRightsViewModel.Has(letters, 'R');
        Write = FileRightsViewModel.Has(letters, 'W');
        Append = FileRightsViewModel.Has(letters, 'A');
        Common = FileRightsViewModel.Has(letters, 'C');
        Directory = FileRightsViewModel.Has(letters, 'D');
    }

    /// <summary>
    /// The ticked boxes as the server's letters.
    /// </summary>
    /// <returns>
    /// The letters in the order R W A C D.
    /// </returns>
    public string ToLetters()
    {
        return FileRightsViewModel.ToLetters(Read, Write, Append, Common, Directory);
    }
}

/// <summary>
/// One friend on the owner's list.
/// </summary>
public class FriendRow
{
    /// <summary>
    /// Creates the row from what the server sent.
    /// </summary>
    /// <param name="friend">
    /// The friend.
    /// </param>
    public FriendRow(FriendDto friend)
    {
        IsGroup = string.Equals(friend.Kind, "group", StringComparison.OrdinalIgnoreCase);
        Id = IsGroup ? friend.GroupId : friend.UserId;
        string name = IsGroup ? friend.GroupName : friend.Username;
        Name = string.IsNullOrEmpty(name) ? (IsGroup ? "(group no longer exists)" : "(user no longer exists)") : name;
        Rights = friend.Rights;
    }

    /// <summary>
    /// Gets a value indicating whether the friend is a group.
    /// </summary>
    public bool IsGroup { get; }

    /// <summary>
    /// Gets the user id or the group id, which the server takes to remove the friend.
    /// </summary>
    public string Id { get; }

    /// <summary>
    /// Gets the user name or the group name.
    /// </summary>
    public string Name { get; }

    /// <summary>
    /// Gets the friend as the list shows it, for example "group staff (every member)".
    /// </summary>
    public string Text => IsGroup ? "group " + Name + " (every member)" : Name;

    /// <summary>
    /// Gets the most the friend may do, as letters.
    /// </summary>
    public string Rights { get; }
}

/// <summary>
/// A user or a group to pick for a grant or a friend line.
/// </summary>
public class WhoChoice
{
    /// <summary>
    /// Creates the choice.
    /// </summary>
    /// <param name="kind">
    /// user or group, as the server writes it.
    /// </param>
    /// <param name="id">
    /// The user id or the group id.
    /// </param>
    /// <param name="name">
    /// The user name or the group name.
    /// </param>
    public WhoChoice(string kind, string id, string name)
    {
        Kind = kind;
        Id = id;
        Name = name;
    }

    /// <summary>
    /// Gets user or group.
    /// </summary>
    public string Kind { get; }

    /// <summary>
    /// Gets the user id or the group id.
    /// </summary>
    public string Id { get; }

    /// <summary>
    /// Gets the user name or the group name.
    /// </summary>
    public string Name { get; }

    /// <summary>
    /// Gets the choice as the list shows it, for example "group staff".
    /// </summary>
    public string Text => Kind + " " + Name;
}

/// <summary>
/// One grant line: a user or a group, and five tick boxes for its letters.
/// </summary>
public class GrantRow : RightsLevelRow
{
    /// <summary>
    /// Creates the line from what the server sent.
    /// </summary>
    /// <param name="grant">
    /// The grant.
    /// </param>
    public GrantRow(RightsGrantDto grant)
        : base(grant.Kind + " " + grant.Name)
    {
        Kind = grant.Kind;
        Name = grant.Name;
        FromLetters(grant.Rights);
    }

    /// <summary>
    /// Gets user or group.
    /// </summary>
    public string Kind { get; }

    /// <summary>
    /// Gets the user name or the group name.
    /// </summary>
    public string Name { get; }

    /// <summary>
    /// The line as the server reads it.
    /// </summary>
    /// <returns>
    /// The grant with the ticked letters.
    /// </returns>
    public RightsGrantDto ToDto() => new RightsGrantDto { Kind = Kind, Name = Name, Rights = ToLetters() };
}