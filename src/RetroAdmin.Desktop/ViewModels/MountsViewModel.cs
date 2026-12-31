//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs
// RetroFS -- Accessing yesterday's data with today's standards
//

using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using RetroIO.Management.Contracts;
using RetroAdmin.Desktop.Services.ServerControl;

namespace RetroAdmin.Desktop.ViewModels;

/// <summary>
/// The mounted volumes (mounts.json), which Econet discs and the COSMOS file server name with <c>mount:ID</c>: a grid
/// with one row per volume, and Add, Edit and Remove, each through a form.
/// </summary>
/// <remarks>
/// <para>
/// A grid and forms; a change applies at once. The server (RetroIO's MountRegistry) moves every running
/// Econet disc and COSMOS file server made from a changed volume to its new storage, and refuses to remove a volume that
/// a module's settings name; the reason is shown in the form or in the page's red strip.
/// </para>
/// <para>
/// Every save sends the whole list, as the server takes it. The rows not being changed keep their stored passwords
/// (<see cref="MountDto.NewPassword"/> null).
/// </para>
/// </remarks>
public partial class MountsViewModel : ViewModelBase
{
    private readonly ManagementConnection _connection;

    [ObservableProperty]
    private MountRow? _selectedMount;

    [ObservableProperty]
    private string _settingsMessage = string.Empty;

    /// <summary>
    /// Creates the page and starts the first load.
    /// </summary>
    /// <param name="connection">
    /// Connection to the server being managed.
    /// </param>
    public MountsViewModel(ManagementConnection connection)
    {
        _connection = connection;
        _ = LoadSettingsAsync();
    }

    /// <summary>
    /// Gets the volumes, one row each.
    /// </summary>
    public ObservableCollection<MountRow> Mounts { get; } = new ObservableCollection<MountRow>();

    /// <summary>
    /// Gets or sets how the page opens a form; the view sets it to a blocking window. Unset, no form opens.
    /// </summary>
    public ShowFormHandler? ShowForm { get; set; }

    /// <summary>
    /// Gets or sets how the page asks before a removal; the view sets it to a blocking window. Unset, nothing is removed.
    /// </summary>
    public ConfirmRemoveHandler? ConfirmRemove { get; set; }

    /// <summary>
    /// Reads the list from the server.
    /// </summary>
    /// <returns>
    /// A task that completes when the grid is filled.
    /// </returns>
    [RelayCommand]
    private async Task LoadSettingsAsync()
    {
        if (!_connection.IsAuthenticated)
        {
            _connection.RaiseError("Not connected.");
            return;
        }

        ApiResponse<List<MountDto>>? response = await _connection.Api.GetMountsAsync();
        if (response is not { Success: true, Data: not null })
        {
            _connection.RaiseError(response?.Error?.Message ?? "Could not read the mounted volumes from the server.");
            return;
        }

        Fill(response.Data);
    }

    /// <summary>
    /// Opens the form for a new volume.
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

