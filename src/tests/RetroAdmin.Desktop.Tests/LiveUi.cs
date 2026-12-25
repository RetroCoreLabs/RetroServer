//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs
// RetroFS -- Accessing yesterday's data with today's standards
//

using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Logging;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace RetroAdmin.Desktop.Tests;

/// <summary>
/// Helpers for the tests that drive RetroAdmin's real windows: find controls in the drawn tree, press them as a person
/// would, wait for what the screen shows, and save a picture of a window.
/// </summary>
/// <remarks>
/// Everything here reads the UI tree (the controls that are on screen, their text, whether they are visible and
/// enabled), never a view model, so a test fails when the screen is wrong even if the view model is right.
/// </remarks>
public static class LiveUi
{
    /// <summary>
    /// Pumps the UI until a condition holds, or fails with a message after the deadline.
    /// </summary>
    /// <param name="condition">
    /// The condition, read on the UI thread.
    /// </param>
    /// <param name="seconds">
    /// The deadline.
    /// </param>
    /// <param name="what">
    /// What is waited for, for the failure message.
    /// </param>
    /// <param name="detail">
    /// More words for the failure message, read only when it fails.
    /// </param>
    /// <returns>
    /// A task that completes when the condition holds.
    /// </returns>
    public static async Task WaitUntil(Func<bool> condition, double seconds, string what, Func<string>? detail = null)
    {
        DateTime end = DateTime.UtcNow.AddSeconds(seconds);
        while (true)
        {
            Dispatcher.UIThread.RunJobs();
            if (condition())
            {
                return;
            }

            if (DateTime.UtcNow > end)
            {
                Assert.Fail("Waited " + seconds + " s for: " + what + (detail == null ? string.Empty : "\n" + detail()));
            }

            // Lets the HTTP calls and the pages' timers run; the condition is checked again at once after.
            await Task.Delay(25);
        }
    }

    /// <summary>
    /// Finds every control of a type under a control, in tree order.
    /// </summary>
    /// <typeparam name="T">
    /// The control type.
    /// </typeparam>
    /// <param name="root">
    /// Where to look.
    /// </param>
    /// <returns>
    /// The controls found.
    /// </returns>
    public static List<T> All<T>(Visual root)
        where T : Visual
    {
        List<T> found = new List<T>();
        using (IEnumerator<Visual> e = root.GetVisualDescendants().GetEnumerator())
        {
            while (e.MoveNext())
            {
                if (e.Current is T t)
                {
                    found.Add(t);
                }
            }
        }

        return found;
    }

    /// <summary>
    /// Finds the one visible button with these words on it.
    /// </summary>
    /// <param name="root">
    /// Where to look.
    /// </param>
    /// <param name="words">
    /// The button's text.
    /// </param>
    /// <returns>
    /// The button.
    /// </returns>
    public static Button ButtonWith(Visual root, string words)
    {
        List<Button> buttons = All<Button>(root);
        Button? found = null;
        for (int i = 0; i < buttons.Count; i++)
        {
            if (buttons[i].IsEffectivelyVisible && buttons[i].Content is string text && text == words)
            {
                Assert.That(found, Is.Null, "two visible buttons say " + words);
                found = buttons[i];
            }
        }

        Assert.That(found, Is.Not.Null, "no visible button says " + words);
        return found!;
    }

