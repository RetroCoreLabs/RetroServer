//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs
// RetroFS -- Accessing yesterday's data with today's standards
//

namespace RetroAdmin.Desktop.ViewModels;

/// <summary>
/// The COSMOS file server's settings page: a second view of the XMSG node's settings, showing only the file server's
/// part.
/// </summary>
/// <remarks>
/// Ronny made the COSMOS file server its own module on 2026-12-02. On the server its settings are still part of the
/// XMSG node's settings block, which is saved whole. So this page and the node page share one copy of those settings:
/// with two copies, saving one tab would write back what the other tab had when it opened.
/// </remarks>
public sealed class CosmosFileServerPage : ViewModelBase
{
    /// <summary>
    /// Initializes a new instance of the <see cref="CosmosFileServerPage"/> class.
    /// </summary>
    /// <param name="node">
    /// The XMSG node's settings, the same copy the node page shows.
    /// </param>
    public CosmosFileServerPage(XmsgNodeSettingsViewModel node)
    {
        Node = node;
    }

    /// <summary>
    /// Gets the XMSG node's settings, which hold the file server's.
    /// </summary>
    public XmsgNodeSettingsViewModel Node { get; }
}
