// <copyright file="TestDiagnostics.cs" company="WebDriverBiDi.NET Committers">
// Copyright (c) WebDriverBiDi.NET Committers. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Dramaturge.TestUtilities;

using System.Globalization;

/// <summary>
/// Notes of what happened during a test and when, in the test's output, which the run shows if the test fails.
/// </summary>
internal static class TestDiagnostics
{
    /// <summary>
    /// Formats a note with the current time, in UTC as CI logs are.
    /// </summary>
    /// <param name="message">What happened.</param>
    /// <returns>The note.</returns>
    public static string Note(string message) => string.Create(CultureInfo.InvariantCulture, $"{DateTime.UtcNow:HH:mm:ss.fff} {message}");

    /// <summary>
    /// Writes notes to the current test's output.
    /// </summary>
    /// <param name="notes">The notes.</param>
    public static void Write(params IEnumerable<string> notes) => TestContext.Current.TestOutputHelper?.WriteLine(string.Join(Environment.NewLine, notes));
}