        MountFormViewModel form = new MountFormViewModel(null);
        bool saved = await show(form, "Add a volume", "Create", () => SaveWithAsync(form, null));
        if (saved)
        {
            SettingsMessage = "Volume " + form.VolumeId.Trim() + " added.";
        }
    }

    /// <summary>
    /// Opens the form for a volume, filled in.
    /// </summary>
    /// <param name="row">
    /// The volume; null means the one chosen in the grid.
    /// </param>
    /// <returns>
    /// A task that completes when the form is closed.
    /// </returns>
    [RelayCommand]
    private async Task EditAsync(MountRow? row)
    {
        row ??= SelectedMount;
        ShowFormHandler? show = ShowForm;
        if (row == null || show == null)
        {
            return;
        }

        MountFormViewModel form = new MountFormViewModel(row.Dto);
        bool saved = await show(form, "Change the volume " + row.Name, "Save", () => SaveWithAsync(form, row));
        if (saved)
        {
            SettingsMessage = "Volume " + form.VolumeId.Trim() + " saved. It is used at once.";
        }
    }

    /// <summary>
    /// Asks, then removes a volume.
    /// </summary>
    /// <param name="row">
    /// The volume; null means the one chosen in the grid.
    /// </param>
    /// <returns>
    /// A task that completes when the server has answered, or the question was answered with Keep.
    /// </returns>
    [RelayCommand]
    private async Task RemoveAsync(MountRow? row)
    {
        row ??= SelectedMount;
        ConfirmRemoveHandler? confirm = ConfirmRemove;
        if (row == null || confirm == null)
        {
            return;
        }

        bool remove = await confirm(
            "Remove the volume " + row.Name + "?",
            "The volume is taken out of the list. Its files are not deleted. A volume that a module uses cannot be removed.",
            "Remove");
        if (!remove)
        {
            return;
        }

        List<MountDto> list = new List<MountDto>();
        for (int i = 0; i < Mounts.Count; i++)
        {
            if (!ReferenceEquals(Mounts[i], row))
            {
                list.Add(Keep(Mounts[i].Dto));
            }
        }

        string? problem = await SaveListAsync(list);
        if (problem != null)
        {
            _connection.RaiseError(problem);
            return;
        }

        SettingsMessage = "Volume " + row.Name + " removed.";
    }

    // The whole list with one volume added or changed, sent to the server; null when it worked.
    private async Task<string?> SaveWithAsync(MountFormViewModel form, MountRow? editing)
    {
        string? wrong = form.Check();
        if (wrong != null)
        {
            return wrong;
        }

        List<MountDto> list = new List<MountDto>();
        for (int i = 0; i < Mounts.Count; i++)
        {
            list.Add(ReferenceEquals(Mounts[i], editing) ? form.ToDto() : Keep(Mounts[i].Dto));
        }

        if (editing == null)
        {
            list.Add(form.ToDto());
        }

        return await SaveListAsync(list);
    }

    private async Task<string?> SaveListAsync(List<MountDto> list)
    {
        if (!_connection.IsAuthenticated)
        {
            return "Not connected.";
        }

        ApiResponse<List<MountDto>>? response = await _connection.Api.UpdateMountsAsync(list);
        if (response is not { Success: true, Data: not null })
        {
            return response?.Error?.Message ?? "Could not save the mounted volumes.";
        }

        // Read again, so the "used by" and state columns are the server's own.
        await LoadSettingsAsync();
        return null;
    }

    // A volume sent back as it is: its stored password stays (NewPassword null), nothing renamed.
    private static MountDto Keep(MountDto dto)
    {
        return new MountDto
        {
            VolumeId = dto.VolumeId,
            ProviderType = dto.ProviderType,
            SourceUri = dto.SourceUri,
            IsReadOnly = dto.IsReadOnly,
            FileSystemType = dto.FileSystemType,
            Username = dto.Username,
            NewPassword = null,
            PreviousVolumeId = null,
        };
    }

    private void Fill(List<MountDto> mounts)
    {
        string? chosen = SelectedMount?.Name;
        Mounts.Clear();
        for (int i = 0; i < mounts.Count; i++)
        {
            MountRow row = new MountRow(mounts[i]);
            Mounts.Add(row);
            if (row.Name == chosen)
            {
                SelectedMount = row;
            }
        }
    }
}

/// <summary>
/// One volume in the grid.
/// </summary>
public sealed class MountRow
{
    /// <summary>
    /// Creates the row.
    /// </summary>
    /// <param name="dto">
    /// The volume as the server sent it.
    /// </param>
    public MountRow(MountDto dto)
    {
        Dto = dto;
    }

    /// <summary>
    /// Gets the volume as the server sent it.
    /// </summary>
    public MountDto Dto { get; }

    /// <summary>
    /// Gets the volume's id, which a disc names.
    /// </summary>
    public string Name => Dto.VolumeId;

    /// <summary>
    /// Gets the kind of storage, in words.
    /// </summary>
    public string Type => MountFormViewModel.KindWords(Dto.ProviderType);

    /// <summary>
    /// Gets the folder, file or server address, with the file system and user when set.
    /// </summary>
    public string Source
    {
        get
        {
            string text = Dto.SourceUri;
            if (!string.IsNullOrEmpty(Dto.FileSystemType))
            {
                text += " (file system " + Dto.FileSystemType + ")";
            }

            if (!string.IsNullOrEmpty(Dto.Username))
            {
                text += ", user " + Dto.Username + (Dto.PasswordSet ? " with a password" : string.Empty);
            }

            return text;
        }
    }

    /// <summary>
    /// Gets "Yes" when the volume refuses writes.
    /// </summary>
    public string ReadOnly => Dto.IsReadOnly ? "Yes" : "No";

    /// <summary>
    /// Gets which modules' settings name the volume.
    /// </summary>
    public string UsedBy => Dto.UsedBy.Count == 0 ? "Nothing" : string.Join(", ", Dto.UsedBy);

    /// <summary>
    /// Gets what serves the volume right now.
    /// </summary>
    public string State => Dto.State;
}
