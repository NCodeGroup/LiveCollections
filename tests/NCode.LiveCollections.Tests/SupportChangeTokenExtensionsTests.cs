// Copyright © NCode Group
// SPDX-License-Identifier: Apache-2.0

using Microsoft.Extensions.Primitives;
using NCode.LiveCollections.DataSources;

namespace NCode.LiveCollections.Tests;

public class SupportChangeTokenExtensionsTests
{
    private static readonly TimeSpan Deadline = TimeSpan.FromSeconds(5);

    #region Test Helpers

    /// <summary>
    /// A source that hands out the change token it was given on every call.
    /// </summary>
    private sealed class FixedTokenSource(IChangeToken token) : ISupportChangeToken
    {
        private IChangeToken Token { get; } = token;

        public IChangeToken GetChangeToken() => Token;
    }

    /// <summary>
    /// A registration that counts how many times it is disposed.
    /// </summary>
    private sealed class RecordingRegistration : IDisposable
    {
        /// <summary>
        /// Gets the number of times <see cref="Dispose"/> has run.
        /// </summary>
        public int DisposeCount { get; private set; }

        /// <summary>
        /// Records a disposal.
        /// </summary>
        public void Dispose() => DisposeCount++;
    }

    /// <summary>
    /// A token that reports no change on its first read of <see cref="HasChanged"/> and a change on every later read,
    /// and that never runs the callback it is given.
    /// </summary>
    private sealed class ChangesWhileRegisteringToken : IChangeToken
    {
        private int Reads { get; set; }

        /// <summary>
        /// Gets the registration that <see cref="RegisterChangeCallback"/> hands out.
        /// </summary>
        public RecordingRegistration Registration { get; } = new();

        /// <summary>
        /// Gets a value indicating whether the token has changed, which is <c>false</c> on the first read only.
        /// </summary>
        public bool HasChanged => Reads++ > 0;

        /// <summary>
        /// Gets a value indicating that the token calls back.
        /// </summary>
        public bool ActiveChangeCallbacks => true;

        /// <summary>
        /// Hands out the recorded registration without ever running the callback.
        /// </summary>
        /// <param name="callback">The callback, which is never run.</param>
        /// <param name="state">The state for the callback.</param>
        /// <returns>The recorded registration.</returns>
        public IDisposable RegisterChangeCallback(Action<object?> callback, object? state) => Registration;
    }

    /// <summary>
    /// A token that never changes and hands out a registration that counts its disposals.
    /// </summary>
    private sealed class NeverChangesToken : IChangeToken
    {
        /// <summary>
        /// Gets the registration that <see cref="RegisterChangeCallback"/> hands out.
        /// </summary>
        public RecordingRegistration Registration { get; } = new();

        /// <summary>
        /// Gets a value indicating that the token has not changed.
        /// </summary>
        public bool HasChanged => false;

        /// <summary>
        /// Gets a value indicating that the token calls back.
        /// </summary>
        public bool ActiveChangeCallbacks => true;

        /// <summary>
        /// Hands out the recorded registration without ever running the callback.
        /// </summary>
        /// <param name="callback">The callback, which is never run.</param>
        /// <param name="state">The state for the callback.</param>
        /// <returns>The recorded registration.</returns>
        public IDisposable RegisterChangeCallback(Action<object?> callback, object? state) => Registration;
    }

    #endregion

    #region WaitForChangeAsync Tests

    [Fact]
    public async Task WaitForChangeAsync_WhenTheSourceSignals_Completes()
    {
        using var source = new MutableCollectionDataSource<int>();
        using var timeout = new CancellationTokenSource(Deadline);
        var wait = source.WaitForChangeAsync(timeout.Token).AsTask();

        source.Add(1);

        await wait;
        Assert.True(wait.IsCompletedSuccessfully);
    }

    [Fact]
    public async Task WaitForChangeAsync_WhenTheTokenHasAlreadyChanged_CompletesAtOnce()
    {
        using var tokenSource = new CancellationTokenSource();
        await tokenSource.CancelAsync();
        var token = new CancellationChangeToken(tokenSource.Token);
        var source = new FixedTokenSource(token);

        var wait = source.WaitForChangeAsync().AsTask();

        Assert.True(wait.IsCompletedSuccessfully);
    }

    [Fact]
    public async Task WaitForChangeAsync_WhenTheTokenChangesWhileRegistering_Completes()
    {
        var token = new ChangesWhileRegisteringToken();
        var source = new FixedTokenSource(token);
        using var timeout = new CancellationTokenSource(Deadline);

        var wait = source.WaitForChangeAsync(timeout.Token).AsTask();

        await wait;
        Assert.True(wait.IsCompletedSuccessfully);
    }

