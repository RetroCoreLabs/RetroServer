//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs
// RetroFS -- Accessing yesterday's data with today's standards
//

using System;
using System.Collections.Generic;
using CommunityToolkit.Mvvm.ComponentModel;
using RetroIO.Management.Contracts;

namespace RetroAdmin.Desktop.ViewModels;

/// <summary>
/// The form for one Econet disc served from its own storage: its number, the name the BBC sees, what it is made from
/// (a folder on the server computer, a TNFS server, or a mounted volume), read-only, and the folder name in the root.
/// </summary>
/// <remarks>
/// The discs are a grid with forms, like the Mounted volumes page, and every disc problem shows on the disc's row.
/// </remarks>
public partial class EconetDiscFormViewModel : ViewModelBase
{
    [ObservableProperty]
    private int _number;

    [ObservableProperty]
    private string _discName = string.Empty;

    [ObservableProperty]
    private KindChoice? _kind;

    [ObservableProperty]
    private string _address = string.Empty;

    [ObservableProperty]
    private string? _volume;

    [ObservableProperty]
    private bool _isReadOnly;

    [ObservableProperty]
    private string _folderName = string.Empty;

    /// <summary>
    /// Creates the form, empty for a new disc or filled in from one.
    /// </summary>
    /// <param name="from">
    /// The disc to change; null for a new one.
    /// </param>
    /// <param name="volumes">
    /// The ids of the mounted volumes, to choose from.
    /// </param>
    /// <param name="nextNumber">
    /// The number a new disc gets.
    /// </param>
    public EconetDiscFormViewModel(EconetDiscDto? from, List<string> volumes, int nextNumber)
    {
        Volumes = volumes ?? new List<string>();
        Kinds = new List<KindChoice>
        {
            new KindChoice(VolumeKind, "A mounted volume"),
            new KindChoice("native", MountFormViewModel.KindWords("native")),
            new KindChoice("tnfs", MountFormViewModel.KindWords("tnfs")),
        };

        if (from == null)
        {
            Number = nextNumber;
            Kind = Kinds[0];
            Volume = Volumes.Count != 0 ? Volumes[0] : null;
            return;
        }

        IsNew = false;
        Number = from.Index;
        DiscName = from.AcornName;
        IsReadOnly = from.ReadOnly;
        FolderName = from.DirName ?? string.Empty;
        if (!string.IsNullOrWhiteSpace(from.MountRef))
        {
            Kind = Kinds[0];
            Volume = from.MountRef;

            // A volume that is no longer in the list is kept as it is, so the row's problem stays readable.
            if (!Volumes.Contains(from.MountRef))
            {
                Volumes.Add(from.MountRef);
            }

            return;
        }

        Address = from.Uri ?? string.Empty;
        for (int i = 0; i < Kinds.Count; i++)
        {
            if (string.Equals(Kinds[i].Value, from.Provider, StringComparison.OrdinalIgnoreCase))
            {
                Kind = Kinds[i];
            }
        }

        if (Kind == null)
        {
            KindChoice other = new KindChoice(from.Provider ?? string.Empty, from.Provider ?? string.Empty);
            Kinds.Add(other);
            Kind = other;
        }
    }

    /// <summary>
    /// The kind that means "made from a mounted volume".
    /// </summary>
    public const string VolumeKind = "mount";

    /// <summary>
    /// Gets the kinds to choose from.
    /// </summary>
    public List<KindChoice> Kinds { get; }

    /// <summary>
    /// Gets the ids of the mounted volumes.
    /// </summary>
    public List<string> Volumes { get; }

    /// <summary>
    /// Gets a value indicating whether this is a new disc.
    /// </summary>
    public bool IsNew { get; } = true;

    /// <summary>
    /// Gets a value indicating whether the disc is made from a mounted volume (the volume list shows).
    /// </summary>
    public bool UsesVolume => Kind?.Value == VolumeKind;

    /// <summary>
    /// Gets a value indicating whether the disc has its own address (the address box shows).
    /// </summary>
    public bool UsesAddress => !UsesVolume;

    partial void OnKindChanged(KindChoice? value)
    {
        OnPropertyChanged(nameof(UsesVolume));
        OnPropertyChanged(nameof(UsesAddress));
    }

    /// <summary>
    /// Checks what was typed before it is sent.
    /// </summary>
    /// <returns>
    /// Null when good, else what is missing.
    /// </returns>
    public string? Check()
    {
        if (Number < 0 || Number > 15)
        {
            return "The disc number must be 0 to 15.";
        }

        if (string.IsNullOrWhiteSpace(DiscName))
        {
            return "Give the disc a name.";
        }

        if (UsesVolume)
        {
            return string.IsNullOrWhiteSpace(Volume) ? "Choose the mounted volume the disc is made from." : null;
        }

        return string.IsNullOrWhiteSpace(Address) ? "Give the folder or the TNFS address." : null;
    }

    /// <summary>
    /// Gives the disc as the server takes it.
    /// </summary>
    /// <returns>
    /// The disc.
    /// </returns>
    public EconetDiscDto ToDto()
    {
        return new EconetDiscDto
        {
            Index = Number,
            AcornName = DiscName.Trim(),
            DirName = string.IsNullOrWhiteSpace(FolderName) ? null : FolderName.Trim(),
            Provider = UsesVolume ? null : Kind?.Value,
            Uri = UsesVolume ? null : Address.Trim(),
            MountRef = UsesVolume ? Volume : null,
            ReadOnly = IsReadOnly,
        };
    }
}

/// <summary>
/// One Econet disc in the settings grid, with the server's state and problem.
/// </summary>
public sealed class EconetDiscRow
{
    /// <summary>
    /// Creates the row.
    /// </summary>
    /// <param name="dto">
    /// The disc as the server sent it.
    /// </param>
    /// <param name="isDefault">
    /// True when it is the default disc.
    /// </param>
    public EconetDiscRow(EconetDiscDto dto, bool isDefault)
    {
        Dto = dto;
        IsDefault = isDefault;
    }

    /// <summary>
    /// Gets the disc as the server sent it.
    /// </summary>
    public EconetDiscDto Dto { get; }

    /// <summary>
    /// Gets a value indicating whether it is the default disc.
    /// </summary>
    public bool IsDefault { get; }

    /// <summary>
    /// Gets the disc number.
    /// </summary>
    public int Number => Dto.Index;

    /// <summary>
    /// Gets the name the BBC sees.
    /// </summary>
    public string Name => Dto.AcornName;

    /// <summary>
    /// Gets what the disc is made from, in words.
    /// </summary>
    public string Uses
    {
        get
        {
            string text = !string.IsNullOrWhiteSpace(Dto.MountRef)
                ? "Volume " + Dto.MountRef
                : MountFormViewModel.KindWords(Dto.Provider ?? string.Empty) + ": " + Dto.Uri;
            return Dto.ReadOnly ? text + " (read-only)" : text;
        }
    }

    /// <summary>
    /// Gets "Yes" for the default disc.
    /// </summary>
    public string Default => IsDefault ? "Yes" : string.Empty;

    /// <summary>
    /// Gets the state, with the reason when there is a problem.
    /// </summary>
    public string State => Dto.Problem.Length != 0 ? Dto.State + ": " + Dto.Problem : Dto.State;

    /// <summary>
    /// Gets a value indicating whether the disc has a problem (the row is shown in the error colour).
    /// </summary>
    public bool HasProblem => Dto.Problem.Length != 0;
}
