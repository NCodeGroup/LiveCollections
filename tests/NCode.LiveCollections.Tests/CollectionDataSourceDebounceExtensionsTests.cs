// Copyright © NCode Group
// SPDX-License-Identifier: Apache-2.0

using Microsoft.Extensions.Primitives;
using Microsoft.Extensions.Time.Testing;
using NCode.LiveCollections.DataSources;

namespace NCode.LiveCollections.Tests;

public class CollectionDataSourceDebounceExtensionsTests
{
    private static TimeSpan QuietPeriod { get; } = TimeSpan.FromMilliseconds(200);

    private static RecordingTimeProvider CreateTimeProvider()
    {
        var start = new DateTimeOffset(2025, 1, 1, 0, 0, 0, TimeSpan.Zero);
        return new RecordingTimeProvider(start);
    }

    #region Debounce Tests

    [Fact]
    public void Debounce_WhenCreated_NeitherReadsNorSubscribes()
    {
        var time = CreateTimeProvider();
        using var inner = new MutableCollectionDataSource<int>([1, 2]);
        var source = new ControlledDataSource(inner);
        using var debounced = source.Debounce(QuietPeriod, time, owns: false);

        Assert.Equal(0, source.Reads);
        Assert.Equal(0, source.TokenRequests);
        Assert.Empty(time.Timers);
    }

    [Fact]
    public void Debounce_WhenABurstEnds_SignalsOnceAfterTheQuietPeriod()
    {
        var time = CreateTimeProvider();
        using var source = new MutableCollectionDataSource<int>([1, 2]);
        using var debounced = source.Debounce(QuietPeriod, time, owns: false);
        var signals = 0;
        using var registration = ChangeToken.OnChange(debounced.GetChangeToken, () => signals++);

        for (var item = 3; item < 8; item++)
        {
            source.Add(item);
        }

        time.Advance(QuietPeriod);

        Assert.Equal(1, signals);
    }

    [Fact]
    public void Debounce_BeforeTheQuietPeriodEnds_DoesNotSignal()
    {
        var time = CreateTimeProvider();
        using var source = new MutableCollectionDataSource<int>([1, 2]);
        using var debounced = source.Debounce(QuietPeriod, time, owns: false);
        var signals = 0;
        using var registration = ChangeToken.OnChange(debounced.GetChangeToken, () => signals++);
        var almost = TimeSpan.FromMilliseconds(199);

        source.Add(3);
        time.Advance(almost);

        Assert.Equal(0, signals);
    }

    [Fact]
    public void Debounce_WhenTheSourceSignalsDuringTheQuietPeriod_RestartsIt()
    {
        var time = CreateTimeProvider();
        using var source = new MutableCollectionDataSource<int>([1, 2]);
        using var debounced = source.Debounce(QuietPeriod, time, owns: false);
        var signals = 0;
        using var registration = ChangeToken.OnChange(debounced.GetChangeToken, () => signals++);
        var step = TimeSpan.FromMilliseconds(150);

        source.Add(3);
        time.Advance(step);
        source.Add(4);
        time.Advance(step);

        Assert.Equal(0, signals);
    }

    [Fact]
    public void Debounce_WhenTheRestartedQuietPeriodEnds_SignalsOnce()
    {
        var time = CreateTimeProvider();
        using var source = new MutableCollectionDataSource<int>([1, 2]);
        using var debounced = source.Debounce(QuietPeriod, time, owns: false);
        var signals = 0;
        using var registration = ChangeToken.OnChange(debounced.GetChangeToken, () => signals++);
        var step = TimeSpan.FromMilliseconds(150);
        var rest = TimeSpan.FromMilliseconds(50);

        source.Add(3);
        time.Advance(step);
        source.Add(4);
        time.Advance(step);
        time.Advance(rest);

        Assert.Equal(1, signals);
    }

    [Fact]
    public void Debounce_WhenOnlyTheTokenWasRead_SignalsWithoutReadingTheSource()
    {
        var time = CreateTimeProvider();
        using var inner = new MutableCollectionDataSource<int>([1, 2]);
        var source = new ControlledDataSource(inner);
        using var debounced = source.Debounce(QuietPeriod, time, owns: false);
        var signals = 0;
        using var registration = ChangeToken.OnChange(debounced.GetChangeToken, () => signals++);

        inner.Add(3);
        time.Advance(QuietPeriod);

        Assert.Equal(1, signals);
        Assert.Equal(0, source.Reads);
    }

