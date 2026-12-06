// Copyright © NCode Group
// SPDX-License-Identifier: Apache-2.0

using Microsoft.Extensions.Primitives;

namespace NCode.LiveCollections;

/// <summary>
/// Follows a change token producer: each time the producer's token signals, it reads the producer's next token, calls a
/// consumer, and follows that token, also when the tokens signal from several threads at once.
/// </summary>
/// <remarks>
/// <para>
/// A token can signal while its callback is being registered, and the callback may then run at once, run later on the
/// thread that signalled, or never run, as when the token's source is disposed right after it is cancelled. The
/// callback and the registering thread claim the signal with one atomic exchange, so each token's signal advances the
/// subscription exactly once. A token that has already changed is not registered on.
/// </para>
/// <para>
/// Two threads can keep registrations out of order, so each registration carries the number of the step that made it
/// and only the newest is kept. An older one's signal has been claimed already, so it is dropped without being
/// disposed.
/// </para>
/// <para>
/// <see cref="Dispose"/> unregisters the newest registration without waiting for a callback that is running. A
/// consumer call that is running finishes, and no later signal calls the consumer or registers again.
/// </para>
/// <para>
/// An exception from the consumer is dropped and the subscription goes on. An exception from the producer while it
/// follows a signal is dropped and ends the subscription without calling the consumer. A producer that returns
/// <c>null</c> ends it.
/// </para>
/// </remarks>
// ADR-1039, ADR-1016, ADR-1022
internal class ChangeSubscription : IDisposable
{
    /// <summary>
    /// Gets the function that hands out the next change token to follow.
    /// </summary>
    private Func<IChangeToken?> Producer { get; }

    /// <summary>
    /// Gets the action that runs each time a followed token signals.
    /// </summary>
    private Action Consumer { get; }

    /// <summary>
    /// Gets the lock that guards the registration state of this subscription.
    /// </summary>
    private Lock SyncObj { get; } = new();

    /// <summary>
    /// Gets or sets a value indicating whether <see cref="Dispose"/> has run. It is set under <see cref="SyncObj"/>
    /// and also read without the lock as a fast path.
    /// </summary>
    private bool IsDisposed { get; set; }

    /// <summary>
    /// Gets or sets the number of the latest step that began registering on a token. Callers hold
    /// <see cref="SyncObj"/>.
    /// </summary>
    private long LastStep { get; set; }

    /// <summary>
    /// Gets or sets the number of the step that made <see cref="Registration"/>. Callers hold
    /// <see cref="SyncObj"/>.
    /// </summary>
    private long RegistrationStep { get; set; }

    /// <summary>
    /// Gets or sets the newest registration, or <c>null</c> until one is kept and after disposal. Callers hold
    /// <see cref="SyncObj"/>.
    /// </summary>
    private IDisposable? Registration { get; set; }

    /// <summary>
    /// Initializes a new instance of the <see cref="ChangeSubscription"/> class.
    /// </summary>
    /// <param name="producer">The function that hands out the next change token to follow.</param>
    /// <param name="consumer">The action that runs each time a followed token signals.</param>
    private ChangeSubscription(Func<IChangeToken?> producer, Action consumer)
    {
        Producer = producer;
        Consumer = consumer;
    }

    /// <summary>
    /// Reads the producer's first token and starts following it.
    /// </summary>
    /// <param name="producer">The function that hands out the next change token to follow.</param>
    /// <param name="consumer">The action that runs each time a followed token signals.</param>
    /// <returns>The subscription, which stops following the producer when it is disposed.</returns>
    public static ChangeSubscription Start(Func<IChangeToken?> producer, Action consumer)
    {
        var subscription = new ChangeSubscription(producer, consumer);

        var token = producer();
        subscription.Follow(token);

        return subscription;
    }

    /// <summary>
    /// Stops following the producer without waiting for a callback or a consumer call that is running.
    /// </summary>
    public void Dispose()
    {
        IDisposable? registration;

        lock (SyncObj)
        {
            if (IsDisposed) return;

            IsDisposed = true;
            registration = Registration;
            Registration = null;
        }

        if (registration is not null)
        {
            Release(registration);
        }
    }

