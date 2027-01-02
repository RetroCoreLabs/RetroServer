//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs
// RetroFS -- Accessing yesterday's data with today's standards
//

using System;
using System.Collections;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;
using System.Xml;
using ModelContextProtocol.Protocol;
using RetroAdmin.Desktop.Services.ServerControl;
using RetroAdmin.Desktop.Services.Ui;
using RetroServer.Service;
using RetroIO.Management.Client;

namespace RetroAdmin.Desktop.Services.Mcp;

/// <summary>
/// The MCP tools of RetroAdmin: one tool for every call of the management client, plus one that
/// says what RetroAdmin is connected to.
/// </summary>
/// <remarks>
/// <para><b>Why the tools are made from the client</b></para>
/// Every page of RetroAdmin does its work through <see cref="ManagementApiClient"/>. Making one
/// tool per public call of that client gives an MCP client everything the pages can do, and a
/// call RetroIO adds to the client becomes a tool with the next package, with no change here.
/// The tool text is the client's own XML documentation, and the fields of a request are described
/// by the same [Description] attributes the pages show as help text.
/// <para><b>One state, one call at a time</b></para>
/// All tools act through the connection the window signed in with, so an MCP client and the
/// person at the window manage the same server as the same administrator. Calls are made one at
/// a time, whoever sends them.
/// </remarks>
public sealed class AdminToolCatalog
{
    /// <summary>
    /// The start of every tool name made from a client call.
    /// </summary>
    public const string Prefix = "admin_";

    /// <summary>
    /// The tool that reports the connection instead of calling the server.
    /// </summary>
    public const string ConnectionTool = "admin_connection";

    // Calls that are not tools, each with the reason. The window signs in, and a tool that could
    // sign in as someone else would change who every page is acting as.
    private static readonly string[] s_excluded =
    {
        "ProbeAsync",  // the sign-in window's check that a server is there; admin_connection covers it
        "LoginAsync",  // signing in belongs to the window, see above
    };

