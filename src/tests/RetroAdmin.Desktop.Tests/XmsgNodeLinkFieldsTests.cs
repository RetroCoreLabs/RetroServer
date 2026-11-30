//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs
// RetroFS -- Accessing yesterday's data with today's standards
//

using RetroAdmin.Desktop.Services.ServerControl;
using RetroAdmin.Desktop.ViewModels;

namespace RetroAdmin.Desktop.Tests;

/// <summary>
/// The XMSG Node page: the Ethernet hub, an HDLC line over TCP and an HDLC line on a serial port are switched on
/// independently, any number at once (Ronny 2026-11-30, RetroIO 442fe64).
/// </summary>
[TestFixture]
public class XmsgNodeLinkFieldsTests
{
    /// <summary>
    /// All three switches can be on together, the host shows only when RetroServer connects out, and the help text
    /// is the server's own.
    /// </summary>
    [Test]
    public async Task AllThreeLinks_CanBeOnAtOnce()
    {
        await using ManagementConnection connection = new ManagementConnection(new ServerConnectionSettings
        {
            Mode = ServerConnectionMode.Remote,
            Address = "http://127.0.0.1:1",
        });
        XmsgNodeSettingsViewModel page = new XmsgNodeSettingsViewModel(connection);

        page.EthernetEnabled = true;
        page.HdlcTcpEnabled = true;
        page.HdlcSerialEnabled = true;
        Assert.That((page.EthernetEnabled, page.HdlcTcpEnabled, page.HdlcSerialEnabled), Is.EqualTo((true, true, true)));

        page.HdlcTcpMode = "tcp_client";
        Assert.That(page.ShowsHdlcHost, Is.True);
        page.HdlcTcpMode = "tcp_server";
        Assert.That(page.ShowsHdlcHost, Is.False);

        Assert.That(page.LinksHelp, Is.Not.Empty);
    }
}
