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
using System.Globalization;
using System.Reflection;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using RetroAdmin.Desktop.Services.ServerControl;
using RetroIO.Management.Contracts;

namespace RetroAdmin.Desktop.ViewModels;

/// <summary>
/// The "Norsk Data Disk Packs" page: the packs the COSMOS file server offers, adding a folder or a disk image as
/// a pack, and finding and mounting a floppy from the Norsk Data software archive.
/// </summary>
/// <remarks>
/// The packs and their rules are RetroIO's (management API <c>api/v1/cosmos-packs</c> and <c>api/v1/archive</c>,
/// RetroIO cd84e79). Every change applies at once. A machine writes a pack name before the user, as in
/// (PACK-TWO:BOB)FILE:SYMB; with no pack name it gets the first pack in the list.
/// </remarks>
public partial class CosmosPacksViewModel : ViewModelBase
{
    private readonly ManagementConnection _connection;

    [ObservableProperty]
    private PackRow? _selectedPack;

    [ObservableProperty]
    private string _newName = string.Empty;

    [ObservableProperty]
    private bool _confirmingRemove;

    [ObservableProperty]
    private bool _addFromImage = true;

    [ObservableProperty]
    private string _addPath = string.Empty;

    [ObservableProperty]
    private string _addName = string.Empty;

    [ObservableProperty]
    private bool _addReadOnly = true;

    [ObservableProperty]
    private bool _addSecurity = true;

    [ObservableProperty]
    private string _searchText = string.Empty;

    [ObservableProperty]
    private ArchiveRow? _selectedImage;

    [ObservableProperty]
    private string _mountName = string.Empty;

    [ObservableProperty]
    private bool _mountSecurity = true;

    [ObservableProperty]
    private string _searchMessage = string.Empty;

    [ObservableProperty]
    private string _message = string.Empty;

    [ObservableProperty]
    private bool _fileServerOn = true;

    /// <summary>
    /// Creates the page and starts the first load.
    /// </summary>
    /// <param name="connection">
    /// Connection to the server being managed.
    /// </param>
    public CosmosPacksViewModel(ManagementConnection connection)
    {
        _connection = connection;
        Picker = new ServerFilePickerViewModel(connection);

        // The picker's answer goes into the path box; the person still presses Add.
        Picker.Picked += path => AddPath = path;
        _ = LoadPacksAsync();
    }

    /// <summary>
    /// Gets the picker for a folder or a disk image on the server computer, instead of typing a path.
    /// </summary>
    public ServerFilePickerViewModel Picker { get; }

    /// <summary>
    /// Opens the picker for what the add form wants: a disk image file or a folder.
    /// </summary>
    /// <returns>
    /// A task that completes when the picker shows the allowed top folders.
    /// </returns>
    [RelayCommand]
    private Task BrowseAsync() => Picker.OpenAsync(!AddFromImage);

    /// <summary>
    /// Gets the packs, the default one first.
    /// </summary>
    public ObservableCollection<PackRow> Packs { get; } = new();

    /// <summary>
    /// Gets the archive search results.
    /// </summary>
    public ObservableCollection<ArchiveRow> SearchResults { get; } = new();

    /// <summary>
    /// Gets the server's explanation of the security switch.
    /// </summary>
    public string SecurityHelp { get; } = Describe(typeof(CosmosPackDto), nameof(CosmosPackDto.Security));

    /// <summary>
    /// Gets the server's explanation of the read-only switch.
    /// </summary>
    public string ReadOnlyHelp { get; } = Describe(typeof(CosmosPackDto), nameof(CosmosPackDto.ReadOnly));

    /// <summary>
    /// Gets the server's explanation of the default pack.
    /// </summary>
    public string DefaultHelp { get; } = Describe(typeof(CosmosPackDto), nameof(CosmosPackDto.IsDefault));

    /// <summary>
    /// Gets the server's explanation of a folder pack.
    /// </summary>
    public string FolderHelp { get; } = Describe(typeof(CosmosPackAddRequest), nameof(CosmosPackAddRequest.Folder));

    /// <summary>
    /// Gets the server's explanation of an image pack.
    /// </summary>
    public string ImageHelp { get; } = Describe(typeof(CosmosPackAddRequest), nameof(CosmosPackAddRequest.Image));

