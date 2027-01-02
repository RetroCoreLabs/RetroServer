//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs
// RetroFS -- Accessing yesterday's data with today's standards
//

using System.Net;
using System.Net.Sockets;
using System.Text;
using RetroAdmin.Desktop.Services.ServerControl;
using RetroAdmin.Desktop.ViewModels;

namespace RetroAdmin.Desktop.Tests;

/// <summary>
/// The connect-then-sign-in order, and what the user is shown at each step.
/// </summary>
/// <remarks>
/// The first version of this window asked for a user name and password up front and only then
/// tried to reach the server, so "nothing is listening" arrived as a failed sign-in. These tests
/// pin the corrected order: the credential fields do not appear until a server has answered.
/// </remarks>
[TestFixture]
public class ConnectBeforeCredentialsTests
{
    /// <summary>
    /// Settings pointing at a port with nothing on it.
    /// </summary>
    /// <param name="mode">
    /// Connection mode to use.
    /// </param>
    /// <returns>
    /// The settings.
    /// </returns>
    private static ServerConnectionSettings NoServerAt(ServerConnectionMode mode) =>
        new ServerConnectionSettings
        {
            Mode = mode,
            Address = "https://localhost:5098",
            AllowUntrustedCertificate = true
        };

    [Test]
    public async Task NoServer_ReportsNoServer_AndNeverAsksForCredentials()
    {
        await using ManagementConnection connection =
            new ManagementConnection(NoServerAt(ServerConnectionMode.Remote));

        ReachabilityResult result = await connection.ProbeAsync();

        Assert.Multiple(() =>
        {
            Assert.That(result.State, Is.EqualTo(Reachability.NoServer));
            Assert.That(result.ServerPresent, Is.False);

            // The message must say the server is missing, not blame the user's credentials.
            Assert.That(result.Message, Does.Contain("5098"));
            Assert.That(result.Message.ToLowerInvariant(), Does.Not.Contain("password"));
            Assert.That(result.Message.ToLowerInvariant(), Does.Not.Contain("username"));
        });
    }

    [Test]
    public void NoServer_HidesTheCredentialFields()
    {
        ManagementConnection connection =
            new ManagementConnection(NoServerAt(ServerConnectionMode.Remote));

        LoginViewModel vm = new LoginViewModel(connection);

        Assert.Multiple(() =>
        {
            Assert.That(vm.ShowCredentials, Is.False,
                "credentials must not be asked for before a server has answered");
            Assert.That(vm.ShowConnect, Is.True);
        });
    }

    [Test]
    public void NoServer_OffersToStartOne_OnlyWhenThisModeCan()
    {
        ManagementConnection local =
            new ManagementConnection(NoServerAt(ServerConnectionMode.LocalSubprocess));
        ManagementConnection remote =
            new ManagementConnection(NoServerAt(ServerConnectionMode.Remote));

        LoginViewModel localVm = new LoginViewModel(local);
        LoginViewModel remoteVm = new LoginViewModel(remote);

        Assert.Multiple(() =>
        {
            Assert.That(localVm.ShowStartServer, Is.True,
                "a local server is ours to start");
            Assert.That(remoteVm.ShowStartServer, Is.False,
                "a remote server runs on another machine; offering a start button that cannot " +
                "work is worse than not offering one");
        });

        (local.Lifecycle as IDisposable)?.Dispose();
        (remote.Lifecycle as IDisposable)?.Dispose();
    }

    [Test]
    public async Task SignIn_BeforeConnecting_IsRefusedWithoutTouchingCredentials()
    {
        await using ManagementConnection connection =
            new ManagementConnection(NoServerAt(ServerConnectionMode.Remote));

        LoginViewModel vm = new LoginViewModel(connection)
        {
            Username = "admin",
            Password = "whatever"
        };

        await vm.SignInCommand.ExecuteAsync(null);

        Assert.Multiple(() =>
        {
            Assert.That(connection.IsAuthenticated, Is.False);
            Assert.That(vm.StatusMessage, Does.Contain("Connect"),
                "the guard must say to connect first, not that the sign-in failed");
        });
    }

    /// <summary>
    /// The password box and the Sign in button come only when a press on them is acted on. They came while the server was
    /// still asked for its version, and a press in that moment was lost.
    /// </summary>
    [Test]
    public async Task SignIn_IsShownOnlyWhenAPressCounts()
    {
        using TcpListener listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        TaskCompletionSource versionAsked = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource answerNow = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using CancellationTokenSource stop = new CancellationTokenSource();
        Task serving = ServeAsync(listener, versionAsked, answerNow.Task, stop.Token);
        await using ManagementConnection connection = new ManagementConnection(new ServerConnectionSettings
        {
            Mode = ServerConnectionMode.Remote,
            Address = "http://127.0.0.1:" + ((IPEndPoint)listener.LocalEndpoint).Port,
        });
        LoginViewModel vm = new LoginViewModel(connection);

        // The server has said who it is for, and holds back its version.
        await versionAsked.Task.WaitAsync(TimeSpan.FromSeconds(20));
        await Task.Delay(200);
        Assert.That(vm.ShowCredentials && vm.IsBusy, Is.False, "the Sign in button is on screen while a press on it is refused");

        answerNow.SetResult();
        DateTime end = DateTime.UtcNow.AddSeconds(20);
        while (!vm.ShowCredentials || vm.IsBusy)
        {
            Assert.That(DateTime.UtcNow, Is.LessThan(end), "the window did not ask for the password: " + vm.StatusMessage);
            await Task.Delay(20);
        }

        Assert.That(vm.ServerBuild, Does.StartWith("RetroServer 1.2.3"));
        stop.Cancel();
        listener.Stop();
        await serving;
    }

    // A server that wants a login (401 on everything) and answers /version only when told to.
    private static async Task ServeAsync(TcpListener listener, TaskCompletionSource versionAsked, Task answerNow, CancellationToken stop)
    {
        try
        {
            while (!stop.IsCancellationRequested)
            {
                using TcpClient client = await listener.AcceptTcpClientAsync(stop);
                using NetworkStream stream = client.GetStream();
                using StreamReader reader = new StreamReader(stream, Encoding.ASCII);
                string request = await reader.ReadLineAsync(stop) ?? string.Empty;
                string? line = request;
                while (!string.IsNullOrEmpty(line))
                {
                    line = await reader.ReadLineAsync(stop);
                }

                string reply = "HTTP/1.1 401 Unauthorized\r\nContent-Length: 0\r\nConnection: close\r\n\r\n";
                if (request.Contains("/version", StringComparison.Ordinal))
                {
                    versionAsked.TrySetResult();
                    await answerNow;
                    reply = "HTTP/1.1 200 OK\r\nContent-Length: 17\r\nConnection: close\r\n\r\nRetroServer 1.2.3";
                }

                await stream.WriteAsync(Encoding.ASCII.GetBytes(reply), stop);
            }
        }
        catch (OperationCanceledException)
        {
            // The test is over.
        }
        catch (SocketException) when (stop.IsCancellationRequested)
        {
            // The test is over.
        }
    }
}
