// <copyright file="ProtocolLogAttribute.cs" company="WebDriverBiDi.NET Committers">
// Copyright (c) WebDriverBiDi.NET Committers. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

[assembly: Dramaturge.TestUtilities.ProtocolLog]

namespace Dramaturge.TestUtilities;

using System.Collections.Concurrent;
using System.Reflection;
using WebDriverBiDi;
using Xunit.v3;

/// <summary>
/// Writes the protocol messages of the browsers a test launched to the test's output as the test ends.
/// </summary>
[AttributeUsage(AttributeTargets.Assembly)]
internal sealed class ProtocolLogAttribute : BeforeAfterTestAttribute
{
    private const int MaximumMessageLength = 1000;

    // Written as the test ends, since messages can come when no test is there to write to.
    private static readonly ConcurrentDictionary<string, ConcurrentQueue<string>> Logs = new();

    /// <summary>
    /// Records a driver's messages for the current test.
    /// </summary>
    /// <param name="driver">The driver.</param>
    public static void Record(BiDiDriver driver)
    {
        if (TestContext.Current.Test is not { } test)
        {
            return;
        }

        ConcurrentQueue<string> log = Logs.GetOrAdd(test.UniqueID, _ => new());
        driver.TransportConfiguration.LogLevel = WebDriverBiDiLogLevel.Trace;
        driver.OnLogMessage.AddObserver(e => log.Enqueue(TestDiagnostics.Note(Shorten(e.Message))));
    }

    /// <inheritdoc/>
    public override void After(MethodInfo methodUnderTest, IXunitTest test)
    {
        if (Logs.TryRemove(test.UniqueID, out ConcurrentQueue<string>? log))
        {
            TestDiagnostics.Write([.. log]);
        }
    }

    private static string Shorten(string message) => message.Length <= MaximumMessageLength ? message : $"{message[..MaximumMessageLength]}... ({message.Length} characters)";
}