    private static readonly JsonSerializerOptions s_json = new JsonSerializerOptions
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() },
    };

    private readonly Func<ManagementConnection?> _connection;
    private readonly SemaphoreSlim _oneAtATime = new SemaphoreSlim(1, 1);
    private readonly Dictionary<string, MethodInfo> _byName = new Dictionary<string, MethodInfo>(StringComparer.Ordinal);
    private readonly List<Tool> _tools = new List<Tool>();

    /// <summary>
    /// Builds the tool list from the management client.
    /// </summary>
    /// <param name="connection">
    /// Gives the connection the window uses, read at every call because signing in to another
    /// address replaces the client.
    /// </param>
    /// <param name="mcpUrl">
    /// The address this server answers on, reported by the connection tool.
    /// </param>
    /// <exception cref="InvalidOperationException">
    /// Thrown when two client calls would get the same tool name.
    /// </exception>
    public AdminToolCatalog(Func<ManagementConnection?> connection, string mcpUrl)
    {
        _connection = connection;
        McpUrl = mcpUrl;
        Dictionary<string, string> docs = ReadClientDocs();

        _tools.Add(new Tool
        {
            Name = ConnectionTool,
            Description = "Says which RetroServer this RetroAdmin is connected to, whether it is signed in and as whom, " +
                          "and which build of RetroAdmin answers. Call it first: every other tool acts on that server as that user.",
            InputSchema = ToElement(new JsonObject { ["type"] = "object", ["properties"] = new JsonObject() }),
        });

        MethodInfo[] methods = typeof(ManagementApiClient).GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly);
        for (int i = 0; i < methods.Length; i++)
        {
            MethodInfo method = methods[i];
            if (!typeof(Task).IsAssignableFrom(method.ReturnType) || Array.IndexOf(s_excluded, method.Name) >= 0)
            {
                continue;
            }

            string name = ToolName(method.Name);
            if (_byName.ContainsKey(name))
            {
                throw new InvalidOperationException($"Two management calls give the tool name {name}.");
            }

            _byName.Add(name, method);
            _tools.Add(new Tool
            {
                Name = name,
                Description = Describe(method, docs),
                InputSchema = ToElement(ParameterSchema(method, docs)),
            });
        }
    }

    /// <summary>
    /// Gets the address this server answers on.
    /// </summary>
    public string McpUrl { get; }

    /// <summary>
    /// Gets every tool, the connection tool first.
    /// </summary>
    public IReadOnlyList<Tool> Tools => _tools;

    /// <summary>
    /// Gets every tool there is now: the server calls, and once a main window is open, the window's own commands
    /// (ui_page_open, ui_theme_set ...).
    /// </summary>
    /// <returns>
    /// A new list.
    /// </returns>
    /// <remarks>
    /// The window commands exist only while a main window is open, so a client that listed the tools before sign-in
    /// has to list them again to see them.
    /// </remarks>
    public List<Tool> ToolsNow()
    {
        List<Tool> tools = new List<Tool>(_tools);
        UiCommands? ui = UiCommands.Current;
        if (ui == null)
            return tools;
        for (int i = 0; i < ui.All.Count; i++)
        {
            UiCommand command = ui.All[i];
            JsonObject properties = new JsonObject();
            JsonArray required = new JsonArray();
            if (command.ArgumentName != null)
            {
                properties[command.ArgumentName] = new JsonObject { ["type"] = "string", ["description"] = command.ArgumentHelp };
                required.Add(command.ArgumentName);
            }

            tools.Add(new Tool
            {
                Name = UiCommands.ToolName(command.Name),
                Description = "Window command " + command.Name + ": " + command.Description,
                InputSchema = ToElement(new JsonObject { ["type"] = "object", ["properties"] = properties, ["required"] = required }),
            });
        }

        return tools;
    }

    /// <summary>
    /// Gets the name of the client call behind a tool.
    /// </summary>
    /// <param name="toolName">
    /// The tool name.
    /// </param>
    /// <returns>
    /// The method name, or null when the tool is not made from a client call.
    /// </returns>
    public string? MethodOf(string toolName) =>
        _byName.TryGetValue(toolName, out MethodInfo? method) ? method.Name : null;

    /// <summary>
    /// Turns a client method name into a tool name, for example GetUsersAsync into admin_get_users.
    /// </summary>
    /// <param name="methodName">
    /// The client method name.
    /// </param>
    /// <returns>
    /// The tool name.
    /// </returns>
    public static string ToolName(string methodName)
    {
        string bare = methodName.EndsWith("Async", StringComparison.Ordinal) ? methodName.Substring(0, methodName.Length - 5) : methodName;
        StringBuilder text = new StringBuilder(Prefix);
        for (int i = 0; i < bare.Length; i++)
        {
            char c = bare[i];
            if (char.IsUpper(c) && i > 0 && !char.IsUpper(bare[i - 1]))
            {
                text.Append('_');
            }

            text.Append(char.ToLowerInvariant(c));
        }

        return text.ToString();
    }

    /// <summary>
    /// Runs one tool.
    /// </summary>
    /// <param name="name">
    /// The tool name.
    /// </param>
    /// <param name="arguments">
    /// The arguments, by parameter name.
    /// </param>
    /// <param name="cancellationToken">
    /// Stops waiting for a turn.
    /// </param>
    /// <returns>
    /// The server's whole answer as JSON, marked as an error when the server refused or the call failed.
    /// </returns>
    public async Task<CallToolResult> CallAsync(string name, IDictionary<string, JsonElement>? arguments, CancellationToken cancellationToken)
    {
        ManagementConnection? connection = _connection();
        if (name == ConnectionTool)
        {
            return Text(DescribeConnection(connection), false);
        }

        if (name.StartsWith("ui_", StringComparison.Ordinal))
        {
            return RunUi(name, arguments);
        }

        if (!_byName.TryGetValue(name, out MethodInfo? method))
        {
            return Text($"There is no tool called {name}. tools/list shows them all.", true);
        }

        if (connection == null || !connection.IsAuthenticated)
        {
            return Text("RetroAdmin is not signed in to a server. Sign in in the RetroAdmin window first; admin_connection shows the state.", true);
        }

        object?[] values;
        try
        {
            values = Arguments(method, arguments);
        }
        catch (Exception ex) when (ex is ArgumentException or JsonException or FormatException)
        {
            return Text(ex.Message, true);
        }

        await _oneAtATime.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            Task task = (Task)method.Invoke(connection.Api, values)!;
            await task.ConfigureAwait(false);
            object? result = method.ReturnType.IsGenericType ? method.ReturnType.GetProperty("Result")!.GetValue(task) : null;
            bool refused = result != null && result.GetType().GetProperty("Success") is PropertyInfo success && success.GetValue(result) is false;
            return Text(result == null ? "Done." : JsonSerializer.Serialize(result, result.GetType(), s_json), refused);
        }
        catch (Exception ex)
        {
            Exception inner = ex is TargetInvocationException { InnerException: not null } t ? t.InnerException! : ex;
            return Text($"The call failed: {inner.Message}", true);
        }
        finally
        {
            _oneAtATime.Release();
        }
    }

    // Runs a window command on the window's thread, as the menu or a button would.
    private static CallToolResult RunUi(string name, IDictionary<string, JsonElement>? arguments)
    {
        UiCommands? ui = UiCommands.Current;
        UiCommand? command = ui?.Find(name);
        if (ui == null || command == null)
        {
            return Text($"There is no window command {name} now. Window commands exist while the RetroAdmin main window is open (after sign-in); tools/list shows them.", true);
        }

        string? argument = null;
        if (command.ArgumentName != null && arguments != null && arguments.TryGetValue(command.ArgumentName, out JsonElement value))
        {
            argument = value.ValueKind == JsonValueKind.String ? value.GetString() : value.ToString();
        }

        try
        {
            return Text(ui.Run(command.Name, argument), false);
        }
        catch (ArgumentException ex)
        {
            return Text(ex.Message, true);
        }
    }

    private string DescribeConnection(ManagementConnection? connection)
    {
        JsonObject text = new JsonObject
        {
            ["retroAdminBuild"] = BuildIdentity.Describe(),
            ["mcpUrl"] = McpUrl,
        };
        if (connection == null)
        {
            text["signedIn"] = false;
            text["message"] = "RetroAdmin has no connection yet.";
        }
        else
        {
            text["server"] = connection.Lifecycle.Description;
            text["signedIn"] = connection.IsAuthenticated;
            text["user"] = connection.Username;
            text["liveUpdates"] = connection.IsLive;
        }

        return text.ToJsonString(s_json);
    }

    private static object?[] Arguments(MethodInfo method, IDictionary<string, JsonElement>? arguments)
    {
        ParameterInfo[] parameters = method.GetParameters();
        object?[] values = new object?[parameters.Length];
        for (int i = 0; i < parameters.Length; i++)
        {
            ParameterInfo p = parameters[i];
            if (arguments != null && arguments.TryGetValue(p.Name!, out JsonElement value))
            {
                values[i] = value.Deserialize(p.ParameterType, s_json);
            }
            else if (p.HasDefaultValue)
            {
                values[i] = p.DefaultValue;
            }
            else
            {
                throw new ArgumentException($"{p.Name} is missing. It is needed by {ToolName(method.Name)}.");
            }
        }

        if (arguments != null)
        {
            List<string> names = new List<string>(arguments.Keys);
            for (int n = 0; n < names.Count; n++)
            {
                bool known = false;
                for (int i = 0; i < parameters.Length; i++)
                {
                    known |= parameters[i].Name == names[n];
                }

                if (!known)
                {
                    // A misspelled name would otherwise be read as absent and the default used.
                    throw new ArgumentException($"{ToolName(method.Name)} has no argument called {names[n]}.");
                }
            }
        }

        return values;
    }

    private static CallToolResult Text(string text, bool isError) => new CallToolResult
    {
        Content = new List<ContentBlock> { new TextContentBlock { Text = text } },
        IsError = isError,
    };

    private static JsonElement ToElement(JsonObject schema) => JsonSerializer.Deserialize<JsonElement>(schema.ToJsonString());

    private static string Describe(MethodInfo method, Dictionary<string, string> docs)
    {
        string key = DocKey(method);
        string summary = docs.TryGetValue(key, out string? s) ? s : SplitWords(method.Name);
        string returns = docs.TryGetValue(key + "#returns", out string? r) ? " Returns: " + r : string.Empty;
        return summary + returns + " The answer is the server's JSON: success, data, message and error.";
    }

    private static JsonObject ParameterSchema(MethodInfo method, Dictionary<string, string> docs)
    {
        JsonObject properties = new JsonObject();
        JsonArray required = new JsonArray();
        ParameterInfo[] parameters = method.GetParameters();
        string key = DocKey(method);
        for (int i = 0; i < parameters.Length; i++)
        {
            ParameterInfo p = parameters[i];
            JsonObject schema = TypeSchema(p.ParameterType, 0);
            if (docs.TryGetValue(key + "#" + p.Name, out string? text))
            {
                schema["description"] = text;
            }

            properties[p.Name!] = schema;
            if (!p.HasDefaultValue)
            {
                required.Add(p.Name);
            }
        }

        JsonObject result = new JsonObject { ["type"] = "object", ["properties"] = properties };
        if (required.Count > 0)
        {
            result["required"] = required;
        }

        return result;
    }

    private static JsonObject TypeSchema(Type type, int depth)
    {
        Type bare = Nullable.GetUnderlyingType(type) ?? type;
        if (bare == typeof(string) || bare == typeof(Guid) || bare == typeof(DateTime) || bare == typeof(DateTimeOffset) || bare == typeof(TimeSpan))
        {
            return new JsonObject { ["type"] = "string" };
        }

        if (bare == typeof(bool))
        {
            return new JsonObject { ["type"] = "boolean" };
        }

        if (bare == typeof(int) || bare == typeof(long) || bare == typeof(short) || bare == typeof(byte) || bare == typeof(uint) || bare == typeof(ushort) || bare == typeof(ulong))
        {
            return new JsonObject { ["type"] = "integer" };
        }

        if (bare == typeof(double) || bare == typeof(float) || bare == typeof(decimal))
        {
            return new JsonObject { ["type"] = "number" };
        }

        if (bare.IsEnum)
        {
            JsonArray names = new JsonArray();
            string[] all = Enum.GetNames(bare);
            for (int i = 0; i < all.Length; i++)
            {
                names.Add(all[i]);
            }

            return new JsonObject { ["type"] = "string", ["enum"] = names };
        }

        Type? item = bare.IsArray ? bare.GetElementType() : ListItem(bare);
        if (item != null)
        {
            return new JsonObject { ["type"] = "array", ["items"] = depth > 5 ? new JsonObject() : TypeSchema(item, depth + 1) };
        }

        if (typeof(IDictionary).IsAssignableFrom(bare) || depth > 5)
        {
            return new JsonObject { ["type"] = "object" };
        }

        JsonObject properties = new JsonObject();
        PropertyInfo[] all2 = bare.GetProperties(BindingFlags.Public | BindingFlags.Instance);
        for (int i = 0; i < all2.Length; i++)
        {
            PropertyInfo property = all2[i];
            if (!property.CanWrite)
            {
                continue;
            }

            JsonObject schema = TypeSchema(property.PropertyType, depth + 1);
            if (property.GetCustomAttribute<DescriptionAttribute>() is DescriptionAttribute description)
            {
                schema["description"] = description.Description;
            }

            properties[JsonNamingPolicy.CamelCase.ConvertName(property.Name)] = schema;
        }

        return new JsonObject { ["type"] = "object", ["properties"] = properties };
    }

    private static Type? ListItem(Type type)
    {
        if (type == typeof(string) || !type.IsGenericType)
        {
            return null;
        }

        Type[] args = type.GetGenericArguments();
        return args.Length == 1 && typeof(IEnumerable).IsAssignableFrom(type) ? args[0] : null;
    }

    private static string DocKey(MethodInfo method) => "M:" + method.DeclaringType!.FullName + "." + method.Name;

    private static string SplitWords(string methodName)
    {
        string name = ToolName(methodName).Substring(Prefix.Length).Replace('_', ' ');
        return char.ToUpperInvariant(name[0]) + name.Substring(1) + ".";
    }

    // The client's XML documentation, shipped in its package and embedded in RetroAdmin (the
    // EmbeddedResource in RetroAdmin.Desktop.csproj). Keys are "M:Type.Method" without the parameter list,
    // which is enough because the client has no two calls with the same name, plus "#returns" and
    // "#parameter" for those parts.
    private static Dictionary<string, string> ReadClientDocs()
    {
        Dictionary<string, string> docs = new Dictionary<string, string>(StringComparer.Ordinal);
        string resource = typeof(ManagementApiClient).Assembly.GetName().Name + ".xml";
        using Stream stream = typeof(AdminToolCatalog).Assembly.GetManifestResourceStream(resource)
            ?? throw new InvalidOperationException($"The documentation {resource} is missing from the program; RetroAdmin.Desktop.csproj embeds it.");

        XmlDocument xml = new XmlDocument();
        xml.Load(stream);
        XmlNodeList? members = xml.SelectNodes("/doc/members/member");
        if (members == null)
        {
            return docs;
        }

        for (int i = 0; i < members.Count; i++)
        {
            XmlElement member = (XmlElement)members[i]!;
            string name = member.GetAttribute("name");
            int bracket = name.IndexOf('(');
            string key = bracket < 0 ? name : name.Substring(0, bracket);
            if (!key.StartsWith("M:", StringComparison.Ordinal))
            {
                continue;
            }

            AddDoc(docs, key, member.SelectSingleNode("summary"));
            AddDoc(docs, key + "#returns", member.SelectSingleNode("returns"));
            XmlNodeList? parameters = member.SelectNodes("param");
            for (int p = 0; parameters != null && p < parameters.Count; p++)
            {
                XmlElement param = (XmlElement)parameters[p]!;
                AddDoc(docs, key + "#" + param.GetAttribute("name"), param);
            }
        }

        return docs;
    }

    private static void AddDoc(Dictionary<string, string> docs, string key, XmlNode? node)
    {
        if (node == null)
        {
            return;
        }

        // A see cref keeps its last name part, so the sentence still reads.
        StringBuilder text = new StringBuilder();
        AppendText(node, text);
        string flat = string.Join(' ', text.ToString().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        if (flat.Length > 0)
        {
            docs[key] = flat;
        }
    }

    private static void AppendText(XmlNode node, StringBuilder text)
    {
        for (int i = 0; i < node.ChildNodes.Count; i++)
        {
            XmlNode child = node.ChildNodes[i]!;
            if (child is XmlText or XmlWhitespace or XmlCDataSection)
            {
                text.Append(child.Value).Append(' ');
            }
            else if (child is XmlElement element && (element.Name == "see" || element.Name == "paramref"))
            {
                string reference = element.HasAttribute("cref") ? element.GetAttribute("cref") : element.GetAttribute("name");
                int dot = reference.LastIndexOf('.');
                text.Append(dot >= 0 ? reference.Substring(dot + 1) : reference).Append(' ');
            }
            else
            {
                AppendText(child, text);
            }
        }
    }
}
