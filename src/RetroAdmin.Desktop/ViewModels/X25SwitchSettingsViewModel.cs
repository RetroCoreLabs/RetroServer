//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs
// RetroFS -- Accessing yesterday's data with today's standards
//

using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using RetroIO.Management.Contracts;
using RetroAdmin.Desktop.Services.ServerControl;

namespace RetroAdmin.Desktop.ViewModels;

/// <summary>
/// The X.25 switch's settings page: which configuration file the switch runs from, where its consoles listen, and an
/// editor for that file (ports, routes, hunt groups, permanent circuits, accounts, console users).
/// </summary>
/// <remarks>
/// The editor is built from the server's description of the file (api/v1/x25switch/schema), so this page knows no key
/// of its own: a key added to the switch shows up here with its title and help text. The server keeps the comments
/// and unknown keys in the file and checks every save with the switch's own reader, so a refused save comes back with
/// the reason, naming the section and key.
/// <para>
/// When the switch is running, a save asks whether to restart the switch so it uses what was saved (Ronny,
/// 2026-12-22). A restart restarts the switch alone, not RetroServer, and clears the calls that are up.
/// </para>
/// </remarks>
public partial class X25SwitchSettingsViewModel : ViewModelBase
{
    private readonly ManagementConnection _connection;

    // Kept only to send back: the on/off switch belongs to the Modules page.
    private bool _enabled;

    [ObservableProperty]
    private string _configFile = string.Empty;

    [ObservableProperty]
    private string _bindAddress = string.Empty;

    [ObservableProperty]
    private bool _running;

    [ObservableProperty]
    private string _failureReason = string.Empty;

    [ObservableProperty]
    private bool _restartRequired;

    [ObservableProperty]
    private string _filePath = string.Empty;

    [ObservableProperty]
    private string _settingsMessage = string.Empty;

    [ObservableProperty]
    private string _fileMessage = string.Empty;

    /// <summary>
    /// Asks the person whether to restart the switch now; answers true for yes.
    /// </summary>
    /// <param name="question">
    /// The question, in plain words.
    /// </param>
    /// <returns>
    /// True when the switch should be restarted now.
    /// </returns>
    public delegate Task<bool> RestartQuestion(string question);

    /// <summary>
    /// Initialises the page and reads the settings, the file description and the file.
    /// </summary>
    /// <param name="connection">
    /// The signed-in connection to the server.
    /// </param>
    public X25SwitchSettingsViewModel(ManagementConnection connection)
    {
        _connection = connection;
        _ = LoadSettingsAsync();
    }

    /// <summary>
    /// Gets or sets how the page asks whether to restart the switch. The view sets it to a dialog box; when it is not
    /// set (as in tests) the switch is not restarted and the page says a restart is needed.
    /// </summary>
    public RestartQuestion? AskRestart { get; set; }

    /// <summary>
    /// Gets the sections of the file, one group per kind (Switch, Network, Ports, Routes ...).
    /// </summary>
    public ObservableCollection<X25ConfigGroup> Groups { get; } = new();

    /// <summary>
    /// Gets the switch's state in words, for the line at the top.
    /// </summary>
    public string StateText =>
        Running
            ? (RestartRequired ? "Running, from older settings: restart the switch to use what is saved." : "Running.")
            : (FailureReason.Length > 0 ? "Not running: " + FailureReason : "Not running. Switch it on in Modules.");

    partial void OnRunningChanged(bool value) => OnPropertyChanged(nameof(StateText));

    partial void OnFailureReasonChanged(string value) => OnPropertyChanged(nameof(StateText));

    partial void OnRestartRequiredChanged(bool value) => OnPropertyChanged(nameof(StateText));

    [RelayCommand]
    private async Task LoadSettingsAsync()
    {
        if (!_connection.IsAuthenticated)
        {
            _connection.RaiseError("Not connected.");
            return;
        }

        ApiResponse<X25SwitchSettingsDto>? response = await _connection.Api.GetX25SwitchSettingsAsync();
        if (response is not { Success: true, Data: not null })
        {
            _connection.RaiseError(response?.Error?.Message ?? "Could not read the X.25 switch settings from the server.");
            return;
        }

        Fill(response.Data);
        SettingsMessage = string.Empty;
        await LoadFileAsync();
    }

