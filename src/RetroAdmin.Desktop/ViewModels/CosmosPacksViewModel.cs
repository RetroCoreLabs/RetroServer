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
/// The "Norsk Data Disk Packs" page: the packs the COSMOS file server offers, in a grid with one row per pack; adding a
/// folder or a disk image as a pack, changing a pack and removing one, each through a form or a question; and finding
/// and mounting a floppy from the Norsk Data software archive.
/// </summary>
/// <remarks>
/// <para>
/// The packs and their rules are RetroIO's (management API <c>api/v1/cosmos-packs</c> and <c>api/v1/archive</c>,
/// RetroIO cd84e79). Every change applies at once: RetroIO's CosmosPackHost changes the running file server's packs. A
/// machine writes a pack name before the user, as in (PACK-TWO:BOB)FILE:SYMB; with no pack name it gets the first pack
/// in the list.
/// </para>
/// <para>
/// Until 2026-12-26 the page was a list with the chosen pack's switches beside it and an add form always on the page.
/// Ronny asked for the same grid and forms as the mounted volumes: Add, Edit and Remove each open a form or a question
/// with Cancel.
/// </para>
/// </remarks>
public partial class CosmosPacksViewModel : ViewModelBase
{
    private readonly ManagementConnection _connection;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SelectedExample))]
    private PackRow? _selectedPack;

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
        _ = LoadPacksAsync();
    }

    /// <summary>
    /// Gets the packs, the default one first.
    /// </summary>
    public ObservableCollection<PackRow> Packs { get; } = new();

    /// <summary>
    /// Gets what a machine writes to reach BOB's file on the chosen pack, or empty when none is chosen.
    /// </summary>
    public string SelectedExample => SelectedPack?.Example ?? string.Empty;

    /// <summary>
    /// Gets the archive search results.
    /// </summary>
    public ObservableCollection<ArchiveRow> SearchResults { get; } = new();

    /// <summary>
    /// Gets or sets how the page opens a form; the view sets it to a blocking window. Unset, no form opens.
    /// </summary>
    public ShowFormHandler? ShowForm { get; set; }

    /// <summary>
    /// Gets or sets how the page asks before a removal; the view sets it to a blocking window. Unset, nothing is removed.
    /// </summary>
    public ConfirmRemoveHandler? ConfirmRemove { get; set; }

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
    /// Builds the request to add a pack from the add form.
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
    /// Opens the form to add a folder or a disk image as a pack.
    /// </summary>
    /// <returns>
    /// A task that completes when the form is closed.
    /// </returns>
    [RelayCommand]
    private async Task AddAsync()
    {
        ShowFormHandler? show = ShowForm;
        if (show == null)
        {
            return;
        }

        PackAddFormViewModel form = new PackAddFormViewModel(_connection, this);
        bool added = await show(form, "Add a disk pack", "Create", () =>
        {
            CosmosPackAddRequest request = BuildAddRequest(form.FromImage, form.Path, form.Name, form.ReadOnly, form.Security);
            return SendAsync(_connection.Api.AddCosmosPackAsync(request), "Added.", form.Name);
        });
        if (added)
        {
            Message = "Pack added. The file server offers it now.";
        }
    }

    /// <summary>
    /// Opens the form to change a pack's name, read-only and security settings.
    /// </summary>
    /// <param name="pack">
    /// The pack; null means the one chosen in the grid.
    /// </param>
    /// <returns>
    /// A task that completes when the form is closed.
    /// </returns>
    [RelayCommand]
    private async Task EditAsync(PackRow? pack)
    {
        pack ??= SelectedPack;
        ShowFormHandler? show = ShowForm;
        if (pack == null || show == null)
        {
            return;
        }

        PackEditFormViewModel form = new PackEditFormViewModel(pack, this);
        bool saved = await show(form, "Change the pack " + pack.Name, "Save", () => SaveEditAsync(pack, form));
        if (saved)
        {
            Message = "Pack " + form.Name.Trim().ToUpperInvariant() + " saved. The file server uses it now.";
        }
    }

    // Sends each setting that changed, one at a time, as the server takes them; null when all of them worked.
    private async Task<string?> SaveEditAsync(PackRow pack, PackEditFormViewModel form)
    {
        string name = (form.Name ?? string.Empty).Trim().ToUpperInvariant();
        string current = pack.Name;
        if (name.Length == 0)
        {
            return "Give the pack a name.";
        }

        if (!string.Equals(name, current, StringComparison.Ordinal))
        {
            string? renamed = await SendAsync(_connection.Api.RenameCosmosPackAsync(current, name), "Renamed.", name);
            if (renamed != null)
            {
                return renamed;
            }

            current = name;
        }

        if (form.ReadOnly != pack.ReadOnly)
        {
            string? done = await SendAsync(_connection.Api.SetCosmosPackReadOnlyAsync(current, form.ReadOnly), "Saved.", current);
            if (done != null)
            {
                return done;
            }
        }

        if (form.Security != pack.Security)
        {
            string? done = await SendAsync(_connection.Api.SetCosmosPackSecurityAsync(current, form.Security), "Saved.", current);
            if (done != null)
            {
                return done;
            }
        }

        return null;
    }

    /// <summary>
    /// Asks, then removes a pack from the file server. Its files are not deleted.
    /// </summary>
    /// <param name="pack">
    /// The pack; null means the one chosen in the grid.
    /// </param>
    /// <returns>
    /// A task that completes when the server has answered, or the question was answered with Keep.
    /// </returns>
    [RelayCommand]
    private async Task RemoveAsync(PackRow? pack)
    {
        pack ??= SelectedPack;
        ConfirmRemoveHandler? confirm = ConfirmRemove;
        if (pack == null || confirm == null)
        {
            return;
        }

        bool remove = await confirm(
            "Remove the pack " + pack.Name + "?",
            "Machines can no longer reach it. Its files are not deleted, and it can be added again.",
            "Remove");
        if (!remove)
        {
            return;
        }

        string? problem = await SendAsync(_connection.Api.RemoveCosmosPackAsync(pack.Name), pack.Name + " is no longer offered.", null);
        if (problem != null)
        {
            _connection.RaiseError("Not done: " + problem);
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
        string? problem = await SendAsync(_connection.Api.MountArchiveImageAsync(image.Md5, request), "Mounted " + image.Title + ".", null);
        if (problem != null)
        {
            _connection.RaiseError("Not done: " + problem);
            return;
        }

        MountName = string.Empty;
    }

    private static string Describe(Type type, string property)
    {
        PropertyInfo? info = type.GetProperty(property);
        DescriptionAttribute? description = info?.GetCustomAttribute<DescriptionAttribute>();
        return description?.Description ?? string.Empty;
    }

    // One change sent to the server; the grid shows the server's list after it. Null when it worked, else the reason.
    private async Task<string?> SendAsync(Task<ApiResponse<List<CosmosPackDto>>?> call, string done, string? select)
    {
        if (!_connection.IsAuthenticated)
        {
            return "Not connected.";
        }

        ApiResponse<List<CosmosPackDto>>? response = await call;
        if (response is not { Success: true, Data: not null })
        {
            string reason = response?.Error?.Message ?? "the server did not answer.";
            await ReadPacksAsync(false);
            return reason;
        }

        Show(response.Data, select);
        Message = done;
        return null;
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
/// One pack as the grid shows it.
/// </summary>
public sealed class PackRow
{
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
        ReadOnly = pack.ReadOnly;
        AlwaysReadOnly = pack.AlwaysReadOnly;
        Security = pack.Security;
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
    /// Gets a value indicating whether every change is refused.
    /// </summary>
    public bool ReadOnly { get; }

    /// <summary>
    /// Gets a value indicating whether the pack can only ever be read (a packed or archive image).
    /// </summary>
    public bool AlwaysReadOnly { get; }

    /// <summary>
    /// Gets a value indicating whether only known users get in.
    /// </summary>
    public bool Security { get; }

    /// <summary>
    /// Gets a value indicating whether this is the pack a machine gets when it names none.
    /// </summary>
    public bool IsDefault { get; }

    /// <summary>
    /// Gets a value indicating whether the pack comes back after a restart.
    /// </summary>
    public bool Saved { get; }

    /// <summary>
    /// Gets where the pack comes from, in plain words.
    /// </summary>
    public string KindText => CosmosPacksViewModel.DescribeKind(Kind);

    /// <summary>
    /// Gets the read-only column.
    /// </summary>
    public string ReadOnlyText => AlwaysReadOnly ? "Always" : ReadOnly ? "Yes" : "No";

    /// <summary>
    /// Gets the security column.
    /// </summary>
    public string SecurityText => Security ? "Known users only" : "Open to all";

    /// <summary>
    /// Gets the default column.
    /// </summary>
    public string DefaultText => IsDefault ? "Default" : string.Empty;

    /// <summary>
    /// Gets the state column: the file server offers every listed pack now; a pack not saved goes when it stops.
    /// </summary>
    public string State => Saved ? "Offered now, kept after a restart" : "Offered now, until the server stops";

    /// <summary>
    /// Gets what a machine writes to reach a user's file on this pack.
    /// </summary>
    public string Example => "(" + Name + ":BOB)FILE:SYMB";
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
