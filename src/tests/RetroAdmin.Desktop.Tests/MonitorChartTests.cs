//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs
// RetroFS -- Accessing yesterday's data with today's standards
//

using System.Diagnostics;
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.NUnit;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;
using LiveChartsCore.SkiaSharpView;
using RetroAdmin.Desktop.Services.ServerControl;
using RetroAdmin.Desktop.ViewModels;
using RetroAdmin.Desktop.Views;

namespace RetroAdmin.Desktop.Tests;

/// <summary>
/// The monitor pages' charts draw their line when there are numbers to draw. The other pictures have no data, so they
/// only show the empty chart.
/// </summary>
[TestFixture]
public class MonitorChartTests
{
    /// <summary>
    /// The TNFS monitor's first chart, given numbers, draws its lime line.
    /// </summary>
    [AvaloniaTest]
    public async Task TnfsRequests_DrawsItsLine()
    {
        await using ManagementConnection connection = new ManagementConnection(new ServerConnectionSettings
        {
            Mode = ServerConnectionMode.Remote,
            Address = "https://localhost:5098",
            AllowUntrustedCertificate = true,
        });
        TnfsMonitorViewModel tnfs = new TnfsMonitorViewModel(connection);
        ((LineSeries<double>)tnfs.RequestsSeries[0]).Values = new List<double> { 1, 8, 3, 9, 2, 7, 4 };
        Window window = new Window { Width = 1000, Height = 700, Content = new TnfsMonitorView { DataContext = tnfs } };
        window.Show();
        try
        {
            // The chart draws on its own timer, so look again until the line is there or the time is up.
            Stopwatch watch = Stopwatch.StartNew();
            int lime = 0;
            WriteableBitmap? frame = null;
            while (lime < 100 && watch.Elapsed < TimeSpan.FromSeconds(10))
            {
                Dispatcher.UIThread.RunJobs();
                AvaloniaHeadlessPlatform.ForceRenderTimerTick();
                // The picture before is released: each one holds native memory.
                frame?.Dispose();
                frame = window.CaptureRenderedFrame();
                lime = frame == null ? 0 : CountLime(frame);
                await Task.Delay(50);
            }

            frame?.Save(Path.Combine(PageScreenTests.ScreensFolder(), "tnfs-monitor-with-data.png"), global::Avalonia.Media.Imaging.PngBitmapEncoderOptions.Default);
            Assert.That(lime, Is.GreaterThanOrEqualTo(100), "Pixels of the lime line");
            frame?.Dispose();
        }
        finally
        {
            window.Close();
        }
    }

    // Bright green and little else: red and blue low. Green is the second byte in both RGBA and BGRA.
    private static int CountLime(WriteableBitmap frame)
    {
        int count = 0;
        using ILockedFramebuffer pixels = frame.Lock();
        byte[] row = new byte[pixels.RowBytes];
        for (int y = 0; y < pixels.Size.Height; y++)
        {
            Marshal.Copy(pixels.Address + (y * pixels.RowBytes), row, 0, row.Length);
            for (int x = 0; x < pixels.Size.Width; x++)
            {
                int at = x * 4;
                if (row[at] < 60 && row[at + 1] > 200 && row[at + 2] < 60)
                    count++;
            }
        }

        return count;
    }
}