    [Fact]
    public void Debounce_WhenTheSourceIsAProvider_FollowsTheProvider()
    {
        var time = CreateTimeProvider();
        using var source = new MutableCollectionDataSource<int>([1, 2]);
        using var provider = new CollectionProvider<int, List<int>>(
            items => items.ToList(),
            source,
            owns: false);
        using var debounced = provider.Debounce(QuietPeriod, time, owns: false);
        Assert.Equal([1, 2], debounced.Collection);
        var token = debounced.GetChangeToken();

        source.Add(3);
        time.Advance(QuietPeriod);

        Assert.True(token.HasChanged);
        Assert.Equal([1, 2, 3], debounced.Collection);
    }

    [Fact]
    public void Debounce_WhenTheQuietPeriodEnds_HandsOutTheSourcesLatestSnapshot()
    {
        var time = CreateTimeProvider();
        using var source = new MutableCollectionDataSource<int>([1, 2]);
        using var debounced = source.Debounce(QuietPeriod, time, owns: false);
        Assert.Equal([1, 2], debounced.Collection);

        source.Add(3);
        time.Advance(QuietPeriod);

        var expected = source.Collection;
        var actual = debounced.Collection;
        Assert.Same(expected, actual);
        Assert.Equal([1, 2, 3], actual);
    }

    [Fact]
    public void Debounce_WhenTheSourceThrowsAtTheEndOfTheQuietPeriod_SignalsNothing()
    {
        var time = CreateTimeProvider();
        using var inner = new MutableCollectionDataSource<int>([1, 2]);
        var source = new ControlledDataSource(inner);
        using var debounced = source.Debounce(QuietPeriod, time, owns: false);
        _ = debounced.Collection;
        var token = debounced.GetChangeToken();

        source.ThrowOnRead = true;
        inner.Add(3);
        var exception = Record.Exception(() => time.Advance(QuietPeriod));

        Assert.Null(exception);
        Assert.False(token.HasChanged);
    }

    [Fact]
    public void Debounce_WhenTheSourceThrowsAtTheEndOfTheQuietPeriod_KeepsTheSnapshot()
    {
        var time = CreateTimeProvider();
        using var inner = new MutableCollectionDataSource<int>([1, 2]);
        var source = new ControlledDataSource(inner);
        using var debounced = source.Debounce(QuietPeriod, time, owns: false);
        var snapshot = debounced.Collection;

        source.ThrowOnRead = true;
        inner.Add(3);
        time.Advance(QuietPeriod);

        Assert.Same(snapshot, debounced.Collection);
    }

    [Fact]
    public void Debounce_WhenAReadThrewAndTheNextQuietPeriodReadsCleanly_Signals()
    {
        var time = CreateTimeProvider();
        using var inner = new MutableCollectionDataSource<int>([1, 2]);
        var source = new ControlledDataSource(inner);
        using var debounced = source.Debounce(QuietPeriod, time, owns: false);
        _ = debounced.Collection;
        var signals = 0;
        using var registration = ChangeToken.OnChange(debounced.GetChangeToken, () => signals++);
        source.ThrowOnRead = true;
        inner.Add(3);
        time.Advance(QuietPeriod);

        source.ThrowOnRead = false;
        inner.Add(4);
        time.Advance(QuietPeriod);

        Assert.Equal(1, signals);
    }

    [Fact]
    public void Debounce_WhenTheQuietPeriodReadDisposesIt_SignalsOnlyTheDisposal()
    {
        var time = CreateTimeProvider();
        using var inner = new MutableCollectionDataSource<int>([1, 2]);
        var source = new ControlledDataSource(inner);
        using var debounced = source.Debounce(QuietPeriod, time, owns: false);
        _ = debounced.Collection;
        var token = debounced.GetChangeToken();
        var signals = 0;
        using var registration = token.RegisterChangeCallback(_ => signals++, null);

        source.OnRead = () => debounced.Dispose();
        inner.Add(3);
        time.Advance(QuietPeriod);

        Assert.Equal(1, signals);
        Assert.Throws<ObjectDisposedException>(() => debounced.Collection);
    }

