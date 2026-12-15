// <copyright file="VirtualTimeTransport.cs" company="WebDriverBiDi.NET Committers">
// Copyright (c) WebDriverBiDi.NET Committers. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Dramaturge.TestUtilities;

using WebDriverBiDi;
using WebDriverBiDi.Protocol;

/// <summary>
/// A transport whose commands time out on a <see cref="VirtualClock"/>, and tell it when their outcome arrives.
/// </summary>
internal sealed class VirtualTimeTransport : Transport
{
    private readonly VirtualClock clock;

    /// <summary>
    /// Initializes a new instance of the <see cref="VirtualTimeTransport"/> class.
    /// </summary>
    /// <param name="connection">The connection to the remote end.</param>
    /// <param name="clock">The clock the commands time out on.</param>
    public VirtualTimeTransport(Connection connection, VirtualClock clock)
        : base(connection)
    {
        this.clock = clock;
    }

    /// <inheritdoc/>
    protected override Command CreateCommand(CommandParameters commandData)
    {
        return new VirtualTimeCommand(this.GetNextCommandId(), commandData, this.clock);
    }

    private sealed class VirtualTimeCommand(long commandId, CommandParameters commandData, VirtualClock clock) : Command(commandId, commandData, clock)
    {
        public override void SetResult(CommandResult result)
        {
            clock.CommandSettled(this.CommandId, () => base.SetResult(result));
        }

        public override void SetException(Exception exception)
        {
            clock.CommandSettled(this.CommandId, () => base.SetException(exception));
        }

        public override bool Cancel()
        {
            bool canceled = false;
            clock.CommandSettled(this.CommandId, () => canceled = base.Cancel());
            return canceled;
        }
    }
}
