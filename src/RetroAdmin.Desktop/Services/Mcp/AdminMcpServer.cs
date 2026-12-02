//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs
// RetroFS -- Accessing yesterday's data with today's standards
//

using System;
using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using ModelContextProtocol.Protocol;
using RetroAdmin.Desktop.Services.ServerControl;
using RetroServer.Service;

namespace RetroAdmin.Desktop.Services.Mcp;

/// <summary>
/// The MCP server inside RetroAdmin: it starts with the window and stops with it, and listens on
/// one fixed TCP port on this computer only.
/// </summary>
/// <remarks>
/// <para><b>How to connect</b></para>
/// <c>claude mcp add --transport http retroadmin http://127.0.0.1:5721/mcp</c>
/// Several clients may connect at once. They all act through the window's signed-in connection,
/// see <see cref="AdminToolCatalog"/>.
/// <para><b>Why 127.0.0.1 only</b></para>
/// Every tool acts as the administrator signed in at the window, with no further password. On any
/// other address, anyone who could reach the port could manage the server.
/// <para><b>When the port is taken</b></para>
/// The server does not start and says so; it never picks another port, because a client
/// configured for 5721 would then reach whatever else holds it.
/// </remarks>
public sealed class AdminMcpServer : IAsyncDisposable
{
    /// <summary>
    /// The port RetroAdmin listens on unless --mcp-port says otherwise. Other MCP servers on this
    /// workstation use 5715 (RetroTerm) and 5720.
    /// </summary>
    public const int DefaultPort = 5721;

    private readonly WebApplication _app;

    private AdminMcpServer(WebApplication app, AdminToolCatalog catalog)
    {
        _app = app;
        Catalog = catalog;
    }

    /// <summary>
    /// Gets the tools this server offers.
    /// </summary>
    public AdminToolCatalog Catalog { get; }

    /// <summary>
    /// Gets the address clients connect to.
    /// </summary>
    public string Url => Catalog.McpUrl;

    /// <summary>
    /// Reads the port from the command line: --mcp-port=N or --mcp-port N.
    /// </summary>
    /// <param name="args">
    /// The program's arguments.
    /// </param>
    /// <returns>
    /// The port, or <see cref="DefaultPort"/> when none is given.
    /// </returns>
    /// <exception cref="ArgumentException">
    /// Thrown when the value is not a port number.
    /// </exception>
    public static int PortFrom(string[] args)
    {
        for (int i = 0; i < args.Length; i++)
        {
            string text = args[i];
            string? value = null;
            if (text.StartsWith("--mcp-port=", StringComparison.OrdinalIgnoreCase))
            {
                value = text.Substring("--mcp-port=".Length);
            }
            else if (string.Equals(text, "--mcp-port", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
            {
                value = args[i + 1];
            }

            if (value != null)
            {
                if (int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out int port) && port > 0 && port < 65536)
                {
                    return port;
                }

                throw new ArgumentException($"--mcp-port {value} is not a port number (1 to 65535).");
            }
        }

        return DefaultPort;
    }

    /// <summary>
    /// Starts the server.
    /// </summary>
    /// <param name="connection">
    /// Gives the connection the window uses.
    /// </param>
    /// <param name="port">
    /// The TCP port on 127.0.0.1.
    /// </param>
    /// <param name="cancellationToken">
    /// Stops the start.
    /// </param>
    /// <returns>
    /// The running server.
    /// </returns>
    /// <exception cref="InvalidOperationException">
    /// Thrown, with a message fit to show, when the port is already in use.
    /// </exception>
    public static async Task<AdminMcpServer> StartAsync(Func<ManagementConnection?> connection, int port, CancellationToken cancellationToken = default)
    {
        string url = $"http://127.0.0.1:{port}/mcp";
        AdminToolCatalog catalog = new AdminToolCatalog(connection, url);

        WebApplicationBuilder builder = WebApplication.CreateSlimBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls($"http://127.0.0.1:{port}");
        builder.Services
            .AddMcpServer(options =>
            {
                options.ServerInfo = new Implementation { Name = "RetroAdmin", Version = BuildIdentity.Short };
                options.ServerInstructions =
                    "RetroAdmin, the administration tool of RetroServer. THIS IS " + BuildIdentity.Describe() + ". " +
                    "Every tool acts on the RetroServer this RetroAdmin window is signed in to, as that administrator; " +
                    "call admin_connection first to see which server and user that is. There is one tool for every " +
                    "management call (admin_get_..., admin_update_..., admin_create_..., admin_delete_...). Each answer is " +
                    "the server's JSON. A settings update replaces the whole settings object, so read it with the matching " +
                    "admin_get_ tool, change the fields, and send it all back. Pages already open in the window show a " +
                    "change after they are reloaded. Once the window is signed in there are also window commands (ui_page_list, " +
                    "ui_page_open, ui_theme_set ...) that do what the menu and buttons do and read what is on screen; " +
                    "list the tools again after sign-in to see them.";
            })
            .WithHttpTransport()
            .WithListToolsHandler((request, ct) =>
                ValueTask.FromResult(new ListToolsResult { Tools = catalog.ToolsNow() }))
            .WithCallToolHandler((request, ct) =>
                new ValueTask<CallToolResult>(catalog.CallAsync(request.Params?.Name ?? string.Empty, request.Params?.Arguments, ct)));

        WebApplication app = builder.Build();
        app.MapMcp("/mcp");
        try
        {
            await app.StartAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (IsPortInUse(ex))
        {
            await app.DisposeAsync().ConfigureAwait(false);
            throw new InvalidOperationException(
                $"The MCP server is off: port {port} on 127.0.0.1 is already in use by another program. " +
                "Close that program, or start RetroAdmin with --mcp-port=<another port>.", ex);
        }

        return new AdminMcpServer(app, catalog);
    }

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        await _app.StopAsync().ConfigureAwait(false);
        await _app.DisposeAsync().ConfigureAwait(false);
    }

    private static bool IsPortInUse(Exception ex)
    {
        for (Exception? e = ex; e != null; e = e.InnerException)
        {
            if (e is SocketException { SocketErrorCode: SocketError.AddressAlreadyInUse } || e is HttpListenerException ||
                e.GetType().Name == "AddressInUseException")
            {
                return true;
            }
        }

        return false;
    }
}