    [Fact]
    public void Debounce_WhenAConsumersCallbackThrows_DoesNotThrowFromTheTimer()
    {
        var time = CreateTimeProvider();
        using var source = new MutableCollectionDataSource<int>([1, 2]);
        using var debounced = source.Debounce(QuietPeriod, time, owns: false);
        var token = debounced.GetChangeToken();
        var callbacks = 0;
        using var registration = token.RegisterChangeCallback(
            _ =>
            {
                callbacks++;
                throw new InvalidOperationException("The consumer failed.");
            },
            null);

        source.Add(3);
        var exception = Record.Exception(() => time.Advance(QuietPeriod));

        Assert.Null(exception);
        Assert.Equal(1, callbacks);
    }

    [Theory]
    [InlineData(-1.0)]
    [InlineData(0.0)]
    [InlineData(0.999)]
    [InlineData(4_294_967_295.0)]
    public void Debounce_WhenQuietPeriodIsOutOfRange_ThrowsArgumentOutOfRangeException(double milliseconds)
    {
        var time = CreateTimeProvider();
        using var source = new MutableCollectionDataSource<int>([1, 2]);
        var quietPeriod = TimeSpan.FromMilliseconds(milliseconds);

        var exception = Assert.Throws<ArgumentOutOfRangeException>(() => source.Debounce(quietPeriod, time));

        Assert.Equal("quietPeriod", exception.ParamName);
    }

    [Theory]
    [InlineData(-1.0)]
    [InlineData(0.0)]
    [InlineData(0.999)]
    [InlineData(4_294_967_295.0)]
    public void Debounce_WithOwnsWhenQuietPeriodIsOutOfRange_ThrowsArgumentOutOfRangeException(double milliseconds)
    {
        var time = CreateTimeProvider();
        using var source = new MutableCollectionDataSource<int>([1, 2]);
        var quietPeriod = TimeSpan.FromMilliseconds(milliseconds);

        var exception = Assert.Throws<ArgumentOutOfRangeException>(() => source.Debounce(quietPeriod, time, owns: true));

        Assert.Equal("quietPeriod", exception.ParamName);
    }

    [Fact]
    public void Debounce_WhenQuietPeriodIsOneMillisecond_DoesNotThrow()
    {
        var time = CreateTimeProvider();
        using var source = new MutableCollectionDataSource<int>([1, 2]);
        var quietPeriod = TimeSpan.FromMilliseconds(1);

        var exception = Record.Exception(() =>
        {
            using var debounced = source.Debounce(quietPeriod, time, owns: false);
        });

        Assert.Null(exception);
    }

    [Fact]
    public void Debounce_WhenQuietPeriodIsTheLongestATimerAccepts_DoesNotThrow()
    {
        var time = CreateTimeProvider();
        using var source = new MutableCollectionDataSource<int>([1, 2]);
        var quietPeriod = TimeSpan.FromMilliseconds(4_294_967_294L);

        var exception = Record.Exception(() =>
        {
            using var debounced = source.Debounce(quietPeriod, time, owns: false);
        });

        Assert.Null(exception);
    }

    [Fact]
    public void Debounce_WhenSourceIsNull_ThrowsArgumentNullException()
    {
        var time = CreateTimeProvider();
        ICollectionDataSource<int> source = null!;

        var exception = Assert.Throws<ArgumentNullException>(() => source.Debounce(QuietPeriod, time));

        Assert.Equal("source", exception.ParamName);
    }

    [Fact]
    public void Debounce_WithOwnsWhenSourceIsNull_ThrowsArgumentNullException()
    {
        var time = CreateTimeProvider();
        ICollectionDataSource<int> source = null!;

        var exception = Assert.Throws<ArgumentNullException>(() => source.Debounce(QuietPeriod, time, owns: true));

        Assert.Equal("source", exception.ParamName);
    }

    [Fact]
    public void Debounce_WhenTimeProviderIsNull_ThrowsArgumentNullException()
    {
        using var source = new MutableCollectionDataSource<int>([1, 2]);

        var exception = Assert.Throws<ArgumentNullException>(() => source.Debounce(QuietPeriod, null!));

        Assert.Equal("timeProvider", exception.ParamName);
    }

    [Fact]
    public void Debounce_WithOwnsWhenTimeProviderIsNull_ThrowsArgumentNullException()
    {
        using var source = new MutableCollectionDataSource<int>([1, 2]);

        var exception = Assert.Throws<ArgumentNullException>(() => source.Debounce(QuietPeriod, null!, owns: true));

        Assert.Equal("timeProvider", exception.ParamName);
    }

