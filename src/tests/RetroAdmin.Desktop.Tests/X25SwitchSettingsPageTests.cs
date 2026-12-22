//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs
// RetroFS -- Accessing yesterday's data with today's standards
//

using System.Collections.Generic;
using RetroAdmin.Desktop.ViewModels;
using RetroIO.Management.Contracts;

namespace RetroAdmin.Desktop.Tests;

/// <summary>
/// Tests for the X.25 switch file editor's own rules (the server checks the file itself).
/// </summary>
[TestFixture]
public class X25SwitchSettingsPageTests
{
    [Test]
    public void ANewPort_StartsAsAnAccessPort_BecauseTheSwitchSkipsAPortWithNoType()
    {
        X25ConfigGroup ports = new X25ConfigGroup(PortKind());

        ports.AddCommand.Execute(null);
        X25ConfigSectionDto sent = ports.Entries[0].ToDto();

        Assert.That(sent.Name, Is.EqualTo("port.0"));
        Assert.That(Value(sent, "type"), Is.EqualTo("access"));
    }

    [Test]
    public void Add_TakesTheLowestFreeNumber()
    {
        X25ConfigGroup ports = new X25ConfigGroup(PortKind());
        ports.AddEntry(new X25ConfigSectionDto { Name = "port.0" });
        ports.AddEntry(new X25ConfigSectionDto { Name = "port.2" });

        ports.AddCommand.Execute(null);

        Assert.That(ports.Selected!.Name, Is.EqualTo("port.1"));
    }

    [Test]
    public void AStoredPasswordLeftEmpty_IsSentAsNull_SoTheServerKeepsIt_AndANewOneIsSent()
    {
        X25ConfigSectionKindDto users = new X25ConfigSectionKindDto
        {
            Kind = "user",
            MaxCount = 16,
            Keys = new List<X25ConfigKeyDto>
            {
                new X25ConfigKeyDto { Key = "name", Kind = "Text" },
                new X25ConfigKeyDto { Key = "password", Kind = "Text", Secret = true },
            },
        };
        X25ConfigEntry entry = new X25ConfigEntry("user.0", users);
        entry.Fill(new List<X25ConfigValueDto>
        {
            new X25ConfigValueDto { Key = "name", Value = "ops" },
            new X25ConfigValueDto { Key = "password", Value = null, SecretSet = true },
        });

        X25ConfigSectionDto kept = entry.ToDto();
        Assert.That(Find(kept, "password"), Is.Not.Null, "the password key is sent");
        Assert.That(Find(kept, "password")!.Value, Is.Null, "null keeps the stored one");

        entry.Fields[1].Value = "new-secret";
        Assert.That(Value(entry.ToDto(), "password"), Is.EqualTo("new-secret"));
    }

    [Test]
    public void ASingleSectionWithNothingSet_IsLeftOutOfTheSave()
    {
        X25ConfigSectionKindDto network = new X25ConfigSectionKindDto
        {
            Kind = "network",
            MaxCount = 1,
            Keys = new List<X25ConfigKeyDto> { new X25ConfigKeyDto { Key = "own_dnic", Kind = "List" } },
        };
        X25ConfigGroup group = new X25ConfigGroup(network);
        group.EnsureSingleEntry();
        List<X25ConfigSectionDto> sections = new List<X25ConfigSectionDto>();

        group.AddTo(sections);

        Assert.That(sections, Is.Empty);
    }

    private static X25ConfigSectionKindDto PortKind()
    {
        return new X25ConfigSectionKindDto
        {
            Kind = "port",
            MaxCount = 256,
            Keys = new List<X25ConfigKeyDto>
            {
                new X25ConfigKeyDto { Key = "name", Kind = "Text" },
                new X25ConfigKeyDto { Key = "type", Kind = "Choice", DefaultValue = "access", Choices = new List<string> { "access", "trunk" } },
                new X25ConfigKeyDto { Key = "port", Kind = "Number", DefaultValue = "1998" },
            },
        };
    }

    private static X25ConfigValueDto? Find(X25ConfigSectionDto section, string key)
    {
        for (int i = 0; i < section.Values.Count; i++)
        {
            if (section.Values[i].Key == key)
            {
                return section.Values[i];
            }
        }

        return null;
    }

    private static string? Value(X25ConfigSectionDto section, string key)
    {
        X25ConfigValueDto? found = Find(section, key);
        Assert.That(found, Is.Not.Null, "no key " + key);
        return found!.Value;
    }
}