    /// <summary>
    /// Presses a control with the (headless) mouse at its centre, after checking a person could press it: it is visible
    /// and enabled. The click goes through the window's hit test, so a control covered by another, or off screen, is
    /// not pressed - as for a person. (Raising Button.ClickEvent by hand does not run the button's command at all.)
    /// </summary>
    /// <param name="control">
    /// The button, or another control a person clicks.
    /// </param>
    public static void Press(Control control)
    {
        string name = control is ContentControl cc ? cc.Content?.ToString() ?? control.GetType().Name : control.GetType().Name;
        Assert.That(control.IsEffectivelyVisible, Is.True, "the control " + name + " is not visible");
        Assert.That(control.IsEffectivelyEnabled, Is.True, "the control " + name + " cannot be pressed");
        TopLevel? top = TopLevel.GetTopLevel(control);
        Assert.That(top, Is.Not.Null, name + " is not in a window");
        control.BringIntoView();
        Dispatcher.UIThread.RunJobs();

        // Avalonia finds what is under the mouse in the last frame drawn, and a headless window draws only on a render
        // tick: so the window is drawn below before the hit test and the click, or the click lands where things were one
        // layout ago (seen 2026-12-25: a side panel click hit nothing after the panel's rows had moved).
        AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        Dispatcher.UIThread.RunJobs();
        Point? at = control.TranslatePoint(new Point(control.Bounds.Width / 2, control.Bounds.Height / 2), top!);
        Assert.That(at, Is.Not.Null, name + ": no place on screen");

        // The mouse moves there first, as a person's does: that also closes a tooltip left open by the last place the
        // mouse was, which otherwise lies over the next control (seen 2026-12-25 on the side panel).
        top!.MouseMove(at!.Value, RawInputModifiers.None);
        Dispatcher.UIThread.RunJobs();
        AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        Dispatcher.UIThread.RunJobs();
        using (WriteableBitmap? drawn = top.CaptureRenderedFrame())
        {
            Assert.That(drawn, Is.Not.Null, name + ": its window does not draw");
        }

        // What a click at that point lands on must be the control or something inside it: anything else covers it.
        IInputElement? hit = top.InputHitTest(at.Value);
        Assert.That(hit is Visual v && (v == control || control.IsVisualAncestorOf(v)), Is.True,
            name + ": a click at its centre " + at.Value + " (window " + top.ClientSize + ", bounds " + top.Bounds + ") lands on " + hit?.GetType().Name + " " + (hit as Control)?.Name + " " + ((hit as Visual)?.GetVisualParent() as Control)?.GetType().Name);
        top.MouseDown(at!.Value, MouseButton.Left, RawInputModifiers.None);
        top.MouseUp(at.Value, MouseButton.Left, RawInputModifiers.None);
        Dispatcher.UIThread.RunJobs();
    }

    /// <summary>
    /// The visible text of every text block under a control, one per line, for failure messages.
    /// </summary>
    /// <param name="root">
    /// Where to look.
    /// </param>
    /// <returns>
    /// The text.
    /// </returns>
    public static string TextOf(Visual root)
    {
        List<TextBlock> blocks = All<TextBlock>(root);
        System.Text.StringBuilder sb = new System.Text.StringBuilder();
        for (int i = 0; i < blocks.Count; i++)
        {
            if (blocks[i].IsEffectivelyVisible && !string.IsNullOrEmpty(blocks[i].Text))
            {
                sb.Append(blocks[i].Text).Append('\n');
            }
        }

        return sb.ToString();
    }

