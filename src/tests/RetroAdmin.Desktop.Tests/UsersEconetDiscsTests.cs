//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs
// RetroFS -- Accessing yesterday's data with today's standards
//

using RetroAdmin.Desktop.ViewModels;

namespace RetroAdmin.Desktop.Tests;

/// <summary>
/// The Users page's Econet disc boxes (RetroIO de4f1fa).
/// </summary>
[TestFixture]
public class UsersEconetDiscsTests
{
    /// <summary>
    /// Disc numbers go to one bit per disc and back, and a wrong or empty box keeps the stored value.
    /// </summary>
    [Test]
    public void DiscBits_RoundTrip()
    {
        Assert.That(UsersViewModel.ParseDiscBits("0, 1 3"), Is.EqualTo((ushort)0b1011));
        Assert.That(UsersViewModel.FormatDiscBits(0b1011), Is.EqualTo("0, 1, 3"));
        Assert.That(UsersViewModel.ParseDiscBits("15"), Is.EqualTo((ushort)0x8000));
        Assert.That(UsersViewModel.ParseDiscBits("16"), Is.Null);
        Assert.That(UsersViewModel.ParseDiscBits("a"), Is.Null);
        Assert.That(UsersViewModel.ParseDiscBits(string.Empty), Is.Null);
        Assert.That(UsersViewModel.FormatDiscBits(0), Is.Empty);
        Assert.That(UsersViewModel.ParseDiscNumber(" 2 "), Is.EqualTo((byte)2));
        Assert.That(UsersViewModel.ParseDiscNumber(string.Empty), Is.Null);
    }
}
