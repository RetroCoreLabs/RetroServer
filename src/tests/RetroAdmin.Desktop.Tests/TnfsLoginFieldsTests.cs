//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs
// RetroFS -- Accessing yesterday's data with today's standards
//

using RetroAdmin.Desktop.Services;
using RetroAdmin.Desktop.ViewModels;

namespace RetroAdmin.Desktop.Tests;

/// <summary>
/// Safer TNFS logins (RetroIO 84721b3): the address range boxes and the TNFS password line.
/// </summary>
[TestFixture]
public class TnfsLoginFieldsTests
{
    /// <summary>
    /// Ranges are read one per line or split by commas and spaces, blanks are left out, and they go back one per line.
    /// </summary>
    [Test]
    public void AddressRanges_RoundTrip()
    {
        List<string> ranges = SettingsLines.ParseAddressRanges("192.168.1.0/24\r\n\r\n fd00::/8, 10.0.0.0/8 ");
        Assert.That(ranges, Is.EqualTo(new[] { "192.168.1.0/24", "fd00::/8", "10.0.0.0/8" }));
        Assert.That(SettingsLines.ParseAddressRanges(string.Empty), Is.Empty);
        Assert.That(SettingsLines.FormatAddressRanges(ranges), Is.EqualTo("192.168.1.0/24" + Environment.NewLine + "fd00::/8" + Environment.NewLine + "10.0.0.0/8"));
    }

    /// <summary>
    /// The line under the TNFS password says plainly whether the user can log in over TNFS by name.
    /// </summary>
    [Test]
    public void TnfsPasswordLine_IsPlain()
    {
        Assert.That(UsersViewModel.DescribeTnfsPassword(true), Does.Contain("never the main password"));
        Assert.That(UsersViewModel.DescribeTnfsPassword(false), Does.Contain("cannot log in over TNFS"));
    }
}