    /// <summary>
    /// Says whether some visible text block under a control shows text that contains these words.
    /// </summary>
    /// <param name="root">
    /// Where to look.
    /// </param>
    /// <param name="words">
    /// The words.
    /// </param>
    /// <returns>
    /// True when the words are on screen.
    /// </returns>
    public static bool Shows(Visual root, string words)
    {
        List<TextBlock> blocks = All<TextBlock>(root);
        for (int i = 0; i < blocks.Count; i++)
        {
            if (blocks[i].IsEffectivelyVisible && blocks[i].Text != null && blocks[i].Text!.Contains(words, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Draws the window, checks the picture is not blank, and saves it under the test output for a person to look at.
    /// </summary>
    /// <param name="window">
    /// The window.
    /// </param>
    /// <param name="name">
    /// The file name, without .png.
    /// </param>
    /// <returns>
    /// The path of the saved picture.
    /// </returns>
    public static string Picture(Window window, string name)
    {
        AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        Dispatcher.UIThread.RunJobs();
        using WriteableBitmap? frame = window.CaptureRenderedFrame();
        Assert.That(frame, Is.Not.Null, name + ": nothing was drawn");
        string folder = Path.Combine(TestContext.CurrentContext.WorkDirectory, "live-pages");
        Directory.CreateDirectory(folder);
        string path = Path.Combine(folder, name + ".png");
        frame!.Save(path, PngBitmapEncoderOptions.Default);
        double share = ShareNotBackground(frame);
        Assert.That(share, Is.GreaterThan(0.01), name + ": the picture is blank (only " + share.ToString("P2") + " of it differs from the background); see " + path);
        return path;
    }

    // How much of the picture is not the most common colour: a blank page is one colour.
    private static double ShareNotBackground(WriteableBitmap frame)
    {
        using ILockedFramebuffer fb = frame.Lock();
        int width = fb.Size.Width;
        int height = fb.Size.Height;
        Dictionary<int, int> counts = new Dictionary<int, int>();
        int sampled = 0;
        for (int y = 0; y < height; y += 3)
        {
            for (int x = 0; x < width; x += 3)
            {
                int pixel = Marshal.ReadInt32(fb.Address, (y * fb.RowBytes) + (x * 4));
                counts.TryGetValue(pixel, out int n);
                counts[pixel] = n + 1;
                sampled++;
            }
        }

        int most = 0;
        using (Dictionary<int, int>.ValueCollection.Enumerator e = counts.Values.GetEnumerator())
        {
            while (e.MoveNext())
            {
                if (e.Current > most)
                {
                    most = e.Current;
                }
            }
        }

        return sampled == 0 ? 0 : (double)(sampled - most) / sampled;
    }
}

/// <summary>
/// Catches what Avalonia logs while a test runs: every binding warning or error, and every error from any area. A binding
/// that cannot find its property draws an empty field without a word on screen; this is where it shows.
/// </summary>
public sealed class UiProblemLog : ILogSink, IDisposable
{
    private readonly ILogSink? _before;
    private readonly List<string> _problems = new List<string>();
    private readonly object _lock = new object();

    /// <summary>
    /// Initializes a new instance of the <see cref="UiProblemLog"/> class and puts it in place of Avalonia's log.
    /// </summary>
    public UiProblemLog()
    {
        _before = Logger.Sink;
        Logger.Sink = this;
    }

    /// <summary>
    /// Gets what was caught so far, one line each.
    /// </summary>
    /// <returns>
    /// The lines.
    /// </returns>
    public List<string> Problems()
    {
        lock (_lock)
        {
            return new List<string>(_problems);
        }
    }

    /// <summary>
    /// Forgets what was caught so far.
    /// </summary>
    public void Clear()
    {
        lock (_lock)
        {
            _problems.Clear();
        }
    }

    /// <inheritdoc/>
    public bool IsEnabled(LogEventLevel level, string area) => Counts(level, area);

    /// <inheritdoc/>
    public void Log(LogEventLevel level, string area, object? source, string messageTemplate)
    {
        Add(level, area, source, messageTemplate, Array.Empty<object?>());
    }

    /// <inheritdoc/>
    public void Log(LogEventLevel level, string area, object? source, string messageTemplate, params object?[] propertyValues)
    {
        Add(level, area, source, messageTemplate, propertyValues);
    }

    /// <summary>
    /// Puts Avalonia's log back as it was.
    /// </summary>
    public void Dispose()
    {
        Logger.Sink = _before;
    }

    private static bool Counts(LogEventLevel level, string area)
    {
        return (area == LogArea.Binding && level >= LogEventLevel.Warning) || level >= LogEventLevel.Error;
    }

    private void Add(LogEventLevel level, string area, object? source, string template, object?[] values)
    {
        if (!Counts(level, area))
        {
            return;
        }

        string text = template;
        for (int i = 0; i < values.Length; i++)
        {
            text += " | " + values[i];
        }

        lock (_lock)
        {
            _problems.Add(level + " " + area + " (" + source?.GetType().Name + "): " + text);
        }
    }
}