    [Fact]
    public void Debounce_WhenABurstEnds_ReadsTheSourceOnce()
    {
        var time = CreateTimeProvider();
        using var inner = new MutableCollectionDataSource<int>([1, 2]);
        var source = new ControlledDataSource(inner);
        using var debounced = source.Debounce(QuietPeriod, time, owns: false);
        _ = debounced.Collection;
        Assert.Equal(1, source.Reads);

        for (var item = 3; item < 8; item++)
        {
            inner.Add(item);
        }

        time.Advance(QuietPeriod);

        Assert.Equal(2, source.Reads);
    }

    [Fact]
    public void Debounce_WhenASecondBurstEnds_SignalsAgain()
    {
        var time = CreateTimeProvider();
        using var source = new MutableCollectionDataSource<int>([1, 2]);
        using var debounced = source.Debounce(QuietPeriod, time, owns: false);
        _ = debounced.Collection;
        var signals = 0;
        using var registration = ChangeToken.OnChange(debounced.GetChangeToken, () => signals++);

        for (var item = 3; item < 6; item++)
        {
            source.Add(item);
        }

        time.Advance(QuietPeriod);

        for (var item = 6; item < 9; item++)
        {
            source.Add(item);
        }

        time.Advance(QuietPeriod);

        Assert.Equal(2, signals);
        Assert.Equal([1, 2, 3, 4, 5, 6, 7, 8], debounced.Collection);
    }

    [Fact]
    public void Debounce_WhenAStaleTimerCallbackRunsAfterARestart_DoesNotSignalEarly()
    {
        var time = CreateTimeProvider();
        using var source = new MutableCollectionDataSource<int>([1, 2]);
        using var debounced = source.Debounce(QuietPeriod, time, owns: false);
        var signals = 0;
        using var registration = ChangeToken.OnChange(debounced.GetChangeToken, () => signals++);
        var callback = time.Callback;
        var state = time.CallbackState;
        Assert.NotNull(callback);
        var step = TimeSpan.FromMilliseconds(150);

        source.Add(3);
        time.Advance(step);
        source.Add(4);
        callback(state);

        Assert.Equal(0, signals);
    }

    [Fact]
    public void Debounce_WhenAStaleTimerCallbackRanAfterARestart_SignalsOnceAtTheEnd()
    {
        var time = CreateTimeProvider();
        using var source = new MutableCollectionDataSource<int>([1, 2]);
        using var debounced = source.Debounce(QuietPeriod, time, owns: false);
        var signals = 0;
        using var registration = ChangeToken.OnChange(debounced.GetChangeToken, () => signals++);
        var callback = time.Callback;
        var state = time.CallbackState;
        Assert.NotNull(callback);
        var step = TimeSpan.FromMilliseconds(150);
        source.Add(3);
        time.Advance(step);
        source.Add(4);
        callback(state);

        time.Advance(QuietPeriod);

        Assert.Equal(1, signals);
    }

    [Fact]
    public void Debounce_WhenTheTimerFiresEarly_ReArmsAndSignalsOnceAtTheEnd()
    {
        var time = CreateTimeProvider();
        using var source = new MutableCollectionDataSource<int>([1, 2]);
        using var debounced = source.Debounce(QuietPeriod, time, owns: false);
        var signals = 0;
        using var registration = ChangeToken.OnChange(debounced.GetChangeToken, () => signals++);
        var callback = time.Callback;
        var state = time.CallbackState;
        Assert.NotNull(callback);
        var step = TimeSpan.FromMilliseconds(150);
        var rest = TimeSpan.FromMilliseconds(50);

        source.Add(3);
        time.Advance(step);
        callback(state);

        Assert.Equal(0, signals);

        time.Advance(rest);

        Assert.Equal(1, signals);
    }

    #endregion

    #region Collection Property Tests

    [Fact]
    public void Collection_DuringABurst_ReturnsTheSnapshotFromBeforeIt()
    {
        var time = CreateTimeProvider();
        using var source = new MutableCollectionDataSource<int>([1, 2]);
        using var debounced = source.Debounce(QuietPeriod, time, owns: false);
        Assert.Equal([1, 2], debounced.Collection);

        source.Add(3);

        Assert.Equal([1, 2], debounced.Collection);
    }

