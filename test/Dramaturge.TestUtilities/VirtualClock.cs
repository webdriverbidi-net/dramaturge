// <copyright file="VirtualClock.cs" company="WebDriverBiDi.NET Committers">
// Copyright (c) WebDriverBiDi.NET Committers. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Dramaturge.TestUtilities;

using Microsoft.Extensions.Time.Testing;

/// <summary>
/// A fake clock that moves only while the code under test waits on it. It sees the timers started on it and, through
/// a <see cref="FakeRemoteEnd"/> connected with it, the commands sent and answered, and moves to the next timer due
/// only when the last thing the code did was start a timer or send a command the remote end leaves unanswered, and
/// every other command it sent has been answered. How many polls fit in a timeout then does not depend on how fast
/// the machine runs them.
/// </summary>
public sealed class VirtualClock : TimeProvider
{
    private static readonly TimeSpan StallLimit = TimeSpan.FromSeconds(30);

    private readonly FakeTimeProvider time = new();
    private readonly object lockObject = new();
    private readonly HashSet<VirtualTimer> armedTimers = [];
    private readonly HashSet<long> outstandingCommands = [];
    private readonly HashSet<long> parkedCommands = [];
    private TaskCompletionSource<bool> changed = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private long sequence;
    private long lastWaitSequence;
    private VirtualTimer? lastWaitTimer;
    private string lastEvent = "nothing";

    /// <inheritdoc/>
    public override long TimestampFrequency => this.time.TimestampFrequency;

    /// <inheritdoc/>
    public override DateTimeOffset GetUtcNow() => this.time.GetUtcNow();

    /// <inheritdoc/>
    public override long GetTimestamp() => this.time.GetTimestamp();