    [Fact]
    public async Task WaitForChangeAsync_WhenCancelled_ThrowsOperationCanceledException()
    {
        using var source = new StaticCollectionDataSource<int>([1]);
        using var cancellation = new CancellationTokenSource();
        var wait = source.WaitForChangeAsync(cancellation.Token).AsTask();
        Assert.False(wait.IsCompleted);

        await cancellation.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => wait);
    }

    [Fact]
    public async Task WaitForChangeAsync_WhenAlreadyCancelledAndTheTokenHasChanged_ThrowsOperationCanceledException()
    {
        using var tokenSource = new CancellationTokenSource();
        await tokenSource.CancelAsync();
        var token = new CancellationChangeToken(tokenSource.Token);
        var source = new FixedTokenSource(token);
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();

        var wait = source.WaitForChangeAsync(cancellation.Token).AsTask();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => wait);
    }

    [Fact]
    public async Task WaitForChangeAsync_WhenCancelled_ReleasesItsRegistration()
    {
        var token = new NeverChangesToken();
        var source = new FixedTokenSource(token);
        using var cancellation = new CancellationTokenSource();
        var wait = source.WaitForChangeAsync(cancellation.Token).AsTask();
        Assert.Equal(0, token.Registration.DisposeCount);

        await cancellation.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => wait);
        Assert.Equal(1, token.Registration.DisposeCount);
    }

    [Fact]
    public async Task WaitForChangeAsync_WhenTheSourceIsDisposedWhileWaiting_Completes()
    {
        var source = new MutableCollectionDataSource<int>();
        using var timeout = new CancellationTokenSource(Deadline);
        var wait = source.WaitForChangeAsync(timeout.Token).AsTask();

        source.Dispose();

        await wait;
        Assert.True(wait.IsCompletedSuccessfully);
    }

    [Fact]
    public void WaitForChangeAsync_WhenTheSourceIsDisposed_ThrowsObjectDisposedException()
    {
        var source = new MutableCollectionDataSource<int>();
        source.Dispose();

        Assert.Throws<ObjectDisposedException>(() =>
        {
            _ = source.WaitForChangeAsync().AsTask();
        });
    }

    [Fact]
    public async Task WaitForChangeAsync_WhenTheSourceSignals_ContinuesOffTheSignallingThread()
    {
        using var source = new MutableCollectionDataSource<int>();
        using var timeout = new CancellationTokenSource(Deadline);
        using var continuationRecorded = new ManualResetEventSlim();
        var token = timeout.Token;
        var continuationThreadId = 0;

        async Task WaitAndRecordThreadIdAsync(CancellationToken cancellationToken)
        {
            await source.WaitForChangeAsync(cancellationToken);
            continuationThreadId = Environment.CurrentManagedThreadId;
            continuationRecorded.Set();
        }

        var continuation = WaitAndRecordThreadIdAsync(token);
        var signallingThreadId = 0;
        var recordedWhileSignalling = false;
        var thread = new Thread(() =>
        {
            signallingThreadId = Environment.CurrentManagedThreadId;
            source.Add(1);
            // the signalling thread stays alive until the continuation records its thread, so no new thread can
            // reuse its managed thread id in the meantime
            recordedWhileSignalling = continuationRecorded.Wait(Deadline);
        });

        thread.Start();
        var joined = thread.Join(Deadline);
        await continuation;

        Assert.True(joined);
        Assert.True(recordedWhileSignalling);
        Assert.NotEqual(signallingThreadId, continuationThreadId);
    }

    [Fact]
    public async Task WaitForChangeAsync_WhenCalledOnAProviderThatRebuilds_Completes()
    {
        using var source = new MutableCollectionDataSource<int>();
        using var provider = new CollectionProvider<int, List<int>>(items => items.ToList(), source);
        using var timeout = new CancellationTokenSource(Deadline);
        var wait = provider.WaitForChangeAsync(timeout.Token).AsTask();
        Assert.False(wait.IsCompleted);

        source.Add(1);

        await wait;
        Assert.True(wait.IsCompletedSuccessfully);
    }

    [Fact]
    public async Task WaitForChangeAsync_WhenCalledOnAProviderThatIsDisposedWhileWaiting_Completes()
    {
        using var source = new MutableCollectionDataSource<int>();
        var provider = new CollectionProvider<int, List<int>>(items => items.ToList(), source);
        using var timeout = new CancellationTokenSource(Deadline);
        var wait = provider.WaitForChangeAsync(timeout.Token).AsTask();
        Assert.False(wait.IsCompleted);

        provider.Dispose();

        await wait;
        Assert.True(wait.IsCompletedSuccessfully);
    }

    [Fact]
    public void WaitForChangeAsync_WhenSourceIsNull_ThrowsArgumentNullException()
    {
        ISupportChangeToken source = null!;

        var exception = Assert.Throws<ArgumentNullException>(() =>
        {
            _ = source.WaitForChangeAsync().AsTask();
        });

        Assert.Equal("source", exception.ParamName);
    }

    #endregion
}