    [Fact]
    public void Collection_WhenReadTwice_ReadsTheSourceOnce()
    {
        var time = CreateTimeProvider();
        using var inner = new MutableCollectionDataSource<int>([1, 2]);
        var source = new ControlledDataSource(inner);
        using var debounced = source.Debounce(QuietPeriod, time, owns: false);

        _ = debounced.Collection;
        _ = debounced.Collection;

        Assert.Equal(1, source.Reads);
    }

    [Fact]
    public void Collection_WhenTheFirstReadOfTheSourceThrows_ThrowsToTheReader()
    {
        var time = CreateTimeProvider();
        using var inner = new MutableCollectionDataSource<int>([1, 2]);
        var source = new ControlledDataSource(inner) { ThrowOnRead = true };
        using var debounced = source.Debounce(QuietPeriod, time, owns: false);

        var exception = Assert.Throws<InvalidOperationException>(() => debounced.Collection);

        Assert.Equal("The source failed.", exception.Message);
    }

    [Fact]
    public void Collection_AfterTheFirstReadThrew_ReadsTheSourceAgain()
    {
        var time = CreateTimeProvider();
        using var inner = new MutableCollectionDataSource<int>([1, 2]);
        var source = new ControlledDataSource(inner) { ThrowOnRead = true };
        using var debounced = source.Debounce(QuietPeriod, time, owns: false);
        Assert.Throws<InvalidOperationException>(() => debounced.Collection);

        source.ThrowOnRead = false;

        Assert.Equal([1, 2], debounced.Collection);
        Assert.Equal(2, source.Reads);
    }

    [Fact]
    public void Collection_WhenDisposed_ThrowsObjectDisposedException()
    {
        var time = CreateTimeProvider();
        using var source = new MutableCollectionDataSource<int>([1, 2]);
        var debounced = source.Debounce(QuietPeriod, time, owns: false);
        _ = debounced.Collection;

        debounced.Dispose();

        Assert.Throws<ObjectDisposedException>(() => debounced.Collection);
    }

    [Fact]
    public void Collection_WhenTheFirstReadDisposesIt_ThrowsObjectDisposedException()
    {
        var time = CreateTimeProvider();
        using var inner = new MutableCollectionDataSource<int>([1, 2]);
        var source = new ControlledDataSource(inner);
        using var debounced = source.Debounce(QuietPeriod, time, owns: false);
        source.OnRead = () => debounced.Dispose();

        Assert.Throws<ObjectDisposedException>(() => debounced.Collection);
    }

    [Fact]
    public void Collection_AfterTheFirstReadDisposedIt_ThrowsObjectDisposedException()
    {
        var time = CreateTimeProvider();
        using var inner = new MutableCollectionDataSource<int>([1, 2]);
        var source = new ControlledDataSource(inner);
        using var debounced = source.Debounce(QuietPeriod, time, owns: false);
        source.OnRead = () => debounced.Dispose();
        Assert.Throws<ObjectDisposedException>(() => debounced.Collection);

        source.OnRead = null;

        Assert.Throws<ObjectDisposedException>(() => debounced.Collection);
    }

    #endregion

    #region GetChangeToken Tests

    [Fact]
    public void GetChangeToken_WhenDisposed_ThrowsObjectDisposedException()
    {
        var time = CreateTimeProvider();
        using var source = new MutableCollectionDataSource<int>([1, 2]);
        var debounced = source.Debounce(QuietPeriod, time, owns: false);
        _ = debounced.GetChangeToken();

        debounced.Dispose();

        Assert.Throws<ObjectDisposedException>(() => debounced.GetChangeToken());
    }

    #endregion

    #region Dispose Tests

    [Fact]
    public void Dispose_WhenASignalIsPending_SignalsOnlyTheDisposal()
    {
        var time = CreateTimeProvider();
        using var inner = new MutableCollectionDataSource<int>([1, 2]);
        var source = new ControlledDataSource(inner);
        var debounced = source.Debounce(QuietPeriod, time, owns: false);
        _ = debounced.Collection;
        var token = debounced.GetChangeToken();
        var signals = 0;
        using var registration = token.RegisterChangeCallback(_ => signals++, null);
        inner.Add(3);

        debounced.Dispose();
        time.Advance(QuietPeriod);

        Assert.Equal(1, signals);
        Assert.Equal(1, source.Reads);
    }

