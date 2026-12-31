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
/// The form for one mounted volume: everything the old one-line-per-volume text box could set (id, storage kind,
/// address, read-only, file system, user and password), as fields.
/// </summary>
public partial class MountFormViewModel : ViewModelBase
{
    private readonly string? _previousId;

    [ObservableProperty]
    private string _volumeId = string.Empty;

    [ObservableProperty]
    private KindChoice? _kind;

    [ObservableProperty]
    private string _address = string.Empty;

    [ObservableProperty]
    private bool _isReadOnly;

    [ObservableProperty]
    private string _fileSystem = string.Empty;

    [ObservableProperty]
    private string _user = string.Empty;

    [ObservableProperty]
    private string _newPassword = string.Empty;

    [ObservableProperty]
    private bool _removePassword;

    /// <summary>
    /// Creates the form, empty for a new volume or filled in from one.
    /// </summary>
    /// <param name="from">
    /// The volume to change; null for a new one.
    /// </param>
    public MountFormViewModel(MountDto? from)
    {
        Kinds = new List<KindChoice>
        {
            new KindChoice("native", KindWords("native")),
            new KindChoice("tnfs", KindWords("tnfs")),
            new KindChoice("ndfs", KindWords("ndfs")),
        };

        if (from == null)
        {
            Kind = Kinds[0];
            return;
        }

        _previousId = from.VolumeId;
        VolumeId = from.VolumeId;
        Address = from.SourceUri;
        IsReadOnly = from.IsReadOnly;
        FileSystem = from.FileSystemType ?? string.Empty;
        User = from.Username ?? string.Empty;
        PasswordSet = from.PasswordSet;

        // A kind this page has no words for (written by hand in mounts.json) is kept as it is, never replaced.
        for (int i = 0; i < Kinds.Count; i++)
        {
            if (string.Equals(Kinds[i].Value, from.ProviderType, StringComparison.OrdinalIgnoreCase))
            {
                Kind = Kinds[i];
            }
        }

        if (Kind == null)
        {
            KindChoice other = new KindChoice(from.ProviderType, from.ProviderType);
            Kinds.Add(other);
            Kind = other;
        }
    }

    /// <summary>
    /// Gets the kinds of storage to choose from.
    /// </summary>
    public List<KindChoice> Kinds { get; }

    /// <summary>
    /// Gets a value indicating whether the server holds a password for this volume.
    /// </summary>
    public bool PasswordSet { get; }

    /// <summary>
    /// Gets a value indicating whether this is a new volume.
    /// </summary>
    public bool IsNew => _previousId == null;

    /// <summary>
    /// Gets the help under the password box.
    /// </summary>
    public string PasswordHelp => PasswordSet
        ? "A password is stored. Leave the box empty to keep it, type a new one to replace it, or tick the box below to remove it."
        : "Leave the box empty for no password.";

    /// <summary>
    /// Gives a storage kind in words.
    /// </summary>
    /// <param name="kind">
    /// The kind as the server names it.
    /// </param>
    /// <returns>
    /// The words.
    /// </returns>
    public static string KindWords(string kind)
    {
        return (kind ?? string.Empty).ToLowerInvariant() switch
        {
            "native" => "A folder on the server computer",
            "tnfs" => "A TNFS server",
            "ndfs" => "A SINTRAN disk image file",
            _ => kind ?? string.Empty,
        };
    }

    /// <summary>
    /// Checks what was typed before it is sent.
    /// </summary>
    /// <returns>
    /// Null when good, else what is missing.
    /// </returns>
    public string? Check()
    {
        if (string.IsNullOrWhiteSpace(VolumeId))
        {
            return "Give the volume a name.";
        }

        if (Kind == null)
        {
            return "Choose the kind of storage.";
        }

        if (string.IsNullOrWhiteSpace(Address))
        {
            return "Give the folder, the image file or the TNFS address.";
        }

        return null;
    }

    /// <summary>
    /// Gives the volume as the server takes it.
    /// </summary>
    /// <returns>
    /// The volume, with the password rule: null keeps the stored one, empty removes it.
    /// </returns>
    public MountDto ToDto()
    {
        string id = VolumeId.Trim();
        string? password;
        if (RemovePassword)
        {
            password = string.Empty;
        }
        else if (NewPassword.Length > 0)
        {
            password = NewPassword;
        }
        else
        {
            password = IsNew ? string.Empty : null;
        }

        return new MountDto
        {
            VolumeId = id,
            ProviderType = Kind?.Value ?? string.Empty,
            SourceUri = Address.Trim(),
            IsReadOnly = IsReadOnly,
            FileSystemType = string.IsNullOrWhiteSpace(FileSystem) ? null : FileSystem.Trim(),
            Username = string.IsNullOrWhiteSpace(User) ? null : User.Trim(),
            NewPassword = password,
            PreviousVolumeId = _previousId != null && !string.Equals(_previousId, id, StringComparison.Ordinal) ? _previousId : null,
        };
    }
}

/// <summary>
/// One kind of storage in the form's list.
/// </summary>
/// <param name="Value">
/// The kind as the server names it.
/// </param>
/// <param name="Words">
/// The kind in words.
/// </param>
public sealed record KindChoice(string Value, string Words)
{
    /// <inheritdoc/>
    public override string ToString() => Words;
}