    [RelayCommand]
    private async Task SaveSettingsAsync()
    {
        if (!_connection.IsAuthenticated)
        {
            _connection.RaiseError("Not connected.");
            return;
        }

        // The save writes every field, the on/off switch too. That switch belongs to the Modules page: send the
        // server's current value, not the one read when this tab opened.
        ApiResponse<X25SwitchSettingsDto>? now = await _connection.Api.GetX25SwitchSettingsAsync();
        if (now is not { Success: true, Data: not null })
        {
            _connection.RaiseError(now?.Error?.Message ?? "Could not read the current settings from the server.");
            return;
        }

        _enabled = now.Data.Enabled;
        ApiResponse<X25SwitchSettingsDto>? response = await _connection.Api.UpdateX25SwitchSettingsAsync(new X25SwitchSettingsDto
        {
            Enabled = _enabled,
            ConfigFile = ConfigFile.Trim(),
            BindAddress = BindAddress.Trim(),
        });

        if (response is not { Success: true, Data: not null })
        {
            _connection.RaiseError(response?.Error?.Message ?? "Could not save the X.25 switch settings.");
            return;
        }

        Fill(response.Data);
        SettingsMessage = "Saved.";
        await LoadFileAsync();
        await OfferRestartAsync();
    }

    [RelayCommand]
    private async Task LoadFileAsync()
    {
        Groups.Clear();
        FilePath = string.Empty;
        FileMessage = string.Empty;
        if (!_connection.IsAuthenticated || ConfigFile.Trim().Length == 0)
        {
            FileMessage = "Set a configuration file above and save, then its ports, routes and users can be edited here.";
            return;
        }

        ApiResponse<X25ConfigSchemaDto>? schema = await _connection.Api.GetX25SwitchSchemaAsync();
        ApiResponse<X25SwitchConfigDto>? config = await _connection.Api.GetX25SwitchConfigAsync();
        if (schema is not { Success: true, Data: not null } || config is not { Success: true, Data: not null })
        {
            FileMessage = config?.Error?.Message ?? schema?.Error?.Message ?? "Could not read the switch configuration file.";
            return;
        }

        FilePath = config.Data.FilePath;
        RestartRequired = RestartRequired || config.Data.RestartRequired;
        List<X25ConfigSectionKindDto> kinds = schema.Data.Sections;
        for (int i = 0; i < kinds.Count; i++)
        {
            Groups.Add(new X25ConfigGroup(kinds[i]));
        }

        List<X25ConfigSectionDto> sections = config.Data.Sections;
        for (int i = 0; i < sections.Count; i++)
        {
            X25ConfigGroup? group = GroupOf(sections[i].Name);
            group?.AddEntry(sections[i]);
        }

        for (int i = 0; i < Groups.Count; i++)
        {
            Groups[i].EnsureSingleEntry();
        }

        FileMessage = config.Data.Exists ? string.Empty : "The file does not exist yet; saving makes it.";
    }

    [RelayCommand]
    private async Task SaveFileAsync()
    {
        if (!_connection.IsAuthenticated)
        {
            _connection.RaiseError("Not connected.");
            return;
        }

        X25SwitchConfigDto request = new X25SwitchConfigDto();
        for (int g = 0; g < Groups.Count; g++)
        {
            Groups[g].AddTo(request.Sections);
        }

        ApiResponse<X25SwitchConfigDto>? response = await _connection.Api.UpdateX25SwitchConfigAsync(request);
        if (response is not { Success: true, Data: not null })
        {
            // The server's reason names the section and key, so it is shown as it is.
            FileMessage = response?.Error?.Message ?? "Could not save the switch configuration file.";
            return;
        }

        await LoadFileAsync();
        FileMessage = "Saved.";
        await RefreshStateAsync();
        await OfferRestartAsync();
    }

