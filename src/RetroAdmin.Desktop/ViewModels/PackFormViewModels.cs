//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs
// RetroFS -- Accessing yesterday's data with today's standards
//

using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using RetroAdmin.Desktop.Services.ServerControl;

namespace RetroAdmin.Desktop.ViewModels;

/// <summary>
/// The form to add a folder or a disk image on the server computer as a disk pack. Floppies from the Norsk Data
/// archive are added by the archive search on the page.
/// </summary>
public partial class PackAddFormViewModel : ViewModelBase
{
    [ObservableProperty]
    private bool _fromImage = true;

    [ObservableProperty]
    private string _path = string.Empty;

    [ObservableProperty]
    private string _name = string.Empty;

    [ObservableProperty]
    private bool _readOnly = true;

    [ObservableProperty]
    private bool _security = true;

    /// <summary>
    /// Creates the form.
    /// </summary>
    /// <param name="connection">
    /// The connection, for the picker that browses the server computer.
    /// </param>
    /// <param name="page">
    /// The page, for the server's help texts.
    /// </param>
    public PackAddFormViewModel(ManagementConnection connection, CosmosPacksViewModel page)
    {
        Page = page;
        Picker = new ServerFilePickerViewModel(connection);

        // The picker's answer goes into the path box; the person still presses Create.
        Picker.Picked += path => Path = path;
    }

    /// <summary>
    /// Gets the page, for the server's help texts.
    /// </summary>
    public CosmosPacksViewModel Page { get; }

    /// <summary>
    /// Gets the picker for a folder or a disk image on the server computer, instead of typing a path.
    /// </summary>
    public ServerFilePickerViewModel Picker { get; }

    /// <summary>
    /// Gets the help line for the path box, which depends on whether a folder or an image is being added.
    /// </summary>
    public string PathHelp => FromImage ? Page.ImageHelp : Page.FolderHelp;

    /// <summary>
    /// Gets the watermark of the path box.
    /// </summary>
    public string PathWatermark => FromImage ? "a disk image file, for example D:\\nd\\sintran.img" : "a folder holding one folder per user";

    /// <summary>
    /// Opens the picker for what the form wants: a disk image file or a folder.
    /// </summary>
    /// <returns>
    /// A task that completes when the picker shows the allowed top folders.
    /// </returns>
    [RelayCommand]
    private Task BrowseAsync() => Picker.OpenAsync(!FromImage);

    partial void OnFromImageChanged(bool value)
    {
        // The usual choice: an image is read-only, a folder is writable (CosmosPackAddRequest.ReadOnly).
        ReadOnly = value;
        OnPropertyChanged(nameof(PathHelp));
        OnPropertyChanged(nameof(PathWatermark));
    }
}

/// <summary>
/// The form to change one disk pack: its name, whether it is read-only, and whether only known users get in.
/// </summary>
public partial class PackEditFormViewModel : ViewModelBase
{
    [ObservableProperty]
    private string _name;

    [ObservableProperty]
    private bool _readOnly;

    [ObservableProperty]
    private bool _security;

    /// <summary>
    /// Creates the form, filled in from the pack.
    /// </summary>
    /// <param name="pack">
    /// The pack.
    /// </param>
    /// <param name="page">
    /// The page, for the server's help texts.
    /// </param>
    public PackEditFormViewModel(PackRow pack, CosmosPacksViewModel page)
    {
        Page = page;
        Pack = pack;
        _name = pack.Name;
        _readOnly = pack.ReadOnly;
        _security = pack.Security;
    }

    /// <summary>
    /// Gets the page, for the server's help texts.
    /// </summary>
    public CosmosPacksViewModel Page { get; }

    /// <summary>
    /// Gets the pack as it is now.
    /// </summary>
    public PackRow Pack { get; }

    /// <summary>
    /// Gets a value indicating whether the read-only switch can be changed (not for a packed or archive image).
    /// </summary>
    public bool CanChangeReadOnly => !Pack.AlwaysReadOnly;
}