    /// <summary>
    /// Gets the server's explanation of the name given when adding.
    /// </summary>
    public string NameHelp { get; } = Describe(typeof(CosmosPackAddRequest), nameof(CosmosPackAddRequest.NameOverride));

    /// <summary>
    /// Gets the server's explanation of the read-only choice when adding.
    /// </summary>
    public string AddReadOnlyHelp { get; } = Describe(typeof(CosmosPackAddRequest), nameof(CosmosPackAddRequest.ReadOnly));

    /// <summary>
    /// Gets the server's explanation of the name given when mounting from the archive.
    /// </summary>
    public string MountNameHelp { get; } = Describe(typeof(ArchiveMountRequest), nameof(ArchiveMountRequest.NameOverride));

    /// <summary>
    /// Gets the help line for the path box, which depends on whether a folder or an image is being added.
    /// </summary>
    public string AddPathHelp => AddFromImage ? ImageHelp : FolderHelp;

    /// <summary>
    /// Gets the watermark of the path box.
    /// </summary>
    public string AddPathWatermark => AddFromImage ? "a disk image file, for example D:\\nd\\sintran.img" : "a folder holding one folder per user";

    /// <summary>
    /// Turns the server's word for where a pack comes from into plain words.
    /// </summary>
    /// <param name="kind">
    /// The server's value: single, folder, image or archive.
    /// </param>
    /// <returns>
    /// The plain words, or the value as it came when it is none of those.
    /// </returns>
    public static string DescribeKind(string kind)
    {
        switch ((kind ?? string.Empty).Trim().ToLowerInvariant())
        {
            case "single":
                return "The file server's own storage";
            case "folder":
                return "A folder on the server computer";
            case "image":
                return "A disk image on the server computer";
            case "archive":
                return "A floppy from the Norsk Data archive";
            default:
                return kind ?? string.Empty;
        }
    }

    /// <summary>
    /// Writes a size in bytes the way people read it.
    /// </summary>
    /// <param name="bytes">
    /// The size in bytes.
    /// </param>
    /// <returns>
    /// For example "512 bytes", "320 KB" or "75.0 MB" (1 KB = 1024 bytes).
    /// </returns>
    public static string FormatSize(long bytes)
    {
        if (bytes < 1024)
        {
            return bytes.ToString(CultureInfo.InvariantCulture) + " bytes";
        }

        if (bytes < 1024L * 1024L)
        {
            return (bytes / 1024L).ToString(CultureInfo.InvariantCulture) + " KB";
        }

        return (bytes / (1024.0 * 1024.0)).ToString("0.0", CultureInfo.InvariantCulture) + " MB";
    }

    /// <summary>
    /// Builds the request to add a pack from the page's add form.
    /// </summary>
    /// <param name="fromImage">
    /// True for a disk image file, false for a folder.
    /// </param>
    /// <param name="path">
    /// The image file or the folder.
    /// </param>
    /// <param name="name">
    /// The pack name; empty for an image means the name written in it.
    /// </param>
    /// <param name="readOnly">
    /// Whether every change is refused.
    /// </param>
    /// <param name="security">
    /// Whether only users in the shared user list get in.
    /// </param>
    /// <returns>
    /// The request. Every rule (a folder needs a name, a taken name, a file that cannot be opened) is the server's.
    /// </returns>
    public static CosmosPackAddRequest BuildAddRequest(bool fromImage, string path, string name, bool readOnly, bool security)
    {
        string place = (path ?? string.Empty).Trim();
        return new CosmosPackAddRequest
        {
            Folder = fromImage ? string.Empty : place,
            Image = fromImage ? place : string.Empty,
            ArchiveMd5 = string.Empty,
            ReadOnly = readOnly,
            NameOverride = (name ?? string.Empty).Trim().ToUpperInvariant(),
            Security = security,
        };
    }

    /// <summary>
    /// Reads the packs from the server again, for an open page whose file server was just switched on or off.
    /// </summary>
    /// <returns>
    /// A task that completes when the list is filled, or emptied when the file server is off.
    /// </returns>
    public Task ReloadAsync() => ReadPacksAsync(false);

    /// <summary>
    /// Reads the packs from the server.
    /// </summary>
    /// <returns>
    /// A task that completes when the list is filled.
    /// </returns>
    [RelayCommand]
    private Task LoadPacksAsync() => ReadPacksAsync(true);

