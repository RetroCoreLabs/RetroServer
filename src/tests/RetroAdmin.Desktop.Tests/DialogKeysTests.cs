//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs
// RetroFS -- Accessing yesterday's data with today's standards
//

using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.NUnit;
using Avalonia.Input;
using Avalonia.Threading;
using RetroAdmin.Desktop.Services.ServerControl;
using RetroAdmin.Desktop.ViewModels;
using RetroAdmin.Desktop.Views;

namespace RetroAdmin.Desktop.Tests;

/// <summary>
/// Esc closes a question without an answer (UI style guide: Enter and Esc on every dialog). The server file picker had
/// no Esc.
/// </summary>
[TestFixture]
public class DialogKeysTests
{
    /// <summary>
    /// The open file picker closes on Esc.
    /// </summary>
    [AvaloniaTest]
    public async Task FilePicker_EscCloses()
    {
        await using ManagementConnection connection = new ManagementConnection(new ServerConnectionSettings
        {
            Mode = ServerConnectionMode.Remote,
            Address = "https://localhost:5098",
            AllowUntrustedCertificate = true,
        });
        ServerFilePickerViewModel picker = new ServerFilePickerViewModel(connection);
        Window window = new Window { Content = new ServerFilePickerView { DataContext = picker } };
        window.Show();
        try
        {
            picker.IsOpen = true;
            Dispatcher.UIThread.RunJobs();
            window.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
            Dispatcher.UIThread.RunJobs();
            Assert.That(picker.IsOpen, Is.False, "Esc closes the picker");
        }
        finally
        {
            window.Close();
        }
    }
}