    [Fact]
    public void Dispose_WhenSubscribed_DisposesTheTimer()
    {
        var time = CreateTimeProvider();
        using var source = new MutableCollectionDataSource<int>([1, 2]);
        var debounced = source.Debounce(QuietPeriod, time, owns: false);
        _ = debounced.GetChangeToken();
        var timer = Assert.Single(time.Timers);

        debounced.Dispose();

        Assert.Equal(1, timer.DisposeCount);
    }

    [Fact]
    public void Dispose_WhenTheSourceSignalsAfterwards_EndsTheSubscription()
    {
        var time = CreateTimeProvider();
        using var inner = new MutableCollectionDataSource<int>([1, 2]);
        var source = new ControlledDataSource(inner);
        var debounced = source.Debounce(QuietPeriod, time, owns: false);
        _ = debounced.Collection;
        var requestsBeforeControl = source.TokenRequests;

        inner.Add(3);

        Assert.Equal(requestsBeforeControl + 1, source.TokenRequests);

        var requestsBeforeDispose = source.TokenRequests;

        debounced.Dispose();
        inner.Add(4);

        Assert.Equal(requestsBeforeDispose, source.TokenRequests);
    }

    [Fact]
    public void Dispose_WhenOwnsIsOmitted_DisposesTheSource()
    {
        var time = CreateTimeProvider();
        var source = new RecordingDataSource();
        var debounced = source.Debounce(QuietPeriod, time);

        debounced.Dispose();

        Assert.Equal(1, source.DisposeCount);
    }

    [Fact]
    public void Dispose_WhenItOwnsTheSource_SignalsAfterDisposingIt()
    {
        var time = CreateTimeProvider();
        var source = new RecordingDataSource();
        var debounced = source.Debounce(QuietPeriod, time);
        var disposalsSeen = -1;
        using var registration = debounced.GetChangeToken().RegisterChangeCallback(
            _ => disposalsSeen = source.DisposeCount,
            null
        );

        debounced.Dispose();

        Assert.Equal(1, disposalsSeen);
    }

    [Fact]
    public void Dispose_WhenOwnsIsTrue_DisposesTheSource()
    {
        var time = CreateTimeProvider();
        var source = new RecordingDataSource();
        var debounced = source.Debounce(QuietPeriod, time, owns: true);

        debounced.Dispose();

        Assert.Equal(1, source.DisposeCount);
    }

    [Fact]
    public void Dispose_WhenOwnsIsFalse_LeavesTheSource()
    {
        var time = CreateTimeProvider();
        var source = new RecordingDataSource();
        var debounced = source.Debounce(QuietPeriod, time, owns: false);

        debounced.Dispose();

        Assert.Equal(0, source.DisposeCount);
        Assert.Equal(0, source.DisposeAsyncCount);
    }

    [Fact]
    public void Dispose_WhenCalledTwice_DisposesTheSourceOnce()
    {
        var time = CreateTimeProvider();
        var source = new RecordingDataSource();
        var debounced = source.Debounce(QuietPeriod, time);

        debounced.Dispose();
        debounced.Dispose();

        Assert.Equal(1, source.DisposeCount);
    }

    [Fact]
    public void Dispose_WhenTheOwnedSourceIsAsyncOnly_ThrowsInvalidOperationException()
    {
        var time = CreateTimeProvider();
        var source = new AsyncOnlyDataSource();
        var debounced = source.Debounce(QuietPeriod, time);

        Assert.Throws<InvalidOperationException>(() => debounced.Dispose());
    }

    [Fact]
    public void Dispose_WhenTheOwnedSourceThrows_StillDisposesTheTimer()
    {
        var time = CreateTimeProvider();
        var source = new AsyncOnlyDataSource();
        var debounced = source.Debounce(QuietPeriod, time);
        _ = debounced.GetChangeToken();
        var timer = Assert.Single(time.Timers);

        Assert.Throws<InvalidOperationException>(() => debounced.Dispose());

        Assert.Equal(1, timer.DisposeCount);
    }

    #endregion

    #region DisposeAsync Tests

    [Fact]
    public async Task DisposeAsync_WhenASignalIsPending_SignalsOnlyTheDisposal()
    {
        var time = CreateTimeProvider();
        using var inner = new MutableCollectionDataSource<int>([1, 2]);
        var source = new ControlledDataSource(inner);
        var debounced = source.Debounce(QuietPeriod, time, owns: false);
        _ = debounced.Collection;
        var token = debounced.GetChangeToken();
        var signals = 0;
        using var registration = token.RegisterChangeCallback(_ => signals++, null);
        inner.Add(3);

        await debounced.DisposeAsync();
        time.Advance(QuietPeriod);

        Assert.Equal(1, signals);
        Assert.Equal(1, source.Reads);
    }

