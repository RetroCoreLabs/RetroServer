//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs
// RetroFS -- Accessing yesterday's data with today's standards
//

using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using RetroAdmin.Desktop.Services.ServerControl;
using RetroIO.Management.Contracts;

namespace RetroAdmin.Desktop.ViewModels;

/// <summary>
/// An Explorer-style picker for a folder or a file on the SERVER computer, limited to the top folders the
/// server allows (RetroIO a3c9550, api/v1/host-folders).
/// </summary>
/// <remarks>
/// Ronny decided on 2026-11-30 that the picker shows only what is under a list of top folders kept in the
/// server's settings, so an admin login cannot read the names of every file on that computer. The list is
/// edited here too. The picker belongs to a page (Norsk Data Disk Packs today); <see cref="Picked"/> tells it
/// the chosen path.
/// </remarks>
public partial class ServerFilePickerViewModel : ObservableObject
{
    private readonly ManagementConnection _connection;

    [ObservableProperty]
    private bool _isOpen;

    [ObservableProperty]
    private bool _pickFolder;

    [ObservableProperty]
    private string _currentPath = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanPickFile))]
    private PickerEntryRow? _selectedEntry;

    [ObservableProperty]
    private string _newRoot = string.Empty;

    [ObservableProperty]
    private string _message = string.Empty;

    /// <summary>
    /// Creates the picker, closed.
    /// </summary>
    /// <param name="connection">
    /// Connection to the server whose disk is browsed.
    /// </param>
    public ServerFilePickerViewModel(ManagementConnection connection)
    {
        _connection = connection;
    }

    /// <summary>
    /// Tells the owner which full path was chosen.
    /// </summary>
    /// <param name="fullPath">
    /// The folder or file, as a full path on the server computer.
    /// </param>
    public delegate void PathPicked(string fullPath);

    /// <summary>
    /// Raised when a folder or a file is chosen.
    /// </summary>
    public event PathPicked? Picked;

    /// <summary>
    /// Gets the file endings shown when picking a file; folders are always shown.
    /// </summary>
    public string Extensions { get; init; } = ".img,.img.gz,.ndfs,.dsk";

    /// <summary>
    /// Gets the folders and files in the current folder, folders first; at the top, the allowed top folders.
    /// </summary>
    public ObservableCollection<PickerEntryRow> Entries { get; } = new();

    /// <summary>
    /// Gets the allowed top folders.
    /// </summary>
    public ObservableCollection<HostFolderRootDto> Roots { get; } = new();

    /// <summary>
    /// Gets the folder being shown, as the picker writes it.
    /// </summary>
    public string PathText => CurrentPath.Length == 0 ? "The allowed top folders" : CurrentPath;

    /// <summary>
    /// Gets what the picker is choosing, as its title.
    /// </summary>
    public string Title => PickFolder ? "Choose a folder on the server computer" : "Choose a disk image on the server computer";

    /// <summary>
    /// Gets a value indicating whether a file is chosen in the list.
    /// </summary>
    public bool CanPickFile => SelectedEntry is { IsFolder: false };

    /// <summary>
    /// Gets a value indicating whether a folder is open, so it can be taken as the answer.
    /// </summary>
    public bool CanPickFolder => PickFolder && CurrentPath.Length > 0;

    /// <summary>
    /// Formats a size the way people read it.
    /// </summary>
    /// <param name="bytes">
    /// The size in bytes.
    /// </param>
    /// <returns>
    /// For example 320 KB or 1.2 MB.
    /// </returns>
    public static string FormatSize(long bytes)
    {
        if (bytes < 1024)
        {
            return bytes.ToString(CultureInfo.InvariantCulture) + " bytes";
        }

        if (bytes < 1024 * 1024)
        {
            return (bytes / 1024).ToString(CultureInfo.InvariantCulture) + " KB";
        }

        return (bytes / (1024.0 * 1024.0)).ToString("0.0", CultureInfo.InvariantCulture) + " MB";
    }

    /// <summary>
    /// The folder above a full path, or empty when the path is one of the top folders.
    /// </summary>
    /// <param name="path">
    /// A full path on the server computer.
    /// </param>
    /// <param name="roots">
    /// The allowed top folders.
    /// </param>
    /// <returns>
    /// The folder above, or empty for the list of top folders.
    /// </returns>
    public static string UpFrom(string path, IList<HostFolderRootDto> roots)
    {
        string text = (path ?? string.Empty).TrimEnd('/', '\\');
        for (int i = 0; i < roots.Count; i++)
        {
            if (string.Equals(roots[i].Path.TrimEnd('/', '\\'), text, StringComparison.OrdinalIgnoreCase))
            {
                return string.Empty;
            }
        }

        int slash = text.LastIndexOfAny(new[] { '/', '\\' });
        if (slash <= 0)
        {
            return string.Empty;
        }

        string up = text.Substring(0, slash);

        // C: alone is not a folder; C:\ is.
        return up.Length == 2 && up[1] == ':' ? up + "\\" : up;
    }

    /// <summary>
    /// Opens the picker on the allowed top folders.
    /// </summary>
    /// <param name="folder">
    /// True to choose a folder, false to choose a disk image file.
    /// </param>
    /// <returns>
    /// A task that completes when the top folders are listed.
    /// </returns>
    public async Task OpenAsync(bool folder)
    {
        PickFolder = folder;
        IsOpen = true;
        Message = string.Empty;
        CurrentPath = string.Empty;
        await LoadAsync();
    }

    /// <summary>
    /// Lists the current folder, or the top folders when none is open.
    /// </summary>
    /// <returns>
    /// A task that completes when the list is filled.
    /// </returns>
    [RelayCommand]
    private async Task LoadAsync()
    {
        if (!_connection.IsAuthenticated)
        {
            _connection.RaiseError("Not connected.");
            return;
        }

        ApiResponse<List<HostFolderRootDto>>? roots = await _connection.Api.GetHostFolderRootsAsync();
        Roots.Clear();
        if (roots is { Success: true, Data: not null })
        {
            for (int i = 0; i < roots.Data.Count; i++)
            {
                Roots.Add(roots.Data[i]);
            }
        }

        ApiResponse<List<HostFolderEntryDto>>? response =
            await _connection.Api.BrowseHostFolderAsync(CurrentPath, PickFolder ? null : Extensions);
        Entries.Clear();
        SelectedEntry = null;
        if (response is not { Success: true, Data: not null })
        {
            _connection.RaiseError(response?.Error?.Message ?? "Could not list this folder.");
            return;
        }

        for (int i = 0; i < response.Data.Count; i++)
        {
            HostFolderEntryDto entry = response.Data[i];

            // Picking a folder lists folders only; files would only be in the way.
            if (PickFolder && !entry.IsFolder)
            {
                continue;
            }

            Entries.Add(new PickerEntryRow(entry));
        }

        Message = Entries.Count == 0
            ? (CurrentPath.Length == 0 ? "No top folders are allowed yet. Add one below." : "Nothing here to choose.")
            : string.Empty;
    }

    /// <summary>
    /// Opens a folder, or takes a file as the answer.
    /// </summary>
    /// <param name="entry">
    /// The folder or the file.
    /// </param>
    /// <returns>
    /// A task that completes when the folder is listed.
    /// </returns>
    [RelayCommand]
    private async Task OpenEntryAsync(PickerEntryRow? entry)
    {
        if (entry == null)
        {
            return;
        }

        if (!entry.IsFolder)
        {
            Choose(entry.FullPath);
            return;
        }

        CurrentPath = entry.FullPath;
        await LoadAsync();
    }

    /// <summary>
    /// Goes up one folder, or back to the top folders.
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

        CurrentPath = UpFrom(CurrentPath, Roots);
        await LoadAsync();
    }

    /// <summary>
    /// Takes the open folder as the answer.
    /// </summary>
    [RelayCommand]
    private void PickThisFolder()
    {
        if (CanPickFolder)
        {
            Choose(CurrentPath);
        }
    }

    /// <summary>
    /// Takes the chosen file as the answer.
    /// </summary>
    [RelayCommand]
    private void PickSelectedFile()
    {
        if (SelectedEntry is { IsFolder: false } file)
        {
            Choose(file.FullPath);
        }
    }

    /// <summary>
    /// Closes the picker without an answer.
    /// </summary>
    [RelayCommand]
    private void Cancel()
    {
        IsOpen = false;
    }

    /// <summary>
    /// Adds a top folder the picker may show.
    /// </summary>
    /// <returns>
    /// A task that completes when the server has answered.
    /// </returns>
    [RelayCommand]
    private async Task AddRootAsync()
    {
        string path = (NewRoot ?? string.Empty).Trim();
        if (path.Length == 0 || !_connection.IsAuthenticated)
        {
            _connection.RaiseError("Type the full path of a folder on the server computer, for example D:\\nd.");
            return;
        }

        ApiResponse<List<HostFolderRootDto>>? response = await _connection.Api.AddHostFolderRootAsync(path);
        if (response is not { Success: true })
        {
            _connection.RaiseError("Not added: " + (response?.Error?.Message ?? "the server did not answer."));
            return;
        }

        NewRoot = string.Empty;
        CurrentPath = string.Empty;
        await LoadAsync();
        Message = path + " may be browsed now.";
    }

    /// <summary>
    /// Takes a top folder off the list.
    /// </summary>
    /// <param name="root">
    /// The top folder.
    /// </param>
    /// <returns>
    /// A task that completes when the server has answered.
    /// </returns>
    [RelayCommand]
    private async Task RemoveRootAsync(HostFolderRootDto? root)
    {
        if (root == null || !_connection.IsAuthenticated)
        {
            return;
        }

        ApiResponse<List<HostFolderRootDto>>? response = await _connection.Api.RemoveHostFolderRootAsync(root.Path);
        if (response is not { Success: true })
        {
            _connection.RaiseError("Not removed: " + (response?.Error?.Message ?? "the server did not answer."));
            return;
        }

        CurrentPath = string.Empty;
        await LoadAsync();
        Message = root.Path + " can no longer be browsed.";
    }

    partial void OnCurrentPathChanged(string value)
    {
        OnPropertyChanged(nameof(PathText));
        OnPropertyChanged(nameof(CanPickFolder));
    }

    partial void OnPickFolderChanged(bool value)
    {
        OnPropertyChanged(nameof(Title));
        OnPropertyChanged(nameof(CanPickFolder));
    }

    private void Choose(string fullPath)
    {
        IsOpen = false;
        Picked?.Invoke(fullPath);
    }
}

/// <summary>
/// One folder or file in the picker.
/// </summary>
public class PickerEntryRow
{
    /// <summary>
    /// Creates the row from what the server sent.
    /// </summary>
    /// <param name="entry">
    /// The entry.
    /// </param>
    public PickerEntryRow(HostFolderEntryDto entry)
    {
        Name = entry.Name;
        FullPath = entry.FullPath;
        IsFolder = entry.IsFolder;
        Details = entry.IsFolder
            ? string.Empty
            : ServerFilePickerViewModel.FormatSize(entry.Size) + "   " + entry.ModifiedUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// Gets the name.
    /// </summary>
    public string Name { get; }

    /// <summary>
    /// Gets the full path on the server computer.
    /// </summary>
    public string FullPath { get; }

    /// <summary>
    /// Gets a value indicating whether this is a folder.
    /// </summary>
    public bool IsFolder { get; }

    /// <summary>
    /// Gets the size and date of a file; empty for a folder.
    /// </summary>
    public string Details { get; }

    /// <summary>
    /// Gets the mark shown before the name.
    /// </summary>
    public string Icon => IsFolder ? "📁" : "💾";
}
