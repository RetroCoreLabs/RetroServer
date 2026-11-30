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
/// The XMSG Node page shows only the fields the chosen connection needs (RetroIO c19823f).
/// </summary>
[TestFixture]
public class XmsgNodeLinkFieldsTests
{
    /// <summary>
    /// Ethernet shows the hub; HDLC over TCP out shows host and port; waiting shows the port only; serial shows
    /// port name and speed.
    /// </summary>
    [Test]
    public async Task EachLink_ShowsOnlyItsFields()
    {
        await using ManagementConnection connection = new ManagementConnection(new ServerConnectionSettings
        {
            Mode = ServerConnectionMode.Remote,
            Address = "http://127.0.0.1:1",
        });
        XmsgNodeSettingsViewModel page = new XmsgNodeSettingsViewModel(connection);

        page.Link = "ethernet";
        Assert.That((page.IsEthernet, page.IsHdlc, page.ShowsHdlcHost, page.ShowsHdlcPort, page.IsSerial), Is.EqualTo((true, false, false, false, false)));

        page.Link = "hdlc";
        page.HdlcMode = "tcp_client";
        Assert.That((page.IsEthernet, page.ShowsHdlcHost, page.ShowsHdlcPort, page.IsSerial), Is.EqualTo((false, true, true, false)));

        page.HdlcMode = "tcp_server";
        Assert.That((page.ShowsHdlcHost, page.ShowsHdlcPort, page.IsSerial), Is.EqualTo((false, true, false)));

        page.HdlcMode = "serial";
        Assert.That((page.ShowsHdlcHost, page.ShowsHdlcPort, page.IsSerial), Is.EqualTo((false, false, true)));
    }
}