    /// <inheritdoc/>
    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        VirtualTimer timer = new(this, callback, state);
        timer.Attach(this.time.CreateTimer(timer.Fire, null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan));
        timer.Change(dueTime, period);
        return timer;
    }

    /// <summary>
    /// Runs an operation to its end, moving the clock whenever the operation waits on it.
    /// </summary>
    /// <param name="operation">The operation.</param>
    /// <returns>The task object representing the asynchronous operation.</returns>
    /// <exception cref="TimeoutException">Thrown when the operation stops without waiting on the clock.</exception>
    public async Task DriveAsync(Task operation)
    {
        while (!operation.IsCompleted)
        {
            Task changedTask;
            lock (this.lockObject)
            {
                changedTask = this.changed.Task;
                if (this.NextAdvance() is TimeSpan advance)
                {
                    this.sequence++;
                    this.lastEvent = $"the clock moved {advance.TotalMilliseconds} ms";
                    this.time.Advance(advance);
                    continue;
                }
            }

            try
            {
                await Task.WhenAny(operation, changedTask).WaitAsync(StallLimit);
            }
            catch (TimeoutException)
            {
                throw new TimeoutException(this.DescribeStall());
            }
        }

        await operation;
    }

    /// <summary>
    /// Runs an operation to its end, moving the clock whenever the operation waits on it.
    /// </summary>
    /// <typeparam name="T">The operation's result type.</typeparam>
    /// <param name="operation">The operation.</param>
    /// <returns>The operation's result.</returns>
    /// <exception cref="TimeoutException">Thrown when the operation stops without waiting on the clock.</exception>
    public async Task<T> DriveAsync<T>(Task<T> operation)
    {
        await this.DriveAsync((Task)operation);
        return await operation;
    }

    /// <summary>
    /// Records a command sent, which the clock does not move past until it is answered or parked.
    /// </summary>
    /// <param name="commandId">The command's ID.</param>
    internal void CommandSent(long commandId)
    {
        lock (this.lockObject)
        {
            this.outstandingCommands.Add(commandId);
            this.Record($"command {commandId} was sent", isWait: false);
        }
    }

    /// <summary>
    /// Records a command's outcome reaching the code that sent it.
    /// </summary>
    /// <param name="commandId">The command's ID.</param>
    /// <param name="setOutcome">Sets the outcome, which may run the code awaiting it on until it next waits.</param>
    internal void CommandSettled(long commandId, Action setOutcome)
    {
        long before;
        lock (this.lockObject)
        {
            before = this.sequence;
        }

        setOutcome();
        lock (this.lockObject)
        {
            if (this.outstandingCommands.Remove(commandId))
            {
                this.parkedCommands.Remove(commandId);

                // The command stays outstanding until its outcome is set, so the clock does not move while the
                // code awaiting it is woken. When that code waited again within the setting, the wait is still
                // the last thing it did.
                this.Record($"command {commandId} settled", isWait: false, moves: this.lastWaitSequence <= before);
            }
        }
    }

    /// <summary>
    /// Records that the remote end leaves a command unanswered for now, so that the code that sent it waits.
    /// </summary>
    /// <param name="commandId">The command's ID.</param>
    internal void CommandParked(long commandId)
    {
        lock (this.lockObject)
        {
            this.parkedCommands.Add(commandId);
            this.Record($"command {commandId} was left unanswered", isWait: true);
            this.lastWaitTimer = null;
        }
    }

    /// <summary>
    /// Records that the remote end answers a command it had left unanswered.
    /// </summary>
    /// <param name="commandId">The command's ID.</param>
    internal void CommandUnparked(long commandId)
    {
        lock (this.lockObject)
        {
            this.parkedCommands.Remove(commandId);
            this.Record($"command {commandId} was answered after being held", isWait: false);
        }
    }

    /// <summary>
    /// Records an event delivered to the code under test.
    /// </summary>
    /// <param name="method">The event's method.</param>
    internal void EventDelivered(string method)
    {
        lock (this.lockObject)
        {
            this.Record($"event {method} was delivered", isWait: false);
        }
    }

    // A timer stopped does not move the code under test on, which goes on to wait, send or end; one firing does. The
    // fake timer is set under the lock that the clock is moved under, so that it is due when the clock says it is.
    private void TimerChanged(VirtualTimer timer, TimeSpan dueTime, bool fired, Action? apply = null)
    {
        lock (this.lockObject)
        {
            int fires = timer.Fires;
            apply?.Invoke();
            if (timer.Fires != fires)
            {
                // It fired as it was set, which recorded that.
                return;
            }

            DateTimeOffset? due = dueTime == Timeout.InfiniteTimeSpan ? null : this.time.GetUtcNow() + dueTime;
            timer.Due = due;
            if (due is null)
            {
                this.armedTimers.Remove(timer);
            }
            else
            {
                this.armedTimers.Add(timer);
            }

            if (fired)
            {
                this.Record("a timer fired", isWait: false);
            }
            else if (due is not null)
            {
                this.Record($"a timer started, due at {(due.Value - this.time.Start).TotalMilliseconds} ms", isWait: true);
                this.lastWaitTimer = timer;
            }
            else if (timer == this.lastWaitTimer && this.lastWaitSequence == this.sequence)
            {
                // The code stopped the timer it had just started, as one does when what it waited for had already
                // happened, so it did not wait.
                this.Record("a timer it had just started stopped", isWait: false);
            }
            else
            {
                this.Record(null, isWait: false);
            }
        }
    }

    // Called under the lock, with the change it records, so that the driver never sees one without the other. An
    // event without a description, or that does not move the code on, changes what the clock waits on, but not
    // what the code under test last did.
    private void Record(string? description, bool isWait, bool moves = true)
    {
        if (description is not null && moves)
        {
            this.sequence++;
            this.lastEvent = description;
        }

        if (isWait)
        {
            this.lastWaitSequence = this.sequence;
        }

        TaskCompletionSource<bool> signal = this.changed;
        this.changed = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        signal.TrySetResult(true);
    }

    // The code under test waits when the last thing it did, since the clock last moved, was to start a timer or send
    // a command the remote end will not answer, and every other command it sent has been answered.
    private TimeSpan? NextAdvance()
    {
        if (this.lastWaitSequence != this.sequence || this.armedTimers.Count == 0 || !this.outstandingCommands.IsSubsetOf(this.parkedCommands))
        {
            return null;
        }

        DateTimeOffset next = this.armedTimers.Min(timer => timer.Due!.Value);
        TimeSpan delta = next - this.time.GetUtcNow();
        return delta > TimeSpan.Zero ? delta : TimeSpan.Zero;
    }

    private string DescribeStall()
    {
        lock (this.lockObject)
        {
            return $"The operation neither ended nor waited on the clock for {StallLimit.TotalSeconds} seconds. The last thing it did: {this.lastEvent}. Commands unanswered: {this.outstandingCommands.Count - this.parkedCommands.Count}; left unanswered by the remote end: {this.parkedCommands.Count}; timers started: {this.armedTimers.Count}.";
        }
    }

    // A timer whose starts, stops and firings the clock records.
    private sealed class VirtualTimer(VirtualClock clock, TimerCallback callback, object? state) : ITimer
    {
        private ITimer? inner;
        private TimeSpan period = Timeout.InfiniteTimeSpan;

        public DateTimeOffset? Due { get; set; }

        public int Fires { get; private set; }

        public void Attach(ITimer timer)
        {
            this.inner = timer;
        }

        public bool Change(TimeSpan dueTime, TimeSpan period)
        {
            bool changed = false;
            this.period = period;
            clock.TimerChanged(this, dueTime, fired: false, () => changed = this.inner!.Change(dueTime, period));
            return changed;
        }

        // As a real timer's, the callback runs on the thread pool, not on the thread that moved the clock.
        public void Fire(object? ignored)
        {
            this.Fires++;
            clock.TimerChanged(this, this.period, fired: true);
            ThreadPool.UnsafeQueueUserWorkItem(_ => callback(state), null);
        }

        public void Dispose()
        {
            clock.TimerChanged(this, Timeout.InfiniteTimeSpan, fired: false, this.inner!.Dispose);
        }

        public ValueTask DisposeAsync()
        {
            this.Dispose();
            return default;
        }
    }
}