    [Fact]
    public async Task DisposeAsync_WhenSubscribed_DisposesTheTimerAsynchronously()
    {
        var time = CreateTimeProvider();
        using var source = new MutableCollectionDataSource<int>([1, 2]);
        var debounced = source.Debounce(QuietPeriod, time, owns: false);
        _ = debounced.GetChangeToken();
        var timer = Assert.Single(time.Timers);

        await debounced.DisposeAsync();

        Assert.Equal(1, timer.DisposeAsyncCount);
        Assert.Equal(0, timer.DisposeCount);
    }

    [Fact]
    public async Task DisposeAsync_WhenTheSourceSignalsAfterwards_EndsTheSubscription()
    {
        var time = CreateTimeProvider();
        using var inner = new MutableCollectionDataSource<int>([1, 2]);
        var source = new ControlledDataSource(inner);
        var debounced = source.Debounce(QuietPeriod, time, owns: false);
        _ = debounced.Collection;
        var requestsBeforeControl = source.TokenRequests;

        inner.Add(3);

        Assert.Equal(requestsBeforeControl + 1, source.TokenRequests);

        var requestsBeforeDispose = source.TokenRequests;

        await debounced.DisposeAsync();
        inner.Add(4);

        Assert.Equal(requestsBeforeDispose, source.TokenRequests);
    }

    [Fact]
    public async Task DisposeAsync_WhenOwnsIsOmitted_DisposesTheSourceAsynchronously()
    {
        var time = CreateTimeProvider();
        var source = new RecordingDataSource();
        var debounced = source.Debounce(QuietPeriod, time);

        await debounced.DisposeAsync();

        Assert.Equal(1, source.DisposeAsyncCount);
        Assert.Equal(0, source.DisposeCount);
    }

    [Fact]
    public async Task DisposeAsync_WhenItOwnsTheSource_SignalsAfterDisposingIt()
    {
        var time = CreateTimeProvider();
        var source = new RecordingDataSource();
        var debounced = source.Debounce(QuietPeriod, time);
        var disposalsSeen = -1;
        using var registration = debounced.GetChangeToken().RegisterChangeCallback(
            _ => disposalsSeen = source.DisposeAsyncCount,
            null
        );

        await debounced.DisposeAsync();

        Assert.Equal(1, disposalsSeen);
    }

    [Fact]
    public async Task DisposeAsync_WhenOwnsIsTrue_DisposesTheSourceAsynchronously()
    {
        var time = CreateTimeProvider();
        var source = new RecordingDataSource();
        var debounced = source.Debounce(QuietPeriod, time, owns: true);

        await debounced.DisposeAsync();

        Assert.Equal(1, source.DisposeAsyncCount);
        Assert.Equal(0, source.DisposeCount);
    }

    [Fact]
    public async Task DisposeAsync_WhenOwnsIsFalse_LeavesTheSource()
    {
        var time = CreateTimeProvider();
        var source = new RecordingDataSource();
        var debounced = source.Debounce(QuietPeriod, time, owns: false);

        await debounced.DisposeAsync();

        Assert.Equal(0, source.DisposeCount);
        Assert.Equal(0, source.DisposeAsyncCount);
    }

    [Fact]
    public async Task DisposeAsync_WhenTheOwnedSourceIsAsyncOnly_DisposesIt()
    {
        var time = CreateTimeProvider();
        var source = new AsyncOnlyDataSource();
        var debounced = source.Debounce(QuietPeriod, time);

        await debounced.DisposeAsync();

        Assert.True(source.IsDisposed);
    }

    #endregion

    #region Concurrency Tests

