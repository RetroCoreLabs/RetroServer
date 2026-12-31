//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs
// RetroFS -- Accessing yesterday's data with today's standards"
//

using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Threading.Tasks;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using RetroAdmin.Desktop.Services;
using RetroAdmin.Desktop.Services.ServerControl;
using RetroIO.Management.Contracts;

namespace RetroAdmin.Desktop.ViewModels;

public partial class UsersViewModel : ViewModelBase
{
    private readonly ManagementConnection _connection;

    public ObservableCollection<UserInfo> Users { get; } = new();
    public ObservableCollection<GroupInfo> Groups { get; } = new();

    /// <summary>
    /// The groups as tick boxes on the create form.
    /// </summary>
    public ObservableCollection<GroupChoice> NewUserGroups { get; } = new();

    /// <summary>
    /// The groups as tick boxes on the edit form, ticked for the selected user's groups.
    /// </summary>
    public ObservableCollection<GroupChoice> EditUserGroups { get; } = new();

    [ObservableProperty]
    private string _newDisplayName = string.Empty;

    [ObservableProperty]
    private string _newEmail = string.Empty;

    [ObservableProperty]
    private string _editDisplayName = string.Empty;

    [ObservableProperty]
    private string _editEmail = string.Empty;

    [ObservableProperty]
    private bool _editIsActive = true;

    [ObservableProperty]
    private string _newUsername = string.Empty;

    [ObservableProperty]
    private string _newPassword = string.Empty;

    [ObservableProperty]
    private bool _newAllowTnfs = true;

    [ObservableProperty]
    private bool _newAllowEconet;

    [ObservableProperty]
    private bool _newAllowDialUp;

    [ObservableProperty]
    private string _newDialUpAddress = string.Empty;

    [ObservableProperty]
    private string _newGroupName = string.Empty;

    [ObservableProperty]
    private UserInfo? _selectedUser;

    [ObservableProperty]
    private bool _editAllowTnfs = true;

    [ObservableProperty]
    private bool _editAllowEconet;

    [ObservableProperty]
    private bool _editAllowDialUp;

    /// <summary>
    /// The choices for a user's own right setting: groups lets the user's groups decide and is
    /// off when none grants it; allow and refuse decide for this user whatever the groups say.
    /// </summary>
    public static string[] RightChoices { get; } = { "groups", "allow", "refuse" };

    [ObservableProperty]
    private string _editXmsgFileServer = "groups";

    [ObservableProperty]
    private string _editXmsgConsole = "groups";

    [ObservableProperty]
    private string _editXmsgSync = "groups";

    [ObservableProperty]
    private string _editX25Call = "groups";

    [ObservableProperty]
    private string _editEthernetHub = "groups";

    [ObservableProperty]
    private string _editDialUpAddress = string.Empty;

    [ObservableProperty]
    private string _editPassword = string.Empty;

    // Econet file server space left to the user, in bytes; empty on the new-user form = the server's 263,172.
    [ObservableProperty]
    private string _newEconetFreeSpace = string.Empty;

    // Econet: may log in, but may not change the password or the boot option.
    [ObservableProperty]
    private bool _newEconetLowPrivilege;

    [ObservableProperty]
    private string _editEconetFreeSpace = string.Empty;

    [ObservableProperty]
    private bool _editEconetLowPrivilege;

    // Econet: the file server refuses this user's login with "Account locked".
    [ObservableProperty]
    private bool _newEconetLocked;

    [ObservableProperty]
    private bool _editEconetLocked;

    // Econet home and library folders (empty = the default), home disc number, and the discs the user may see as
    // a list of disc numbers such as 0, 1, 3.
    [ObservableProperty]
    private string _newEconetHome = string.Empty;

    [ObservableProperty]
    private string _newEconetLibrary = string.Empty;

    [ObservableProperty]
    private string _newEconetHomeDisc = string.Empty;

    [ObservableProperty]
    private string _newEconetDiscs = string.Empty;

    [ObservableProperty]
    private string _editEconetHome = string.Empty;

    [ObservableProperty]
    private string _editEconetLibrary = string.Empty;

    [ObservableProperty]
    private string _editEconetHomeDisc = string.Empty;

    [ObservableProperty]
    private string _editEconetDiscs = string.Empty;

    // TNFS logins by name check only this password, never the main one.
    [ObservableProperty]
    private string _newTnfsPassword = string.Empty;

