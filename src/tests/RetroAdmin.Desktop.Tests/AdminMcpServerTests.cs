//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs
// RetroFS -- Accessing yesterday's data with today's standards
//

using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using RetroAdmin.Desktop.Services.Mcp;
using RetroAdmin.Desktop.Services.ServerControl;
using RetroIO.Management.Client;

namespace RetroAdmin.Desktop.Tests;

/// <summary>
/// The MCP server inside RetroAdmin: one tool for every management call, described by the
/// client's own documentation, acting through the window's connection, over real HTTP.
/// </summary>
[TestFixture]
public class AdminMcpServerTests
{
    /// <summary>
    /// Every public call of the management client is a tool, except the two the window owns
    /// (the server check and signing in), so a call RetroIO adds cannot be missed.
    /// </summary>
    [Test]
    public void EveryClientCall_IsATool()
    {
        AdminToolCatalog catalog = new AdminToolCatalog(() => null, "http://test/mcp");
        MethodInfo[] methods = typeof(ManagementApiClient).GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly);
        int expected = 0;
        for (int i = 0; i < methods.Length; i++)
        {
            MethodInfo m = methods[i];
            if (!typeof(Task).IsAssignableFrom(m.ReturnType) || m.Name == "ProbeAsync" || m.Name == "LoginAsync")
            {
                continue;
            }

            expected++;
            Assert.That(catalog.MethodOf(AdminToolCatalog.ToolName(m.Name)), Is.EqualTo(m.Name), m.Name);
        }