    [Fact]
    public async Task Debounce_WhenTheSourceSignalsFromManyThreads_SignalsOnceWithEveryItem()
    {
        const int writers = 8;
        const int itemsPerWriter = 500;
        var time = CreateTimeProvider();
        using var source = new MutableCollectionDataSource<int>();
        using var debounced = source.Debounce(QuietPeriod, time, owns: false);
        using var start = new ManualResetEventSlim();
        using var writersDone = new ManualResetEventSlim();
        _ = debounced.Collection;
        var signals = 0;
        using var registration = ChangeToken.OnChange(debounced.GetChangeToken, () => Interlocked.Increment(ref signals));
        Exception? readerException = null;

        var reader = Task.Run(() =>
        {
            try
            {
                start.Wait();
                while (!writersDone.IsSet)
                {
                    _ = debounced.Collection.Count();
                }
            }
            catch (Exception ex)
            {
                readerException = ex;
            }
        });

        var writerTasks = Enumerable
            .Range(0, writers)
            .Select(writer => Task.Run(() =>
            {
                start.Wait();
                for (var i = 0; i < itemsPerWriter; i++)
                {
                    source.Add(writer * itemsPerWriter + i);
                }
            }))
            .ToArray();

        start.Set();
        await Task.WhenAll(writerTasks);
        writersDone.Set();
        await reader;

        time.Advance(QuietPeriod);
        var count = debounced.Collection.Count();

        Assert.Null(readerException);
        Assert.Equal(1, signals);
        Assert.Equal(writers * itemsPerWriter, count);
    }

    [Fact]
    public async Task Collection_WhenFirstReadFromManyThreads_ReadsTheSourceOnce()
    {
        const int readers = 8;
        var time = CreateTimeProvider();
        using var inner = new MutableCollectionDataSource<int>([1, 2]);
        var source = new ControlledDataSource(inner);
        using var debounced = source.Debounce(QuietPeriod, time, owns: false);
        using var start = new ManualResetEventSlim();

        var readerTasks = Enumerable
            .Range(0, readers)
            .Select(_ => Task.Run(() =>
            {
                start.Wait();
                return debounced.Collection.ToList();
            }))
            .ToArray();

        start.Set();
        var results = await Task.WhenAll(readerTasks);

        Assert.Equal(1, source.Reads);
        Assert.All(results, result => Assert.Equal([1, 2], result));
    }

    [Fact]
    public async Task Debounce_WhenTheSourceSignalsFromManyThreads_StillFollowsTheSource()
    {
        using var timeout = new CancellationTokenSource(ConcurrentWriters.Timeout);

        for (var round = 0; round < ConcurrentWriters.Rounds; round++)
        {
            var time = CreateTimeProvider();
            using var source = new MutableCollectionDataSource<int>();
            using var debounced = source.Debounce(QuietPeriod, time, owns: false);
            _ = debounced.Collection;

            await ConcurrentWriters.AddFromManyThreadsAsync(source, timeout.Token);
            time.Advance(QuietPeriod);
            source.Add(-1);
            time.Advance(QuietPeriod);

            Assert.Contains(-1, debounced.Collection);
        }
    }

    #endregion

    private sealed class RecordingTimeProvider(DateTimeOffset start) : FakeTimeProvider(start)
    {
        public List<RecordingTimer> Timers { get; } = [];

        public TimerCallback? Callback { get; private set; }

        public object? CallbackState { get; private set; }

        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        {
            Callback = callback;
            CallbackState = state;
            var timer = base.CreateTimer(callback, state, dueTime, period);
            var recording = new RecordingTimer(timer);
            Timers.Add(recording);
            return recording;
        }
    }

    private sealed class RecordingTimer(ITimer inner) : ITimer
    {
        public int DisposeCount { get; private set; }

        public int DisposeAsyncCount { get; private set; }

        public bool Change(TimeSpan dueTime, TimeSpan period) => inner.Change(dueTime, period);

        public void Dispose()
        {
            DisposeCount++;
            inner.Dispose();
        }

        public ValueTask DisposeAsync()
        {
            DisposeAsyncCount++;
            return inner.DisposeAsync();
        }
    }

    private sealed class ControlledDataSource(MutableCollectionDataSource<int> inner) : ICollectionDataSource<int>
    {
        public int Reads { get; private set; }

        public int TokenRequests { get; private set; }

        public bool ThrowOnRead { get; set; }

        public Action? OnRead { get; set; }

        public IEnumerable<int> Collection
        {
            get
            {
                Reads++;
                OnRead?.Invoke();
                if (ThrowOnRead) throw new InvalidOperationException("The source failed.");
                return inner.Collection;
            }
        }

        public IChangeToken GetChangeToken()
        {
            TokenRequests++;
            return inner.GetChangeToken();
        }
    }
}