    // Reads the packs; with sayWhy false a file server that is off only empties the list, with no red error strip (the
    // reload after a switch on the Modules page, which is not about this page).
    private async Task ReadPacksAsync(bool sayWhy)
    {
        if (!_connection.IsAuthenticated)
        {
            _connection.RaiseError("Not connected.");
            return;
        }

        ApiResponse<List<CosmosPackDto>>? response = await _connection.Api.GetCosmosPacksAsync();
        if (response is not { Success: true, Data: not null })
        {
            // The server answers 404 when the COSMOS file server is switched off. The packs read before go too: left in
            // the list, the page showed packs nobody served (found 2026-12-26 by LiveServerWindowTests).
            FileServerOn = false;
            Packs.Clear();
            SelectedPack = null;
            if (!sayWhy)
            {
                return;
            }

            _connection.RaiseError(response?.Error?.Message
                ?? "Could not read the packs. Is the Norsk Data file server switched on (XMSG Node page)?");
            return;
        }

        FileServerOn = true;
        Show(response.Data);
        Message = string.Empty;
    }

    /// <summary>
    /// Gives the chosen pack a new name.
    /// </summary>
    /// <returns>
    /// A task that completes when the server has answered.
    /// </returns>
    [RelayCommand]
    private async Task RenameAsync()
    {
        PackRow? pack = SelectedPack;
        if (pack == null)
        {
            return;
        }

        string name = (NewName ?? string.Empty).Trim().ToUpperInvariant();
        await ApplyAsync(_connection.Api.RenameCosmosPackAsync(pack.Name, name), "Renamed " + pack.Name + " to " + name + ".", name);
    }

    /// <summary>
    /// Sends a pack's read-only switch as the page now shows it.
    /// </summary>
    /// <param name="pack">
    /// The pack whose switch was clicked.
    /// </param>
    /// <returns>
    /// A task that completes when the server has answered.
    /// </returns>
    [RelayCommand]
    private async Task SetReadOnlyAsync(PackRow? pack)
    {
        if (pack == null)
        {
            return;
        }

        await ApplyAsync(
            _connection.Api.SetCosmosPackReadOnlyAsync(pack.Name, pack.ReadOnly),
            pack.Name + (pack.ReadOnly ? " is read-only now." : " can be written now."),
            pack.Name);
    }

    /// <summary>
    /// Sends a pack's security switch as the page now shows it.
    /// </summary>
    /// <param name="pack">
    /// The pack whose switch was clicked.
    /// </param>
    /// <returns>
    /// A task that completes when the server has answered.
    /// </returns>
    [RelayCommand]
    private async Task SetSecurityAsync(PackRow? pack)
    {
        if (pack == null)
        {
            return;
        }

        await ApplyAsync(
            _connection.Api.SetCosmosPackSecurityAsync(pack.Name, pack.Security),
            pack.Name + (pack.Security ? ": only known users get in now." : ": any user name with a folder gets in now."),
            pack.Name);
    }

    /// <summary>
    /// Asks before removing: the first press shows the question, the second removes.
    /// </summary>
    [RelayCommand]
    private void AskRemove()
    {
        ConfirmingRemove = SelectedPack != null;
    }

    /// <summary>
    /// Takes back the remove question.
    /// </summary>
    [RelayCommand]
    private void CancelRemove()
    {
        ConfirmingRemove = false;
    }

    /// <summary>
    /// Removes the chosen pack from the file server. Its files are not deleted.
    /// </summary>
    /// <returns>
    /// A task that completes when the server has answered.
    /// </returns>
    [RelayCommand]
    private async Task RemoveAsync()
    {
        ConfirmingRemove = false;
        PackRow? pack = SelectedPack;
        if (pack == null)
        {
            return;
        }

        await ApplyAsync(_connection.Api.RemoveCosmosPackAsync(pack.Name), pack.Name + " is no longer offered.", null);
    }

    /// <summary>
    /// Adds the folder or disk image from the add form as a pack.
    /// </summary>
    /// <returns>
    /// A task that completes when the server has answered.
    /// </returns>
    [RelayCommand]
    private async Task AddAsync()
    {
        CosmosPackAddRequest request = BuildAddRequest(AddFromImage, AddPath, AddName, AddReadOnly, AddSecurity);
        bool added = await ApplyAsync(_connection.Api.AddCosmosPackAsync(request), "Added.", null);
        if (added)
        {
            AddPath = string.Empty;
            AddName = string.Empty;
        }
    }