    // Address ranges this user may use TNFS from, one per line; empty = every address.
    [ObservableProperty]
    private string _newTnfsAddresses = string.Empty;

    [ObservableProperty]
    private string _editTnfsPassword = string.Empty;

    [ObservableProperty]
    private bool _editClearTnfsPassword;

    [ObservableProperty]
    private string _editTnfsAddresses = string.Empty;

    // Whether the chosen user has a TNFS password, in words.
    [ObservableProperty]
    private string _editTnfsPasswordState = string.Empty;

    // The new name typed for the chosen user, and what the last rename did, in words.
    [ObservableProperty]
    private string _editNewName = string.Empty;

    [ObservableProperty]
    private string _renameMessage = string.Empty;

    public bool HasSelectedUser => SelectedUser != null;

    /// <summary>
    /// Creates the view model and starts the first load.
    /// </summary>
    /// <param name="connection">
    /// Connection to the server being managed.
    /// </param>
    public UsersViewModel(ManagementConnection connection)
    {
        _connection = connection;
        _ = LoadUsersAsync();
    }

    partial void OnSelectedUserChanged(UserInfo? value)
    {
        if (value == null)
        {
            EditAllowTnfs = true;
            EditAllowEconet = false;
            EditAllowDialUp = false;
            EditXmsgFileServer = "groups";
            EditXmsgConsole = "groups";
            EditXmsgSync = "groups";
            EditX25Call = "groups";
            EditEthernetHub = "groups";
            EditDialUpAddress = string.Empty;
            EditPassword = string.Empty;
            EditDisplayName = string.Empty;
            EditEmail = string.Empty;
            EditIsActive = true;
            EditEconetFreeSpace = string.Empty;
            EditEconetLowPrivilege = false;
            EditEconetLocked = false;
            EditEconetHome = string.Empty;
            EditEconetLibrary = string.Empty;
            EditEconetHomeDisc = string.Empty;
            EditEconetDiscs = string.Empty;
            EditTnfsPassword = string.Empty;
            EditClearTnfsPassword = false;
            EditTnfsAddresses = string.Empty;
            EditTnfsPasswordState = string.Empty;
            EditNewName = string.Empty;
        }
        else
        {
            EditNewName = string.Empty;
            EditAllowTnfs = value.AllowTnfs;
            EditAllowEconet = value.AllowEconet;
            EditAllowDialUp = value.AllowDialUp;
            EditXmsgFileServer = value.XmsgFileServer;
            EditXmsgConsole = value.XmsgConsole;
            EditXmsgSync = value.XmsgSync;
            EditX25Call = value.X25Call;
            EditEthernetHub = value.EthernetHub;
            EditDialUpAddress = value.DialUpAddress;
            EditPassword = string.Empty;
            EditDisplayName = value.DisplayName;
            EditEmail = value.Email;
            EditIsActive = value.IsActive;
            EditEconetFreeSpace = value.EconetFreeSpace.ToString(System.Globalization.CultureInfo.InvariantCulture);
            EditEconetLowPrivilege = value.EconetLowPrivilege;
            EditEconetLocked = value.EconetLocked;
            EditEconetHome = value.EconetHome;
            EditEconetLibrary = value.EconetLibrary;
            EditEconetHomeDisc = value.EconetHomeDisc.ToString(System.Globalization.CultureInfo.InvariantCulture);
            EditEconetDiscs = FormatDiscBits(value.EconetDiscs);
            EditTnfsPassword = string.Empty;
            EditClearTnfsPassword = false;
            EditTnfsAddresses = SettingsLines.FormatAddressRanges(value.TnfsAllowedAddresses);
            EditTnfsPasswordState = DescribeTnfsPassword(value.TnfsPasswordSet);
        }

        TickGroups(EditUserGroups, value?.GroupIds ?? []);

        OnPropertyChanged(nameof(HasSelectedUser));
    }

    /// <summary>
    /// Writes the discs a user may see as disc numbers, such as 0, 1, 3.
    /// </summary>
    /// <param name="bits">
    /// One bit per disc; bit 0 is disc 0.
    /// </param>
    /// <returns>
    /// The disc numbers, separated by a comma and a space; empty when there are none.
    /// </returns>
    public static string FormatDiscBits(ushort bits)
    {
        System.Text.StringBuilder text = new System.Text.StringBuilder();
        for (int disc = 0; disc < 16; disc++)
        {
            if ((bits & (1 << disc)) != 0)
            {
                if (text.Length > 0)
                {
                    text.Append(", ");
                }

                text.Append(disc);
            }
        }

        return text.ToString();
    }

