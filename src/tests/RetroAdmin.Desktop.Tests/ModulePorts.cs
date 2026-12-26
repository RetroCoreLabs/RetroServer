//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs
// RetroFS -- Accessing yesterday's data with today's standards
//

using System.Net;
using System.Net.NetworkInformation;
using RetroAdmin.Desktop.ViewModels;

namespace RetroAdmin.Desktop.Tests;

/// <summary>
/// The ports the test server's modules were told to use, and whether the system says something listens on them now.
/// </summary>
/// <remarks>
/// <para>
/// Ronny, 2026-12-25: a module switch that the server reports as "running" is not proof the module works. This asks the
/// operating system's own table of listening sockets, so "on" means the port really is open and "off" means it really
/// is closed again. Every port here was handed to this test server alone (<see cref="LiveServer"/> picks free ones),
/// so nothing else on the computer listens on them.
/// </para>
/// <para>
/// The COSMOS file server has no port of its own (it answers inside the XMSG node); it is checked by its packs instead.
/// </para>
/// </remarks>
public sealed class ModulePorts
{
    /// <summary>
    /// Creates the list.
    /// </summary>
    /// <param name="tnfs">
    /// TNFS, on TCP and UDP.
    /// </param>
    /// <param name="econet">
    /// Econet over AUN, on UDP.
    /// </param>
    /// <param name="driveWire">
    /// DriveWire, on TCP.
    /// </param>
    /// <param name="hub">
    /// The XMSG hub, on TCP.
    /// </param>
    /// <param name="dialUp">
    /// Dial-up, on TCP.
    /// </param>
    /// <param name="program">
    /// The XMSG node's port for programs, on TCP.
    /// </param>
    /// <param name="xot">
    /// The X.25 switch's first XOT port, on TCP.
    /// </param>
    public ModulePorts(int tnfs, int econet, int driveWire, int hub, int dialUp, int program, int xot)
    {
        Tnfs = tnfs;
        Econet = econet;
        DriveWire = driveWire;
        Hub = hub;
        DialUp = dialUp;
        Program = program;
        Xot = xot;
    }

    /// <summary>
    /// Gets the TNFS port.
    /// </summary>
    public int Tnfs { get; }

    /// <summary>
    /// Gets the Econet port.
    /// </summary>
    public int Econet { get; }

    /// <summary>
    /// Gets the DriveWire port.
    /// </summary>
    public int DriveWire { get; }

    /// <summary>
    /// Gets the XMSG hub port.
    /// </summary>
    public int Hub { get; }

    /// <summary>
    /// Gets the dial-up port.
    /// </summary>
    public int DialUp { get; }

    /// <summary>
    /// Gets the XMSG node's program port.
    /// </summary>
    public int Program { get; }

    /// <summary>
    /// Gets the X.25 switch's first XOT port.
    /// </summary>
    public int Xot { get; }

    /// <summary>
    /// Says which ports of a module are listened on now, in words, or null for a module with no port of its own.
    /// </summary>
    /// <param name="key">
    /// The module's key on the Modules page.
    /// </param>
    /// <param name="open">
    /// True when every port of the module is listened on now.
    /// </param>
    /// <param name="closed">
    /// True when none of them is.
    /// </param>
    /// <returns>
    /// The module's ports in words, for a failure message; null when it has none.
    /// </returns>
    public string? Check(string key, out bool open, out bool closed)
    {
        IPGlobalProperties table = IPGlobalProperties.GetIPGlobalProperties();
        IPEndPoint[] tcp = table.GetActiveTcpListeners();
        IPEndPoint[] udp = table.GetActiveUdpListeners();
        switch (key)
        {
            case ModulesViewModel.Tnfs:
                bool t = Has(tcp, Tnfs);
                bool u = Has(udp, Tnfs);
                open = t && u;
                closed = !t && !u;
                return "TNFS TCP " + Tnfs + " " + Word(t) + ", UDP " + Tnfs + " " + Word(u);
            case ModulesViewModel.Econet:
                return One(udp, Econet, "Econet UDP", out open, out closed);
            case ModulesViewModel.DriveWire:
                return One(tcp, DriveWire, "DriveWire TCP", out open, out closed);
            case ModulesViewModel.XmsgHub:
                return One(tcp, Hub, "XMSG hub TCP", out open, out closed);
            case ModulesViewModel.XmsgNode:
                return One(tcp, Program, "XMSG node program port TCP", out open, out closed);
            case ModulesViewModel.DialUp:
                return One(tcp, DialUp, "dial-up TCP", out open, out closed);
            case ModulesViewModel.X25Switch:
                return One(tcp, Xot, "X.25 switch XOT TCP", out open, out closed);
            default:
                open = false;
                closed = false;
                return null;
        }
    }

    private static string One(IPEndPoint[] list, int port, string what, out bool open, out bool closed)
    {
        open = Has(list, port);
        closed = !open;
        return what + " " + port + " " + Word(open);
    }

    private static string Word(bool listened) => listened ? "listened on" : "not listened on";

    private static bool Has(IPEndPoint[] list, int port)
    {
        for (int i = 0; i < list.Length; i++)
        {
            if (list[i].Port == port)
            {
                return true;
            }
        }

        return false;
    }
}