    /// <summary>
    /// Searches the Norsk Data archive.
    /// </summary>
    /// <returns>
    /// A task that completes when the results are shown.
    /// </returns>
    [RelayCommand]
    private async Task SearchAsync()
    {
        if (!_connection.IsAuthenticated)
        {
            _connection.RaiseError("Not connected.");
            return;
        }

        SearchMessage = "Searching...";
        ApiResponse<List<ArchiveImageDto>>? response = await _connection.Api.SearchArchiveAsync((SearchText ?? string.Empty).Trim());
        SearchResults.Clear();
        if (response is not { Success: true, Data: not null })
        {
            _connection.RaiseError(response?.Error?.Message ?? "Could not read the Norsk Data archive.");
            return;
        }

        for (int i = 0; i < response.Data.Count; i++)
        {
            SearchResults.Add(new ArchiveRow(response.Data[i]));
        }

        SearchMessage = response.Data.Count == 1 ? "1 image found." : response.Data.Count.ToString(CultureInfo.InvariantCulture) + " images found.";
    }

    /// <summary>
    /// Mounts the chosen archive image as a read-only pack.
    /// </summary>
    /// <returns>
    /// A task that completes when the server has answered.
    /// </returns>
    [RelayCommand]
    private async Task MountAsync()
    {
        ArchiveRow? image = SelectedImage;
        if (image == null)
        {
            _connection.RaiseError("Pick an image in the list first.");
            return;
        }

        ArchiveMountRequest request = new ArchiveMountRequest
        {
            NameOverride = (MountName ?? string.Empty).Trim().ToUpperInvariant(),
            Security = MountSecurity,
        };
        bool mounted = await ApplyAsync(_connection.Api.MountArchiveImageAsync(image.Md5, request), "Mounted " + image.Title + ".", null);
        if (mounted)
        {
            MountName = string.Empty;
        }
    }

    partial void OnSelectedPackChanged(PackRow? value)
    {
        NewName = value?.Name ?? string.Empty;
        ConfirmingRemove = false;
    }

    partial void OnAddFromImageChanged(bool value)
    {
        // The usual choice: an image is read-only, a folder is writable (CosmosPackAddRequest.ReadOnly).
        AddReadOnly = value;
        OnPropertyChanged(nameof(AddPathHelp));
        OnPropertyChanged(nameof(AddPathWatermark));
    }

    private static string Describe(Type type, string property)
    {
        PropertyInfo? info = type.GetProperty(property);
        DescriptionAttribute? description = info?.GetCustomAttribute<DescriptionAttribute>();
        return description?.Description ?? string.Empty;
    }

    private async Task<bool> ApplyAsync(Task<ApiResponse<List<CosmosPackDto>>?> call, string done, string? select)
    {
        if (!_connection.IsAuthenticated)
        {
            _connection.RaiseError("Not connected.");
            return false;
        }

        ApiResponse<List<CosmosPackDto>>? response = await call;
        if (response is not { Success: true, Data: not null })
        {
            _connection.RaiseError("Not done: " + (response?.Error?.Message ?? "the server did not answer."));
            await LoadPacksAsync();
            _connection.RaiseError("Not done: " + (response?.Error?.Message ?? "the server did not answer."));
            return false;
        }

        Show(response.Data, select);
        Message = done;
        return true;
    }

    private void Show(List<CosmosPackDto> packs, string? select = null)
    {
        string? keep = select ?? SelectedPack?.Name;
        Packs.Clear();
        PackRow? pick = null;
        for (int i = 0; i < packs.Count; i++)
        {
            PackRow row = new PackRow(packs[i]);
            Packs.Add(row);
            if (string.Equals(row.Name, keep, StringComparison.OrdinalIgnoreCase))
            {
                pick = row;
            }
        }

        SelectedPack = pick;
    }
}

/// <summary>
/// One pack as the page shows it.
/// </summary>
public partial class PackRow : ObservableObject
{
    [ObservableProperty]
    private bool _readOnly;

    [ObservableProperty]
    private bool _security;