    /// <summary>
    /// Reads the discs a user may see from disc numbers 0 to 15, separated by commas or spaces.
    /// </summary>
    /// <param name="text">
    /// What was typed.
    /// </param>
    /// <returns>
    /// One bit per disc, or null (keep the stored value) when the box is empty or holds something that is not a disc number.
    /// </returns>
    public static ushort? ParseDiscBits(string text)
    {
        string[] parts = text.Split(new[] { ',', ' ', '\t' }, System.StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0)
        {
            return null;
        }

        int bits = 0;
        for (int i = 0; i < parts.Length; i++)
        {
            if (!int.TryParse(parts[i], System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out int disc) || disc > 15)
            {
                return null;
            }

            bits |= 1 << disc;
        }

        return (ushort)bits;
    }

    /// <summary>
    /// Reads a disc number from 0 to 255.
    /// </summary>
    /// <param name="text">
    /// What was typed.
    /// </param>
    /// <returns>
    /// The disc number, or null (keep the stored value) when the box is empty or not a disc number.
    /// </returns>
    public static byte? ParseDiscNumber(string text)
    {
        return byte.TryParse(text.Trim(), System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out byte disc) ? disc : null;
    }

    /// <summary>
    /// Says in words whether a user has a TNFS password.
    /// </summary>
    /// <param name="set">
    /// True when the server says the user has one.
    /// </param>
    /// <returns>
    /// The line shown under the TNFS password box.
    /// </returns>
    public static string DescribeTnfsPassword(bool set)
    {
        return set
            ? "This user has a TNFS password. TNFS logins by name check only it, never the main password."
            : "No TNFS password: this user cannot log in over TNFS by name.";
    }

    /// <summary>
    /// Reads the Econet free space box: a whole number of bytes, or empty for no change (the server's default on a new user).
    /// </summary>
    /// <param name="text">
    /// What was typed; spaces, commas and dots used as thousands marks are ignored.
    /// </param>
    /// <returns>
    /// The number of bytes, or null when the box is empty or not a number.
    /// </returns>
    public static uint? ParseFreeSpace(string text)
    {
        string digits = text.Replace(" ", string.Empty).Replace(",", string.Empty).Replace(".", string.Empty);
        return uint.TryParse(digits, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out uint value) ? value : null;
    }

    [RelayCommand]
    private async Task LoadUsersAsync()
    {
        try
        {
            var usersResponse = await _connection.Api.GetUsersAsync();
            var groupsResponse = await _connection.Api.GetGroupsAsync();

            if (usersResponse == null || !usersResponse.Success || usersResponse.Data == null)
            {
                LogUi("Warning", "Could not load users from management API.");
                return;
            }

            if (groupsResponse == null || !groupsResponse.Success || groupsResponse.Data == null)
            {
                LogUi("Warning", "Could not load groups from management API.");
                return;
            }

            var users = usersResponse.Data.Users;
            var groups = groupsResponse.Data.Groups;
            var loadedUsers = new List<UserInfo>();
            var loadedGroups = new List<GroupInfo>();

            for (int i = 0; i < users.Count; i++)
            {
                var user = users[i];
                var userGroups = new List<string>();
                for (int j = 0; j < user.Groups.Count; j++)
                    userGroups.Add(user.Groups[j]);

                loadedUsers.Add(MapUser(user.UserId, user.Username, userGroups.ToArray(), user));
            }

            for (int i = 0; i < groups.Count; i++)
            {
                var group = groups[i];
                loadedGroups.Add(new GroupInfo
                {
                    GroupId = group.GroupId,
                    GroupName = group.GroupName,
                    MemberCount = group.MemberCount,
                    GrantsXmsgFileServer = group.GrantsXmsgFileServer,
                    GrantsXmsgConsole = group.GrantsXmsgConsole,
                    GrantsXmsgSync = group.GrantsXmsgSync,
                    GrantsX25Call = group.GrantsX25Call,
                    GrantsEthernetHub = group.GrantsEthernetHub,
                });
            }

            ApplyLoadedData(loadedUsers, loadedGroups, null);
        }
        catch (Exception ex)
        {
            LogUi("Error", $"Error loading users: {ex.Message}");
        }
    }

