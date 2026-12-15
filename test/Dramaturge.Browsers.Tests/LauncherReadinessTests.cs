// <copyright file="LauncherReadinessTests.cs" company="WebDriverBiDi.NET Committers">
// Copyright (c) WebDriverBiDi.NET Committers. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Dramaturge.Browsers;

using System.Diagnostics;
using Dramaturge.Browsers.TestUtilities;

public class LauncherReadinessTests
{
    [Fact]
    public async Task ChromeLaunchReportsDevToolsEndpoint()
    {
        using FakeBrowserSetup fakeBrowser = new();
        await using BrowserLauncher launcher = fakeBrowser.Apply(BrowserLauncher.Configure(BrowserKind.Chrome)).AtLocation(FakeBrowserSetup.ExecutablePath).Build();
        await launcher.StartAsync(TestContext.Current.CancellationToken);

        BrowserInstance instance = await launcher.LaunchBrowserAsync(TestContext.Current.CancellationToken);

        Assert.Equal($"ws://127.0.0.1:{launcher.Port}/devtools/browser/fake-browser", instance.ConnectionString);
        Assert.True(launcher.IsRunning);
        await launcher.QuitBrowserAsync(TestContext.Current.CancellationToken);
        Assert.False(launcher.IsRunning);
    }

    [Fact]
    public async Task ChromeLaunchReportsExitCodeWhenBrowserExitsBeforeReady()
    {
        using FakeBrowserSetup fakeBrowser = new(mode: "exit:3");
        await using BrowserLauncher launcher = fakeBrowser.Apply(BrowserLauncher.Configure(BrowserKind.Chrome)).AtLocation(FakeBrowserSetup.ExecutablePath).Build();
        await launcher.StartAsync(TestContext.Current.CancellationToken);

        BrowserLaunchException exception = await Assert.ThrowsAsync<BrowserLaunchException>(() => launcher.LaunchBrowserAsync(TestContext.Current.CancellationToken));

        Assert.Contains("exited with code 3", exception.Message);
    }

    [Fact]
    public async Task ChromeLaunchTimesOutWhenBrowserNeverReportsReady()
    {
        using FakeBrowserSetup fakeBrowser = new(mode: "silent");
        await using BrowserLauncher launcher = fakeBrowser.Apply(BrowserLauncher.Configure(BrowserKind.Chrome)).AtLocation(FakeBrowserSetup.ExecutablePath).Build();
        launcher.InitializationTimeout = TimeSpan.FromSeconds(1);
        await launcher.StartAsync(TestContext.Current.CancellationToken);

        BrowserLaunchException exception = await Assert.ThrowsAsync<BrowserLaunchException>(() => launcher.LaunchBrowserAsync(TestContext.Current.CancellationToken));

        Assert.Contains("did not report its DevTools endpoint within 1 seconds", exception.Message);
    }

    [Theory]
    [InlineData("127.0.0.1")]
    [InlineData("[::1]")]
    public async Task FirefoxLaunchReportsSessionEndpointAtTheAddressFirefoxReports(string host)
    {
        using FakeBrowserSetup fakeBrowser = new(host: host);
        await using BrowserLauncher launcher = fakeBrowser.Apply(BrowserLauncher.Configure(BrowserKind.Firefox)).AtLocation(FakeBrowserSetup.ExecutablePath).Build();
        await launcher.StartAsync(TestContext.Current.CancellationToken);

        BrowserInstance instance = await launcher.LaunchBrowserAsync(TestContext.Current.CancellationToken);

        Assert.NotEqual(0, launcher.Port);
        Assert.Equal($"ws://{host}:{launcher.Port}/session", instance.ConnectionString);
        Assert.True(launcher.IsRunning);
        await launcher.QuitBrowserAsync(TestContext.Current.CancellationToken);
        Assert.False(launcher.IsRunning);
    }

    [Fact]
    public async Task FirefoxLaunchReportsExitCodeWhenBrowserExitsBeforeReady()
    {
        using FakeBrowserSetup fakeBrowser = new(mode: "exit:3");
        await using BrowserLauncher launcher = fakeBrowser.Apply(BrowserLauncher.Configure(BrowserKind.Firefox)).AtLocation(FakeBrowserSetup.ExecutablePath).Build();
        await launcher.StartAsync(TestContext.Current.CancellationToken);

        BrowserLaunchException exception = await Assert.ThrowsAsync<BrowserLaunchException>(() => launcher.LaunchBrowserAsync(TestContext.Current.CancellationToken));

        Assert.Contains("exited with code 3", exception.Message);
    }

    [Theory]
    [InlineData(BrowserKind.Chrome)]
    [InlineData(BrowserKind.Firefox)]
    public async Task ConnectionExceptionExplainsTheStateOfTheBrowser(BrowserKind browserKind)
    {
        using FakeBrowserSetup fakeBrowser = new();
        await using BrowserLauncher launcher = fakeBrowser.Apply(BrowserLauncher.Configure(browserKind)).AtLocation(FakeBrowserSetup.ExecutablePath).Build();
        await launcher.StartAsync(TestContext.Current.CancellationToken);
        BrowserInstance instance = await launcher.LaunchBrowserAsync(TestContext.Current.CancellationToken);
        InvalidOperationException inner = new("No answer.");

        BrowserLaunchException whileRunning = launcher.CreateConnectionException(inner);
        using (Process process = Process.GetProcessById(instance.ProcessId))
        {
            process.Kill();
            await process.WaitForExitAsync(TestContext.Current.CancellationToken);
        }

        Assert.True(SpinWait.SpinUntil(() => !launcher.IsRunning, TimeSpan.FromSeconds(30)));
        BrowserLaunchException afterExit = launcher.CreateConnectionException(inner);

        Assert.StartsWith($"Could not connect to the browser at {instance.ConnectionString}: No answer. The launched process is still running.", whileRunning.Message);
        Assert.Contains("listening on ws://127.0.0.1", Assert.Single(whileRunning.ProcessOutput));
        Assert.Null(whileRunning.ExitCode);
        Assert.Same(inner, whileRunning.InnerException);
        Assert.NotNull(afterExit.ExitCode);
        Assert.Contains($"The launched process has exited with code {afterExit.ExitCode}.", afterExit.Message);
    }

    [Fact]
    public async Task ConnectionExceptionLeavesSecretsOutOfTheAddress()
    {
        await using BrowserLauncher launcher = BrowserLauncher.Configure(BrowserKind.Firefox).ConnectToExisting(new Uri("wss://user:password@grid.example:4444/session/1?token=secret")).Build();
        await launcher.LaunchAsync(TestContext.Current.CancellationToken);

        BrowserLaunchException exception = launcher.CreateConnectionException(new InvalidOperationException("No answer."));

        Assert.Equal("Could not connect to the browser at wss://grid.example:4444/session/1: No answer.", exception.Message);
        Assert.Null(exception.ExitCode);
        Assert.Empty(exception.ProcessOutput);
    }
}