    /// <summary>
    /// Creates the row from what the server sent.
    /// </summary>
    /// <param name="pack">
    /// The pack.
    /// </param>
    public PackRow(CosmosPackDto pack)
    {
        Name = pack.Name;
        Kind = pack.Kind;
        Source = pack.Source;
        _readOnly = pack.ReadOnly;
        AlwaysReadOnly = pack.AlwaysReadOnly;
        _security = pack.Security;
        IsDefault = pack.IsDefault;
        Saved = pack.Saved;
    }

    /// <summary>
    /// Gets the pack name, in capitals.
    /// </summary>
    public string Name { get; }

    /// <summary>
    /// Gets the server's word for where the pack comes from.
    /// </summary>
    public string Kind { get; }

    /// <summary>
    /// Gets the folder, the image file, or the archive checksum.
    /// </summary>
    public string Source { get; }

    /// <summary>
    /// Gets a value indicating whether the pack can only ever be read (a packed or archive image).
    /// </summary>
    public bool AlwaysReadOnly { get; }

    /// <summary>
    /// Gets a value indicating whether this is the pack a machine gets when it names none.
    /// </summary>
    public bool IsDefault { get; }

    /// <summary>
    /// Gets a value indicating whether the pack comes back after a restart.
    /// </summary>
    public bool Saved { get; }

    /// <summary>
    /// Gets a value indicating whether the read-only switch can be changed.
    /// </summary>
    public bool CanChangeReadOnly => !AlwaysReadOnly;

    /// <summary>
    /// Gets where the pack comes from, in plain words.
    /// </summary>
    public string KindText => CosmosPacksViewModel.DescribeKind(Kind);

    /// <summary>
    /// Gets the short state line under the name.
    /// </summary>
    public string Badges =>
        (IsDefault ? "Default pack   " : string.Empty)
        + (ReadOnly ? "Read-only" : "Read and write")
        + (Security ? "   Known users only" : "   Open to all")
        + (Saved ? string.Empty : "   Lost when the server stops");

    /// <summary>
    /// Gets what a machine writes to reach a user's file on this pack.
    /// </summary>
    public string Example => "(" + Name + ":BOB)FILE:SYMB";

    partial void OnReadOnlyChanged(bool value)
    {
        OnPropertyChanged(nameof(Badges));
    }

    partial void OnSecurityChanged(bool value)
    {
        OnPropertyChanged(nameof(Badges));
    }
}

/// <summary>
/// One image found in the Norsk Data archive.
/// </summary>
public class ArchiveRow
{
    /// <summary>
    /// Creates the row from what the server sent.
    /// </summary>
    /// <param name="image">
    /// The image.
    /// </param>
    public ArchiveRow(ArchiveImageDto image)
    {
        Md5 = image.Md5;
        Id = image.Id;
        PackName = image.PackName;
        ImageName = image.ImageName;
        Product = image.Product;
        SizeBytes = image.SizeBytes;
        Kind = image.Kind;
    }

    /// <summary>
    /// Gets the checksum the image is mounted by.
    /// </summary>
    public string Md5 { get; }

    /// <summary>
    /// Gets the archive's own id.
    /// </summary>
    public string Id { get; }

    /// <summary>
    /// Gets the pack name written in the image, or empty.
    /// </summary>
    public string PackName { get; }

    /// <summary>
    /// Gets the image's file name in the archive.
    /// </summary>
    public string ImageName { get; }

    /// <summary>
    /// Gets the Norsk Data product number, or empty.
    /// </summary>
    public string Product { get; }

    /// <summary>
    /// Gets the unpacked size in bytes.
    /// </summary>
    public long SizeBytes { get; }

    /// <summary>
    /// Gets the kind of medium, for example floppy.
    /// </summary>
    public string Kind { get; }

    /// <summary>
    /// Gets the main line: the pack name, or the image name when the archive lists no pack name.
    /// </summary>
    public string Title => string.IsNullOrEmpty(PackName) ? ImageName : PackName;

    /// <summary>
    /// Gets the detail line that tells images with the same name apart.
    /// </summary>
    public string Details
    {
        get
        {
            string text = string.IsNullOrEmpty(PackName) ? "no pack name" : ImageName;
            if (!string.IsNullOrEmpty(Product))
            {
                text += "   product " + Product;
            }

            return text + "   " + CosmosPacksViewModel.FormatSize(SizeBytes) + " " + Kind + "   id " + Id;
        }
    }
}