    [RelayCommand]
    private async Task RestartAsync()
    {
        if (!_connection.IsAuthenticated)
        {
            _connection.RaiseError("Not connected.");
            return;
        }

        ApiResponse<X25SwitchSettingsDto>? response = await _connection.Api.RestartX25SwitchAsync();
        if (response is not { Success: true, Data: not null })
        {
            SettingsMessage = response?.Error?.Message ?? "Could not restart the X.25 switch.";
            await RefreshStateAsync();
            return;
        }

        Fill(response.Data);
        SettingsMessage = "The switch has restarted.";
    }

    private async Task OfferRestartAsync()
    {
        if (!Running || !RestartRequired)
        {
            return;
        }

        RestartQuestion? ask = AskRestart;
        bool restart = ask != null && await ask(
            "The X.25 switch is running from the settings it had before this save. Restart the switch now to use the "
            + "new ones? Calls that are up now are cleared. RetroServer and its other parts keep running.");
        if (restart)
        {
            await RestartAsync();
        }
        else
        {
            SettingsMessage = "Saved. The switch uses it after a restart (the Restart button).";
        }
    }

    private async Task RefreshStateAsync()
    {
        ApiResponse<X25SwitchSettingsDto>? now = await _connection.Api.GetX25SwitchSettingsAsync();
        if (now is { Success: true, Data: not null })
        {
            Running = now.Data.Running;
            FailureReason = now.Data.FailureReason;
            RestartRequired = now.Data.RestartRequired;
        }
    }

    private X25ConfigGroup? GroupOf(string sectionName)
    {
        int dot = sectionName.IndexOf('.');
        string kind = dot < 0 ? sectionName : sectionName.Substring(0, dot);
        for (int i = 0; i < Groups.Count; i++)
        {
            if (Groups[i].Kind.Kind == kind)
            {
                return Groups[i];
            }
        }

        return null;
    }

    private void Fill(X25SwitchSettingsDto s)
    {
        _enabled = s.Enabled;
        ConfigFile = s.ConfigFile;
        BindAddress = s.BindAddress;
        Running = s.Running;
        FailureReason = s.FailureReason;
        RestartRequired = s.RestartRequired;
    }
}

/// <summary>
/// One kind of section in the switch file (Switch, Ports, Routes ...) with its entries.
/// </summary>
public partial class X25ConfigGroup : ObservableObject
{
    [ObservableProperty]
    private X25ConfigEntry? _selected;

    /// <summary>
    /// Initialises the group.
    /// </summary>
    /// <param name="kind">
    /// The section kind from the server's description.
    /// </param>
    public X25ConfigGroup(X25ConfigSectionKindDto kind)
    {
        Kind = kind;
    }

    /// <summary>
    /// Gets the section kind from the server's description.
    /// </summary>
    public X25ConfigSectionKindDto Kind { get; }

    /// <summary>
    /// Gets the group's title.
    /// </summary>
    public string Title => Kind.Title;

    /// <summary>
    /// Gets what the group is for.
    /// </summary>
    public string Description => Kind.Description;

    /// <summary>
    /// Gets whether the group holds numbered entries (ports, routes ...) that can be added and removed.
    /// </summary>
    public bool Numbered => Kind.MaxCount > 1;

    // Shown while no entry is chosen, so the field list always has a list to show.
    private static readonly ObservableCollection<X25ConfigField> NoFields = new();

    /// <summary>
    /// Gets the chosen entry's fields, or an empty list while none is chosen (a numbered section with no entries).
    /// </summary>
    /// <remarks>
    /// The page bound Selected.Fields until 2026-12-25; with nothing chosen Avalonia logged a binding error for every
    /// empty section each time the page was drawn (found by LiveServerWindowTests, which fail on binding errors).
    /// </remarks>
    public ObservableCollection<X25ConfigField> SelectedFields => Selected?.Fields ?? NoFields;

    partial void OnSelectedChanged(X25ConfigEntry? value) => OnPropertyChanged(nameof(SelectedFields));

    /// <summary>
    /// Gets the group's entries: one for a single section, any number for a numbered one.
    /// </summary>
    public ObservableCollection<X25ConfigEntry> Entries { get; } = new();