    /// <summary>
    /// Gets the page's tabs: the users, and the groups (the Server page layout, <see cref="PageSections"/>).
    /// </summary>
    public PageSections Sections { get; } = new PageSections(
        new PageSection("users", "Users", RetroFrame.Avalonia.Controls.LineIcons.Users),
        new PageSection("groups", "Groups", RetroFrame.Avalonia.Controls.LineIcons.Users));

    /// <summary>
    /// Gets or sets how the page opens a form; the view sets it to a blocking window. Unset, no form opens.
    /// </summary>
    public ShowFormHandler? ShowForm { get; set; }

    // "Create user" in the users list: a blocking form with Cancel and "Create user" (style guide: a short job with one
    // answer is a blocking dialog, as for the volumes and the disk packs). The page never
    // has a fixed new-user panel.
    [RelayCommand]
    private async Task CreateUserAsync()
    {
        ShowFormHandler? show = ShowForm;
        if (show == null)
        {
            return;
        }

        ClearNewUser();
        await show(new UserCreateForm(this), "Create a user", "Create user", SendNewUserAsync);
    }

    // Sends the form's user to the server: null when it was made, else the reason.
    private async Task<string?> SendNewUserAsync()
    {
        if (string.IsNullOrWhiteSpace(NewUsername) || string.IsNullOrWhiteSpace(NewPassword))
        {
            return "A user name and a password are needed.";
        }

        try
        {
            var request = new CreateUserRequest
            {
                Username = NewUsername,
                Password = NewPassword,
                DisplayName = string.IsNullOrWhiteSpace(NewDisplayName) ? NewUsername : NewDisplayName,
                Email = NewEmail,
                GroupIds = GroupChoice.CheckedIds(NewUserGroups),
                // The two boxes on the form.
                AllowTnfs = NewAllowTnfs,
                AllowEconet = NewAllowEconet,
                AllowDialUp = NewAllowDialUp,
                DialUpAddress = NewDialUpAddress.Trim(),
                EconetFreeSpace = ParseFreeSpace(NewEconetFreeSpace),
                EconetLowPrivilege = NewEconetLowPrivilege,
                EconetLocked = NewEconetLocked,
                EconetHome = NewEconetHome.Trim(),
                EconetLibrary = NewEconetLibrary.Trim(),
                EconetHomeDisc = ParseDiscNumber(NewEconetHomeDisc),
                EconetDiscs = ParseDiscBits(NewEconetDiscs),
                TnfsPassword = string.IsNullOrEmpty(NewTnfsPassword) ? null : NewTnfsPassword,
                TnfsAllowedAddresses = SettingsLines.ParseAddressRanges(NewTnfsAddresses),
            };

            ApiResponse<UserDto>? created = await _connection.Api.CreateUserAsync(request);
            if (created is not { Success: true })
            {
                return created?.Error?.Message ?? "Could not create the user.";
            }

            ClearNewUser();
            LogUi("Info", "User created.");
            await LoadUsersAsync();
            return null;
        }
        catch (Exception ex)
        {
            return "Error creating the user: " + ex.Message;
        }
    }

    // Empties the new-user fields, for a fresh form.
    private void ClearNewUser()
    {
        NewUsername = string.Empty;
        NewDisplayName = string.Empty;
        NewEmail = string.Empty;
        TickGroups(NewUserGroups, []);
        NewPassword = string.Empty;
        NewAllowTnfs = true;
        NewAllowEconet = false;
        NewAllowDialUp = false;
        NewDialUpAddress = string.Empty;
        NewEconetFreeSpace = string.Empty;
        NewEconetLowPrivilege = false;
        NewEconetLocked = false;
        NewEconetHome = string.Empty;
        NewEconetLibrary = string.Empty;
        NewEconetHomeDisc = string.Empty;
        NewEconetDiscs = string.Empty;
        NewTnfsPassword = string.Empty;
        NewTnfsAddresses = string.Empty;
    }

