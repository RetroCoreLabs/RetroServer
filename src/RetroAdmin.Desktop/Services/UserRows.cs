//

// SPDX-License-Identifier: MIT

// Copyright (c) 1985-2026 Ronny Hansen

// RetroCore Labs — https://github.com/RetroCoreLabs

// RetroFS -- Accessing yesterday's data with today's standards

//



using System;



namespace RetroAdmin.Desktop.Services;



// What is left of IRetroFSService.cs. The interface itself, its RetroFSRestService

// implementation and the DTOs around them existed to let the UI switch between an in-process

// server and the REST API. There is one mode now, so all of that is gone; these two types stay

// because they are the shapes the user and group grids bind to, with display formatting the wire

// DTOs have no business carrying.



public class UserInfo : ConfirmableRow

{

    public string UserId { get; set; } = string.Empty;

    public string Username { get; set; } = string.Empty;

    public string[] Groups { get; set; } = [];
    public string[] GroupIds { get; set; } = [];
    public string DisplayName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;

    public bool AllowTnfs { get; set; }

    public bool AllowEconet { get; set; }

    /// <summary>
    /// Gets or sets the bytes the user may still save on the Econet file server.
    /// </summary>
    public uint EconetFreeSpace { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the user may log in on Econet but not change the password or the boot option.
    /// </summary>
    public bool EconetLowPrivilege { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the Econet file server refuses this user's login with Account locked.
    /// </summary>
    public bool EconetLocked { get; set; }

    /// <summary>
    /// Gets or sets the user's Econet home folder; empty means the default.
    /// </summary>
    public string EconetHome { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the user's Econet library folder; empty means the default.
    /// </summary>
    public string EconetLibrary { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the disc number the user's home folder is on.
    /// </summary>
    public byte EconetHomeDisc { get; set; }

    /// <summary>
    /// Gets or sets the Econet discs the user may see, one bit per disc (bit 0 is disc 0).
    /// </summary>
    public ushort EconetDiscs { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the user has a TNFS password. The password itself is never sent back.
    /// </summary>
    public bool TnfsPasswordSet { get; set; }

    /// <summary>
    /// Gets or sets the address ranges this user may use TNFS from; empty means every address.
    /// </summary>
    public System.Collections.Generic.List<string> TnfsAllowedAddresses { get; set; } = new System.Collections.Generic.List<string>();

    /// <summary>
    /// Whether the user may dial in to the emulated ISP.
    /// </summary>
    public bool AllowDialUp { get; set; }

    /// <summary>
    /// The user's own setting for a right: allow, refuse, or groups (the user's groups decide).
    /// </summary>
    public string XmsgFileServer { get; set; } = "groups";

    /// <summary>
    /// The user's own setting for a right: allow, refuse, or groups (the user's groups decide).
    /// </summary>
    public string XmsgConsole { get; set; } = "groups";

    /// <summary>
    /// The user's own setting for a right: allow, refuse, or groups (the user's groups decide).
    /// </summary>
    public string XmsgSync { get; set; } = "groups";

    /// <summary>
    /// The user's own setting for a right: allow, refuse, or groups (the user's groups decide).
    /// </summary>
    public string X25Call { get; set; } = "groups";

    /// <summary>
    /// The user's own setting for joining the Ethernet hub: allow, refuse, or groups (the user's groups decide).
    /// </summary>
    public string EthernetHub { get; set; } = "groups";

    /// <summary>
    /// The fixed dial-up address, or empty for one from the pool.
    /// </summary>
    public string DialUpAddress { get; set; } = string.Empty;

    public DateTime? LastLoginAt { get; set; }

    public DateTime? LastLoginTnfsAt { get; set; }

    public DateTime? LastLoginEconetAt { get; set; }

    public DateTime? LastLoginDialUpAt { get; set; }

    public DateTime? LastFailedLoginAt { get; set; }



    public string GroupsText => Groups.Length == 0 ? "—" : string.Join(", ", Groups);



    public string IsActiveText => IsActive ? "Yes" : "No";
    public string AllowTnfsText => AllowTnfs ? "Yes" : "No";

    public string AllowEconetText => AllowEconet ? "Yes" : "No";

    public string AllowDialUpText => !AllowDialUp ? "No" : DialUpAddress.Length == 0 ? "Yes" : DialUpAddress;

    public string LastLoginDialUpText => FormatTimestamp(LastLoginDialUpAt);

    public string LastLoginTnfsText => FormatTimestamp(LastLoginTnfsAt);

    public string LastLoginEconetText => FormatTimestamp(LastLoginEconetAt);

    public string LastFailedLoginText => FormatTimestamp(LastFailedLoginAt);



    private static string FormatTimestamp(DateTime? value) =>

        value.HasValue ? value.Value.ToLocalTime().ToString("g") : "—";

}



public class GroupInfo : ConfirmableRow

{

    public string GroupId { get; set; } = string.Empty;

    public string GroupName { get; set; } = string.Empty;

    public int MemberCount { get; set; }

    /// <summary>
    /// Whether the group grants its members this right (a group only grants, never refuses).
    /// </summary>
    public bool GrantsXmsgFileServer { get; set; }

    /// <summary>
    /// Whether the group grants its members this right (a group only grants, never refuses).
    /// </summary>
    public bool GrantsXmsgConsole { get; set; }

    /// <summary>
    /// Whether the group grants its members this right (a group only grants, never refuses).
    /// </summary>
    public bool GrantsXmsgSync { get; set; }

    /// <summary>
    /// Whether the group grants its members this right (a group only grants, never refuses).
    /// </summary>
    public bool GrantsX25Call { get; set; }

    /// <summary>
    /// Whether the group lets its members join the Ethernet hub (a group only grants, never refuses).
    /// </summary>
    public bool GrantsEthernetHub { get; set; }

}

/// <summary>
/// One group as a tick box on the create and edit forms. The form sends the ids of the ticked ones.
/// </summary>
public partial class GroupChoice : CommunityToolkit.Mvvm.ComponentModel.ObservableObject
{
    /// <summary>
    /// The group's id, which is what the server is sent.
    /// </summary>
    public string GroupId { get; init; } = string.Empty;

    /// <summary>
    /// The group's name, which is what the form shows.
    /// </summary>
    public string GroupName { get; init; } = string.Empty;

    [CommunityToolkit.Mvvm.ComponentModel.ObservableProperty]
    private bool _isChecked;

    /// <summary>
    /// The ids of the ticked groups.
    /// </summary>
    /// <param name="choices">
    /// The tick boxes.
    /// </param>
    /// <returns>
    /// The ids, in list order.
    /// </returns>
    public static System.Collections.Generic.List<string> CheckedIds(System.Collections.Generic.IList<GroupChoice> choices)
    {
        System.Collections.Generic.List<string> ids = new System.Collections.Generic.List<string>();
        for (int i = 0; i < choices.Count; i++)
        {
            if (choices[i].IsChecked)
            {
                ids.Add(choices[i].GroupId);
            }
        }

        return ids;
    }
}