    /// <summary>
    /// Adds an entry from the file.
    /// </summary>
    /// <param name="section">
    /// The section as the server read it.
    /// </param>
    public void AddEntry(X25ConfigSectionDto section)
    {
        X25ConfigEntry entry = new X25ConfigEntry(section.Name, Kind);
        entry.Fill(section.Values);
        Entries.Add(entry);
        Selected ??= entry;
    }

    /// <summary>
    /// Gives a single section (Switch, Network) its one entry even when the file has none, so it can be filled in.
    /// </summary>
    public void EnsureSingleEntry()
    {
        if (!Numbered && Entries.Count == 0)
        {
            Entries.Add(new X25ConfigEntry(Kind.Kind, Kind));
            Selected = Entries[0];
        }
    }

    /// <summary>
    /// Adds this group's entries to a save request. A single section with nothing set is left out.
    /// </summary>
    /// <param name="into">
    /// The request's sections.
    /// </param>
    public void AddTo(List<X25ConfigSectionDto> into)
    {
        for (int i = 0; i < Entries.Count; i++)
        {
            X25ConfigSectionDto section = Entries[i].ToDto();
            if (!Numbered && section.Values.Count == 0)
            {
                continue;
            }

            into.Add(section);
        }
    }

    [RelayCommand]
    private void Add()
    {
        for (int n = 0; n < Kind.MaxCount; n++)
        {
            string name = Kind.Kind + "." + n.ToString(CultureInfo.InvariantCulture);
            if (FindEntry(name) == null)
            {
                X25ConfigEntry entry = new X25ConfigEntry(name, Kind);
                Entries.Add(entry);
                Selected = entry;
                return;
            }
        }
    }

    [RelayCommand]
    private void Remove()
    {
        X25ConfigEntry? entry = Selected;
        if (entry == null || !Numbered)
        {
            return;
        }

        int at = Entries.IndexOf(entry);
        Entries.Remove(entry);
        Selected = Entries.Count == 0 ? null : Entries[at < Entries.Count ? at : Entries.Count - 1];
    }

    private X25ConfigEntry? FindEntry(string name)
    {
        for (int i = 0; i < Entries.Count; i++)
        {
            if (Entries[i].Name == name)
            {
                return Entries[i];
            }
        }

        return null;
    }
}

/// <summary>
/// One section of the switch file, such as [port.0], with one field per key the switch reads there.
/// </summary>
public partial class X25ConfigEntry : ObservableObject
{
    private readonly X25ConfigSectionKindDto _kind;

    /// <summary>
    /// Initialises the entry with every key empty.
    /// </summary>
    /// <param name="name">
    /// The section name, such as port.0.
    /// </param>
    /// <param name="kind">
    /// The section kind from the server's description.
    /// </param>
    public X25ConfigEntry(string name, X25ConfigSectionKindDto kind)
    {
        Name = name;
        _kind = kind;
        for (int i = 0; i < kind.Keys.Count; i++)
        {
            X25ConfigField field = new X25ConfigField(kind.Keys[i]);
            field.PropertyChanged += (_, e) =>
            {
                if (e.PropertyName == nameof(X25ConfigField.Value) && field.Key.Key == "name")
                {
                    OnPropertyChanged(nameof(Label));
                }
            };
            Fields.Add(field);
        }

        // A port the switch reads must say its type: with no type key the switch skips the whole [port.N] section
        // without a word (SwitchConfigLoader), so a new port starts as an access port.
        if (kind.Kind == "port")
        {
            X25ConfigField? type = Find("type");
            if (type != null)
            {
                type.Value = "access";
            }
        }
    }

    /// <summary>
    /// Gets the section name, such as port.0.
    /// </summary>
    public string Name { get; }

    /// <summary>
    /// Gets the label in the list: the section name, and the entry's own name when it has one.
    /// </summary>
    public string Label
    {
        get
        {
            X25ConfigField? name = Find("name");
            return name == null || string.IsNullOrWhiteSpace(name.Value) ? Name : Name + "  " + name.Value;
        }
    }

    /// <summary>
    /// Gets one field per key the switch reads in this section.
    /// </summary>
    public ObservableCollection<X25ConfigField> Fields { get; } = new();