    [RelayCommand]
    private async Task SaveUserAsync()
    {
        if (SelectedUser == null)
            return;

        try
        {
            var request = new UpdateUserRequest
            {
                AllowTnfs = EditAllowTnfs,
                AllowEconet = EditAllowEconet,
                AllowDialUp = EditAllowDialUp,
                XmsgFileServer = EditXmsgFileServer,
                XmsgConsole = EditXmsgConsole,
                XmsgSync = EditXmsgSync,
                X25Call = EditX25Call,
                EthernetHub = EditEthernetHub,
                // Empty clears a fixed address: the pool is used again.
                DialUpAddress = EditDialUpAddress.Trim(),
                DisplayName = EditDisplayName,
                Email = EditEmail,
                IsActive = EditIsActive,
                GroupIds = GroupChoice.CheckedIds(EditUserGroups),
                // Empty keeps the stored value.
                EconetFreeSpace = ParseFreeSpace(EditEconetFreeSpace),
                EconetLowPrivilege = EditEconetLowPrivilege,
                EconetLocked = EditEconetLocked,
                // An empty folder goes back to the default.
                EconetHome = EditEconetHome.Trim(),
                EconetLibrary = EditEconetLibrary.Trim(),
                EconetHomeDisc = ParseDiscNumber(EditEconetHomeDisc),
                EconetDiscs = ParseDiscBits(EditEconetDiscs),
                // A new TNFS password wins over clearing it; the server refuses both together.
                NewTnfsPassword = string.IsNullOrEmpty(EditTnfsPassword) ? null : EditTnfsPassword,
                ClearTnfsPassword = string.IsNullOrEmpty(EditTnfsPassword) && EditClearTnfsPassword ? true : null,
                TnfsAllowedAddresses = SettingsLines.ParseAddressRanges(EditTnfsAddresses),
            };

            ApiResponse<UserDto>? updated = await _connection.Api.UpdateUserAsync(SelectedUser.UserId, request);
            if (updated is not { Success: true })
            {
                LogUi("Warning", updated?.Error?.Message ?? "Could not save the user.");
                return;
            }

            if (!string.IsNullOrWhiteSpace(EditPassword))
                await _connection.Api.ChangePasswordAsync(SelectedUser.UserId, EditPassword);

            EditPassword = string.Empty;
            EditTnfsPassword = string.Empty;
            EditClearTnfsPassword = false;
            LogUi("Info", $"User '{SelectedUser.Username}' updated.");
            await LoadUsersAsync();
        }
        catch (Exception ex)
        {
            LogUi("Error", $"Error saving user: {ex.Message}");
        }
    }

    /// <summary>
    /// Says in plain words what a user rename changed and what it could not change.
    /// </summary>
    /// <param name="result">
    /// The server's answer to the rename.
    /// </param>
    /// <returns>
    /// One line for the result, then one line for each thing that was not changed.
    /// </returns>
    public static string DescribeRename(RenameUserResultDto result)
    {
        System.Text.StringBuilder text = new System.Text.StringBuilder();
        text.Append(result.OldName).Append(" is now ").Append(result.NewName).Append(": ")
            .Append(result.FoldersMoved.Count).Append(result.FoldersMoved.Count == 1 ? " folder moved, " : " folders moved, ")
            .Append(result.OwnersChanged).Append(result.OwnersChanged == 1 ? " file owner changed." : " file owners changed.");
        for (int i = 0; i < result.NotChanged.Count; i++)
        {
            RenameUserProblemDto problem = result.NotChanged[i];
            text.Append('\n').Append("Not changed on ").Append(problem.Storage).Append(": ")
                .Append(problem.Path).Append(" (").Append(problem.Reason).Append(')');
        }

        for (int i = 0; i < result.FoldersMoved.Count; i++)
            text.Append('\n').Append("Moved: ").Append(result.FoldersMoved[i]);

        return text.ToString();
    }

    // Renames the user in the store, moves users/OLD to users/NEW and rewrites file owners on every storage.
    [RelayCommand]
    private async Task RenameUserAsync()
    {
        if (SelectedUser == null)
            return;
        string newName = EditNewName.Trim();
        if (newName.Length == 0)
        {
            _connection.RaiseError("Type the new name first.");
            return;
        }

        try
        {
            ApiResponse<RenameUserResultDto>? answer = await _connection.Api.RenameUserAsync(SelectedUser.UserId, newName);
            if (answer is not { Success: true } || answer.Data == null)
            {
                _connection.RaiseError(answer?.Error?.Message ?? "Could not rename the user.");
                return;
            }

            RenameMessage = DescribeRename(answer.Data);
            LogUi("Info", RenameMessage);
            string userId = SelectedUser.UserId;
            await LoadUsersAsync();
            for (int i = 0; i < Users.Count; i++)
            {
                if (Users[i].UserId == userId)
                {
                    SelectedUser = Users[i];
                    break;
                }
            }
        }
        catch (Exception ex)
        {
            _connection.RaiseError("Error renaming the user: " + ex.Message);
        }
    }

