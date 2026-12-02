//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs
// RetroFS -- Accessing yesterday's data with today's standards
//

using CommunityToolkit.Mvvm.Input;
using RetroAdmin.Desktop.ViewModels;

namespace RetroAdmin.Desktop.Tests;

/// <summary>
/// A page is busy while one of its server commands runs, so the window can show the busy marker.
/// </summary>
[TestFixture]
public class BusyMarkerTests
{
    /// <summary>
    /// Busy from the command's start to its end, with no flag set by the page.
    /// </summary>
    [Test]
    public async Task Page_IsBusyWhileACommandRuns()
    {
        TestPage page = new TestPage();
        page.WatchCommands();
        Assert.That(page.IsBusy, Is.False);

        Task run = page.AskCommand.ExecuteAsync(null);
        Assert.That(page.IsBusy, Is.True, "Busy while the command waits");

        page.Answer.SetResult(true);
        await run;
        Assert.That(page.IsBusy, Is.False, "Not busy once it has its answer");
    }

    // A page with one command that waits until the test answers.
    private sealed class TestPage : ViewModelBase
    {
        public TestPage()
        {
            AskCommand = new AsyncRelayCommand(() => Answer.Task);
        }

        public TaskCompletionSource<bool> Answer { get; } = new TaskCompletionSource<bool>();

        public IAsyncRelayCommand AskCommand { get; }
    }
}