    /// <summary>
    /// Unregisters a change callback.
    /// </summary>
    /// <param name="registration">The registration to release.</param>
    private static void Release(IDisposable registration)
    {
        if (registration is CancellationTokenRegistration cancellationRegistration)
        {
            // Unregister never waits for a callback that is running, so Dispose never blocks (ADR-1022)
            _ = cancellationRegistration.Unregister();
            return;
        }

        registration.Dispose();
    }

    /// <summary>
    /// Follows a token and every token after it, until the subscription ends or a token's callback takes over.
    /// </summary>
    /// <param name="token">The first token to follow, or <c>null</c> to end the subscription.</param>
    private void Follow(IChangeToken? token)
    {
        var current = token;

        while (current is not null)
        {
            // a token that has already changed is not registered on: its signal is handled here at once
            if (!current.HasChanged && !TryRegister(current)) return;

            current = Advance();
        }
    }

    /// <summary>
    /// Registers a callback on a token that has not changed.
    /// </summary>
    /// <param name="token">The token to register on.</param>
    /// <returns>
    /// <c>true</c> when the token changed while it was registered on and this call claimed its signal; otherwise,
    /// <c>false</c>, when the callback follows the token or the subscription is disposed.
    /// </returns>
    private bool TryRegister(IChangeToken token)
    {
        long step;

        lock (SyncObj)
        {
            if (IsDisposed) return false;

            LastStep++;
            step = LastStep;
        }

        var claimed = 0;
        var registration = token.RegisterChangeCallback(
            _ =>
            {
                // the registering thread may have claimed this signal already
                if (Interlocked.Exchange(ref claimed, 1) != 0) return;

                var next = Advance();
                Follow(next);
            },
            null
        );

        if (!TryKeep(registration, step))
        {
            Release(registration);
            return false;
        }

        // the token may have changed while its callback was registered, and that callback may never run
        return token.HasChanged && Interlocked.Exchange(ref claimed, 1) == 0;
    }

    /// <summary>
    /// Keeps a registration when it is the newest one and the subscription is not disposed.
    /// </summary>
    /// <param name="registration">The registration to keep.</param>
    /// <param name="step">The number of the step that made the registration.</param>
    /// <returns><c>false</c> when the subscription is disposed, and the caller releases the registration.</returns>
    private bool TryKeep(IDisposable registration, long step)
    {
        lock (SyncObj)
        {
            if (IsDisposed) return false;

            // an older step's registration had its signal claimed already, so it is dropped
            if (step > RegistrationStep)
            {
                Registration = registration;
                RegistrationStep = step;
            }

            return true;
        }
    }

    /// <summary>
    /// Reads the producer's next token and calls the consumer.
    /// </summary>
    /// <returns>
    /// The token to follow next, or <c>null</c> when the subscription is disposed or the producer returned
    /// <c>null</c> or threw.
    /// </returns>
    private IChangeToken? Advance()
    {
        if (IsDisposed) return null;

        // the next token is read before the consumer runs, so a signal during the consumer is not missed
        if (!TryGetNextToken(out var next)) return null;

        InvokeConsumer();
        return next;
    }

    /// <summary>
    /// Reads the producer's next token, dropping an exception that the producer throws.
    /// </summary>
    /// <param name="token">The next token, or <c>null</c> when the producer threw or returned <c>null</c>.</param>
    /// <returns><c>false</c> when the producer threw; otherwise, <c>true</c>.</returns>
    private bool TryGetNextToken(out IChangeToken? token)
    {
        try
        {
            token = Producer();
            return true;
        }
        catch (Exception)
        {
            // the producer can't hand out a token, such as after its source is disposed, so the subscription ends;
            // the exception never reaches the code that signalled (ADR-1016)
            token = null;
            return false;
        }
    }

    /// <summary>
    /// Calls the consumer, dropping an exception that it throws.
    /// </summary>
    private void InvokeConsumer()
    {
        try
        {
            Consumer();
        }
        catch (Exception)
        {
            // a consumer's exception stays with the consumer and never reaches the code that signalled (ADR-1016)
        }
    }
}