    // "Create group" in the groups list: a blocking form with Cancel and "Create group", as for a user.
    [RelayCommand]
    private async Task CreateGroupAsync()
    {
        ShowFormHandler? show = ShowForm;
        if (show == null)
        {
            return;
        }

        NewGroupName = string.Empty;
        await show(new GroupCreateForm(this), "Create a group", "Create group", SendNewGroupAsync);
    }

    // Sends the form's group to the server: null when it was made, else the reason. The answer must be
    // read, or a refused group looks made.
    private async Task<string?> SendNewGroupAsync()
    {
        if (string.IsNullOrWhiteSpace(NewGroupName))
        {
            return "A group name is needed.";
        }

        try
        {
            var request = new CreateGroupRequest { GroupName = NewGroupName.Trim() };
            ApiResponse<GroupDto>? created = await _connection.Api.CreateGroupAsync(request);
            if (created is not { Success: true })
            {
                return created?.Error?.Message ?? "Could not create the group.";
            }

            NewGroupName = string.Empty;
            LogUi("Info", "Group created.");
            await LoadUsersAsync();
            return null;
        }
        catch (Exception ex)
        {
            return "Error creating the group: " + ex.Message;
        }
    }

    // Delete in a user's row: the row asks "Delete this user? [Delete] [Keep]" first (style guide section 7).
    [RelayCommand]
    private void AskDeleteUser(UserInfo row) => ConfirmableRow.AskOnly(Users, row);

    // Delete in a group's row: the row asks first.
    [RelayCommand]
    private void AskDeleteGroup(GroupInfo row) => ConfirmableRow.AskOnly(Groups, row);

    // Keep in the row's question: nothing is deleted.
    [RelayCommand]
    private void KeepRow(ConfirmableRow row) => row.IsConfirmingDelete = false;

    // Delete in the row's question. A row that is not asking is refused, so the question cannot be skipped.
    [RelayCommand]
    private async Task DeleteUserAsync(UserInfo row)
    {
        if (!row.IsConfirmingDelete)
            return;

        row.IsConfirmingDelete = false;
        try
        {
            await _connection.Api.DeleteUserAsync(row.UserId);
            LogUi("Info", "User deleted.");
            await LoadUsersAsync();
        }
        catch (Exception ex)
        {
            LogUi("Error", $"Error deleting user: {ex.Message}");
        }
    }

    [RelayCommand]
    private async Task DeleteGroupAsync(GroupInfo row)
    {
        if (!row.IsConfirmingDelete)
            return;

        row.IsConfirmingDelete = false;
        try
        {
            await _connection.Api.DeleteGroupAsync(row.GroupId);
            LogUi("Info", "Group deleted.");
            await LoadUsersAsync();
        }
        catch (Exception ex)
        {
            LogUi("Error", $"Error deleting group: {ex.Message}");
        }
    }

    // A tick in a group's row saves that group's four grants at once (groups only grant).
    [RelayCommand]
    private async Task SaveGroupRightsAsync(GroupInfo row)
    {
        try
        {
            ApiResponse<GroupDto>? saved = await _connection.Api.SetGroupRightsAsync(row.GroupId, new GroupRightsRequest
            {
                GrantsXmsgFileServer = row.GrantsXmsgFileServer,
                GrantsXmsgConsole = row.GrantsXmsgConsole,
                GrantsXmsgSync = row.GrantsXmsgSync,
                GrantsX25Call = row.GrantsX25Call,
                GrantsEthernetHub = row.GrantsEthernetHub,
            });
            if (saved is not { Success: true })
                LogUi("Warning", saved?.Error?.Message ?? "Could not save the group's rights.");
            else
                LogUi("Info", "Rights saved for group " + row.GroupName + ".");
        }
        catch (Exception ex)
        {
            LogUi("Error", $"Error saving the group's rights: {ex.Message}");
        }
    }