    /// <summary>
    /// Fills the fields from the file's values.
    /// </summary>
    /// <param name="values">
    /// The values as the server read them.
    /// </param>
    public void Fill(List<X25ConfigValueDto> values)
    {
        for (int i = 0; i < Fields.Count; i++)
        {
            Fields[i].Value = string.Empty;
        }

        for (int i = 0; i < values.Count; i++)
        {
            X25ConfigField? field = Find(values[i].Key);
            if (field == null)
            {
                continue;
            }

            field.SecretSet = values[i].SecretSet;
            field.Value = values[i].Value ?? string.Empty;
        }

        OnPropertyChanged(nameof(Label));
    }

    /// <summary>
    /// Makes the section for a save request: every field with a value; a stored password left empty is kept.
    /// </summary>
    /// <returns>
    /// The section.
    /// </returns>
    public X25ConfigSectionDto ToDto()
    {
        X25ConfigSectionDto dto = new X25ConfigSectionDto { Name = Name };
        for (int i = 0; i < Fields.Count; i++)
        {
            X25ConfigField field = Fields[i];
            string value = field.Value.Trim();
            if (field.Key.Secret && value.Length == 0)
            {
                if (field.SecretSet)
                {
                    // Null asks the server to keep the stored password.
                    dto.Values.Add(new X25ConfigValueDto { Key = field.Key.Key, Value = null });
                }

                continue;
            }

            if (value.Length > 0)
            {
                dto.Values.Add(new X25ConfigValueDto { Key = field.Key.Key, Value = value });
            }
        }

        return dto;
    }

    private X25ConfigField? Find(string key)
    {
        for (int i = 0; i < Fields.Count; i++)
        {
            if (Fields[i].Key.Key == key)
            {
                return Fields[i];
            }
        }

        return null;
    }
}

/// <summary>
/// One key of a section, as a field on the page.
/// </summary>
public partial class X25ConfigField : ObservableObject
{
    [ObservableProperty]
    private string _value = string.Empty;

    [ObservableProperty]
    private bool _secretSet;

    /// <summary>
    /// Initialises the field.
    /// </summary>
    /// <param name="key">
    /// The key from the server's description.
    /// </param>
    public X25ConfigField(X25ConfigKeyDto key)
    {
        Key = key;
        // A yes/no key with no default may be left unset, so the list starts with an empty choice.
        Choices = new List<string>(key.Choices);
        if (key.Kind == "YesNo" && Choices.Count == 0)
        {
            Choices.Add("yes");
            Choices.Add("no");
        }

        if ((key.Kind == "YesNo" || key.Kind == "Choice") && !Choices.Contains(string.Empty))
        {
            Choices.Insert(0, string.Empty);
        }
    }

    /// <summary>
    /// Gets the key from the server's description.
    /// </summary>
    public X25ConfigKeyDto Key { get; }

    /// <summary>
    /// Gets the field's label.
    /// </summary>
    public string Title => Key.Title;

    /// <summary>
    /// Gets the help text: what the key does, and the value the switch uses when the field is empty.
    /// </summary>
    public string Help => Key.DefaultValue.Length > 0 ? Key.Description + " Empty means " + Key.DefaultValue + "." : Key.Description;

    /// <summary>
    /// Gets the allowed words for a choice or yes/no field, with an empty choice first (leave the key out).
    /// </summary>
    public List<string> Choices { get; }

    /// <summary>
    /// Gets whether the field is a list of choices rather than free text.
    /// </summary>
    public bool IsChoice => Key.Kind == "YesNo" || Key.Kind == "Choice";

    /// <summary>
    /// Gets whether the field is free text (or a number, a list, a port).
    /// </summary>
    public bool IsText => !IsChoice && !Key.Secret;

    /// <summary>
    /// Gets whether the field is a password.
    /// </summary>
    public bool IsSecret => Key.Secret;

    /// <summary>
    /// Gets the grey text shown in an empty field.
    /// </summary>
    public string Placeholder =>
        Key.Secret
            ? (SecretSet ? "stored - leave empty to keep it" : "not set")
            : (Key.DefaultValue.Length > 0 ? Key.DefaultValue : string.Empty);

    partial void OnSecretSetChanged(bool value) => OnPropertyChanged(nameof(Placeholder));
}