        Assert.That(catalog.Tools.Count, Is.EqualTo(expected + 1), "every call plus admin_connection");
        Assert.That(catalog.MethodOf("admin_login"), Is.Null);
    }

    /// <summary>
    /// Tool names are the call names in lower case with underscores.
    /// </summary>
    [Test]
    public void ToolName_IsSnakeCase()
    {
        Assert.That(AdminToolCatalog.ToolName("GetUsersAsync"), Is.EqualTo("admin_get_users"));
        Assert.That(AdminToolCatalog.ToolName("SetCosmosPackReadOnlyAsync"), Is.EqualTo("admin_set_cosmos_pack_read_only"));
        Assert.That(AdminToolCatalog.ToolName("DownloadXmsgHubPcapAsync"), Is.EqualTo("admin_download_xmsg_hub_pcap"));
    }

    /// <summary>
    /// Each tool is described by the client's XML documentation, not by its name in words, and the
    /// documentation is inside the program: RetroAdmin ships as one file, with nothing beside it.
    /// </summary>
    [Test]
    public void EveryTool_HasTheClientsOwnDescription()
    {
        AdminToolCatalog catalog = new AdminToolCatalog(() => null, "http://test/mcp");
        Assert.That(typeof(AdminToolCatalog).Assembly.GetManifestResourceNames(), Does.Contain("RetroIO.Management.Client.xml"));
        Tool users = Find(catalog, "admin_get_users");
        Assert.That(users.Description, Does.Not.StartWith("Get users."));
        Assert.That(users.Description!.Length, Is.GreaterThan(40));
    }

    /// <summary>
    /// The arguments are the call's parameters, all needed, and a request object lists its fields
    /// with the same help text the pages show.
    /// </summary>
    [Test]
    public void UpdateRights_SchemaNamesEveryField()
    {
        AdminToolCatalog catalog = new AdminToolCatalog(() => null, "http://test/mcp");
        JsonElement schema = Find(catalog, "admin_update_rights").InputSchema;
        string[] required = schema.GetProperty("required").Deserialize<string[]>()!;
        Assert.That(required, Is.EquivalentTo(new[] { "storageId", "path", "rights" }));

        JsonElement rights = schema.GetProperty("properties").GetProperty("rights");
        Assert.That(rights.GetProperty("type").GetString(), Is.EqualTo("object"));
        JsonElement owner = rights.GetProperty("properties").GetProperty("owner");
        Assert.That(owner.GetProperty("description").GetString(), Is.Not.Empty);
    }

    /// <summary>
    /// Before the window has signed in, a call says so instead of trying the server.
    /// </summary>
    [Test]
    public async Task NotSignedIn_SaysSo()
    {
        await using ManagementConnection connection = new ManagementConnection(At("http://127.0.0.1:1"));
        AdminToolCatalog catalog = new AdminToolCatalog(() => connection, "http://test/mcp");

        CallToolResult result = await catalog.CallAsync("admin_get_users", null, CancellationToken.None);

        Assert.That(result.IsError, Is.True);
        Assert.That(TextOf(result), Does.Contain("not signed in"));
    }

    /// <summary>
    /// A misspelled or missing argument is refused by name, never read as absent.
    /// </summary>
    [Test]
    public async Task WrongArguments_AreRefusedByName()
    {
        await using ManagementConnection connection = new ManagementConnection(At("http://127.0.0.1:1"));
        connection.Api.SetAccessToken("token");
        AdminToolCatalog catalog = new AdminToolCatalog(() => connection, "http://test/mcp");

        CallToolResult extra = await catalog.CallAsync("admin_get_rights", Args("{\"storageId\":\"s\",\"path\":\"a\",\"pth\":\"b\"}"), CancellationToken.None);
        CallToolResult missing = await catalog.CallAsync("admin_get_rights", Args("{\"storageId\":\"s\"}"), CancellationToken.None);

        Assert.That(TextOf(extra), Does.Contain("no argument called pth"));
        Assert.That(TextOf(missing), Does.Contain("path is missing"));
        Assert.That(extra.IsError, Is.True);
        Assert.That(missing.IsError, Is.True);
    }

    /// <summary>
    /// Over real HTTP: an MCP client lists the tools and calls one; the call reaches the management
    /// server with the window's token and the request object built from the JSON arguments, and the
    /// server's answer comes back whole.
    /// </summary>
    [Test]
    public async Task OverHttp_ACallReachesTheServer()
    {
        await using FakeManagementServer server = await FakeManagementServer.StartAsync();
        await using ManagementConnection connection = new ManagementConnection(At(server.Address));
        connection.Api.SetAccessToken("window-token");

        int port = FreePort();
        await using AdminMcpServer mcp = await AdminMcpServer.StartAsync(() => connection, port);
        await using McpClient client = await McpClient.CreateAsync(
            new HttpClientTransport(new HttpClientTransportOptions { Endpoint = new Uri(mcp.Url) }));

        IList<McpClientTool> tools = await client.ListToolsAsync();
        Assert.That(tools.Count, Is.EqualTo(mcp.Catalog.Tools.Count));

        Dictionary<string, object?> args = new Dictionary<string, object?>
        {
            ["storageId"] = "cosmos",
            ["path"] = "BOB/DATA:SYMB",
            ["rights"] = new Dictionary<string, object?> { ["owner"] = "BOB", ["ownerRights"] = "RWACD" },
        };
        CallToolResult result = await client.CallToolAsync("admin_update_rights", args);

        Assert.That(result.IsError, Is.Not.True, TextOf(result));
        Assert.That(server.LastRequest, Does.StartWith("PUT /api/v1/rights/cosmos/entry?path=BOB%2FDATA%3ASYMB"));
        Assert.That(server.LastAuthorization, Is.EqualTo("Bearer window-token"));
        Assert.That(server.LastBody, Does.Contain("\"owner\":\"BOB\""));
        Assert.That(TextOf(result), Does.Contain("\"success\": true"));

        CallToolResult state = await client.CallToolAsync("admin_connection", new Dictionary<string, object?>());
        Assert.That(TextOf(state), Does.Contain("\"signedIn\": true"));
    }

    /// <summary>
    /// A taken port stops the MCP server with a plain message; it never moves to another port.
    /// </summary>
    [Test]
    public async Task TakenPort_IsRefusedPlainly()
    {
        TcpListener holder = new TcpListener(IPAddress.Loopback, 0);
        holder.Start();
        try
        {
            int port = ((IPEndPoint)holder.LocalEndpoint).Port;
            InvalidOperationException? ex = Assert.ThrowsAsync<InvalidOperationException>(
                async () => await AdminMcpServer.StartAsync(() => null, port));
            Assert.That(ex!.Message, Does.Contain($"port {port}").And.Contain("already in use"));
        }
        finally
        {
            holder.Stop();
        }

        await Task.CompletedTask;
    }

    /// <summary>
    /// The port comes from --mcp-port in either form, 5721 without it, and a bad value is refused.
    /// </summary>
    [Test]
    public void PortFrom_ReadsTheCommandLine()
    {
        Assert.That(AdminMcpServer.PortFrom(Array.Empty<string>()), Is.EqualTo(5721));
        Assert.That(AdminMcpServer.PortFrom(new[] { "--mcp-port=6000" }), Is.EqualTo(6000));
        Assert.That(AdminMcpServer.PortFrom(new[] { "--mcp-port", "6001" }), Is.EqualTo(6001));
        Assert.Throws<ArgumentException>(() => AdminMcpServer.PortFrom(new[] { "--mcp-port=0" }));
    }

    private static ServerConnectionSettings At(string address) => new ServerConnectionSettings
    {
        Mode = ServerConnectionMode.Remote,
        Address = address,
        AllowUntrustedCertificate = true,
    };

    private static Tool Find(AdminToolCatalog catalog, string name)
    {
        for (int i = 0; i < catalog.Tools.Count; i++)
        {
            if (catalog.Tools[i].Name == name)
            {
                return catalog.Tools[i];
            }
        }

        throw new AssertionException($"no tool {name}");
    }

    private static Dictionary<string, JsonElement> Args(string json) =>
        JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(json)!;

    private static string TextOf(CallToolResult result) =>
        result.Content.Count > 0 && result.Content[0] is TextContentBlock text ? text.Text : string.Empty;

    private static int FreePort()
    {
        TcpListener probe = new TcpListener(IPAddress.Loopback, 0);
        probe.Start();
        int port = ((IPEndPoint)probe.LocalEndpoint).Port;
        probe.Stop();
        return port;
    }

    /// <summary>
    /// A stand-in management server: answers every request with success and an echo of the body,
    /// and keeps what it was sent.
    /// </summary>
    private sealed class FakeManagementServer : IAsyncDisposable
    {
        private readonly WebApplication _app;

        private FakeManagementServer(WebApplication app, string address)
        {
            _app = app;
            Address = address;
        }

        public string Address { get; }

        public string LastRequest { get; private set; } = string.Empty;

        public string LastAuthorization { get; private set; } = string.Empty;

        public string LastBody { get; private set; } = string.Empty;

        public static async Task<FakeManagementServer> StartAsync()
        {
            int port = FreePort();
            WebApplicationBuilder builder = WebApplication.CreateSlimBuilder();
            builder.Logging.ClearProviders();
            builder.WebHost.UseUrls($"http://127.0.0.1:{port}");
            WebApplication app = builder.Build();
            FakeManagementServer server = new FakeManagementServer(app, $"http://127.0.0.1:{port}");
            app.Run(async context =>
            {
                using StreamReader reader = new StreamReader(context.Request.Body);
                server.LastBody = await reader.ReadToEndAsync();
                server.LastRequest = context.Request.Method + " " + context.Request.Path + context.Request.QueryString;
                server.LastAuthorization = context.Request.Headers.Authorization.ToString();
                context.Response.ContentType = "application/json";
                string data = server.LastBody.Length > 0 ? server.LastBody : "null";
                await context.Response.WriteAsync("{\"success\":true,\"data\":" + data + ",\"message\":\"ok\"}");
            });
            await app.StartAsync();
            return server;
        }

        public async ValueTask DisposeAsync()
        {
            await _app.StopAsync();
            await _app.DisposeAsync();
        }
    }
}