    private void ApplyLoadedData(List<UserInfo> users, List<GroupInfo> groups, string? selectedUserId)
    {
        Dispatcher.UIThread.Post(() =>
        {
            Users.Clear();
            for (int i = 0; i < users.Count; i++)
                Users.Add(users[i]);

            Groups.Clear();
            for (int i = 0; i < groups.Count; i++)
                Groups.Add(groups[i]);

            NewUserGroups.Clear();
            EditUserGroups.Clear();
            for (int i = 0; i < groups.Count; i++)
            {
                NewUserGroups.Add(new GroupChoice { GroupId = groups[i].GroupId, GroupName = groups[i].GroupName });
                EditUserGroups.Add(new GroupChoice { GroupId = groups[i].GroupId, GroupName = groups[i].GroupName });
            }

            TickGroups(EditUserGroups, SelectedUser?.GroupIds ?? []);

            if (selectedUserId != null)
            {
                for (int i = 0; i < Users.Count; i++)
                {
                    if (Users[i].UserId == selectedUserId)
                    {
                        SelectedUser = Users[i];
                        break;
                    }
                }
            }
        });
    }

    /// <summary>
    /// Surfaces a message to the user through the connection's status channel.
    /// </summary>
    /// <param name="level">
    /// Severity, for the caller's benefit.
    /// </param>
    /// <param name="message">
    /// Text to show.
    /// </param>
    /// <remarks>
    /// Both previous implementations were dead ends: one published into the log of the server
    /// hosted in this process, and the REST one wrote to a console a windowed application does
    /// not have.
    /// </remarks>
    // Normal news goes to the bottom row; a warning or an error goes to the red strip at the top of the page.
    private void LogUi(string level, string message)
    {
        if (level == "Info")
            _connection.RaiseStatus(message);
        else
            _connection.RaiseError(message);
    }


    /// <summary>
    /// Turns a user DTO into the row shape the grid binds to.
    /// </summary>
    /// <param name="userId">
    /// User identifier.
    /// </param>
    /// <param name="username">
    /// User name.
    /// </param>
    /// <param name="groups">
    /// Names of the groups the user belongs to.
    /// </param>
    /// <param name="user">
    /// The DTO.
    /// </param>
    /// <returns>
    /// The row.
    /// </returns>
    private static UserInfo MapUser(string userId, string username, string[] groups, UserDto user) =>
        new()
        {
            UserId = userId,
            Username = username,
            Groups = groups,
            GroupIds = user.GroupIds.ToArray(),
            DisplayName = user.DisplayName,
            Email = user.Email ?? string.Empty,
            IsActive = user.IsActive,
            AllowTnfs = user.AllowTnfs,
            AllowEconet = user.AllowEconet,
            EconetFreeSpace = user.EconetFreeSpace,
            EconetLowPrivilege = user.EconetLowPrivilege,
            EconetLocked = user.EconetLocked,
            EconetHome = user.EconetHome,
            EconetLibrary = user.EconetLibrary,
            EconetHomeDisc = user.EconetHomeDisc,
            EconetDiscs = user.EconetDiscs,
            TnfsPasswordSet = user.TnfsPasswordSet,
            TnfsAllowedAddresses = user.TnfsAllowedAddresses,
            AllowDialUp = user.AllowDialUp,
            XmsgFileServer = user.XmsgFileServer,
            XmsgConsole = user.XmsgConsole,
            XmsgSync = user.XmsgSync,
            X25Call = user.X25Call,
            EthernetHub = user.EthernetHub,
            DialUpAddress = user.DialUpAddress ?? string.Empty,
            LastLoginDialUpAt = user.LastLoginDialUpAt,
            LastLoginAt = user.LastLoginAt,
            LastLoginTnfsAt = user.LastLoginTnfsAt,
            LastLoginEconetAt = user.LastLoginEconetAt,
            LastFailedLoginAt = user.LastFailedLoginAt,
        };

    /// <summary>
    /// Ticks exactly the groups whose ids are given.
    /// </summary>
    /// <param name="choices">
    /// The tick boxes.
    /// </param>
    /// <param name="ids">
    /// The ids to tick.
    /// </param>
    public static void TickGroups(System.Collections.Generic.IList<GroupChoice> choices, string[] ids)
    {
        for (int i = 0; i < choices.Count; i++)
        {
            choices[i].IsChecked = Array.IndexOf(ids, choices[i].GroupId) >= 0;
        }
    }
}

/// <summary>
/// The form to create a user; its fields are the page's new-user fields.
/// </summary>
/// <param name="Page">
/// The Users and Groups page.
/// </param>
public sealed record UserCreateForm(UsersViewModel Page);

/// <summary>
/// The form to create a group; its field is the page's new group name.
/// </summary>
/// <param name="Page">
/// The Users and Groups page.
/// </param>
public sealed record GroupCreateForm(UsersViewModel Page);
