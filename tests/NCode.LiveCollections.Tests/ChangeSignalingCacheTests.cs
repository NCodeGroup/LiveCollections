#region Copyright Preamble

// Copyright @ 2026 NCode Group
//
//    Licensed under the Apache License, Version 2.0 (the "License");
//    you may not use this file except in compliance with the License.
//    You may obtain a copy of the License at
//
//        http://www.apache.org/licenses/LICENSE-2.0
//
//    Unless required by applicable law or agreed to in writing, software
//    distributed under the License is distributed on an "AS IS" BASIS,
//    WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
//    See the License for the specific language governing permissions and
//    limitations under the License.

#endregion

using System.Collections.Immutable;
using System.Diagnostics;
using System.Diagnostics.Metrics;
using Microsoft.Extensions.Diagnostics.Metrics.Testing;
using Microsoft.Extensions.Primitives;
using Microsoft.Extensions.Time.Testing;
using NCode.LiveCollections.Telemetry;

namespace NCode.LiveCollections.Tests;

public class ChangeSignalingCacheTests
{
    private const string RebuildDurationName = "ncode.livecollections.provider.rebuild.duration";
    private const string RebuildSpanName = "ncode.livecollections.provider.rebuild";
    private const string ErrorTypeAttribute = "error.type";
    private const string InvalidOperationType = "System.InvalidOperationException";

    private static readonly TimeSpan Deadline = TimeSpan.FromSeconds(5);

    #region Test Helpers

    private sealed class TestProducer : ISupportChangeToken
    {
        private Lock SyncObj { get; } = new();
        private ChangeSignal Signal { get; } = new(new object());

        public IChangeToken GetChangeToken() => Signal.GetOrCreate(SyncObj);

        public void TriggerChange()
        {
            var tokenSource = Signal.Swap();
            ChangeSignal.CancelAndDispose(tokenSource);
        }
    }

    private sealed class Counter
    {
        private int _builds;

        public int Builds => Volatile.Read(ref _builds);

        public bool Fail { get; set; }

        public ManualResetEventSlim? Gate { get; init; }

        public int Build()
        {
            var build = Interlocked.Increment(ref _builds);
            Gate?.Wait(Deadline);
            if (Fail) throw new InvalidOperationException("build failed");
            return build;
        }
    }

    private static ChangeSignalingCache<int> CreateCache(TestProducer producer, Counter counter) =>
        new(new Counter(), [producer], counter.Build);

    #endregion

    #region Value Property Tests

    [Fact]
    public void Value_OnFirstRead_BuildsOnceAndCaches()
    {
        var counter = new Counter();
        var cache = CreateCache(new TestProducer(), counter);

        var first = cache.Value;
        var second = cache.Value;

        Assert.Equal(1, first);
        Assert.Equal(1, second);
        Assert.Equal(1, counter.Builds);
    }

    [Fact]
    public void Value_WithAValueTypeValue_ReturnsTheBuiltValue()
    {
        var cache = new ChangeSignalingCache<ImmutableArray<int>>(new Counter(), [], () => [1, 2, 3]);

        var value = cache.Value;

        Assert.False(value.IsDefault);
        Assert.True(value.SequenceEqual([1, 2, 3]));
    }

    [Fact]
    public async Task Value_ForConcurrentReadsOfAnUnbuiltCache_BuildsOnce()
    {
        const int readers = 8;
        using var gate = new ManualResetEventSlim();
        using var started = new CountdownEvent(readers);
        var counter = new Counter { Gate = gate };
        var cache = CreateCache(new TestProducer(), counter);
        var reads = Enumerable.Range(0, readers)
            .Select(_ => Task.Factory.StartNew(
                () =>
                {
                    started.Signal();
                    return cache.Value;
                },
                CancellationToken.None,
                TaskCreationOptions.LongRunning,
                TaskScheduler.Default))
            .ToList();
        Assert.True(started.Wait(Deadline));

        gate.Set();
        var values = await Task.WhenAll(reads);

        Assert.All(values, value => Assert.Equal(1, value));
        Assert.Equal(1, counter.Builds);
    }

    [Fact]
    public void Value_AfterClose_ThrowsObjectDisposedExceptionNamingTheOwner()
    {
        var cache = new ChangeSignalingCache<int>(new Counter(), [], () => 1);
        cache.Close([]);

        var exception = Assert.Throws<ObjectDisposedException>(() => cache.Value);

        Assert.Contains(nameof(Counter), exception.ObjectName, StringComparison.Ordinal);
    }

    #endregion

    #region GetChangeToken Tests

    [Fact]
    public void GetChangeToken_OnFirstCall_SubscribesWithoutBuilding()
    {
        var counter = new Counter();
        var producer = new TestProducer();
        var cache = CreateCache(producer, counter);
        var token = cache.GetChangeToken();

        producer.TriggerChange();

        Assert.True(token.HasChanged);
        Assert.Equal(0, counter.Builds);
    }

    [Fact]
    public void GetChangeToken_UntilASignal_ReturnsTheSameToken()
    {
        var cache = CreateCache(new TestProducer(), new Counter());

        var first = cache.GetChangeToken();
        var second = cache.GetChangeToken();

        Assert.Same(first, second);
    }

    [Fact]
    public void GetChangeToken_AfterClose_ThrowsObjectDisposedException()
    {
        var cache = CreateCache(new TestProducer(), new Counter());
        cache.Close([]);

        Assert.Throws<ObjectDisposedException>(cache.GetChangeToken);
    }

    #endregion

    #region Signal Tests

    [Fact]
    public void Signal_AfterTheFirstRead_RebuildsAndSwapsTheToken()
    {
        var producer = new TestProducer();
        var cache = CreateCache(producer, new Counter());
        _ = cache.Value;
        var oldToken = cache.GetChangeToken();

        producer.TriggerChange();
        var newToken = cache.GetChangeToken();

        Assert.Equal(2, cache.Value);
        Assert.True(oldToken.HasChanged);
        Assert.NotSame(oldToken, newToken);
        Assert.False(newToken.HasChanged);
    }

    [Fact]
    public void Signal_SignalsTheOldTokenAfterTheValueIsRebuilt()
    {
        var producer = new TestProducer();
        var cache = CreateCache(producer, new Counter());
        _ = cache.Value;
        var valueSeenByConsumer = 0;
        using var registration = cache.GetChangeToken().RegisterChangeCallback(_ => valueSeenByConsumer = cache.Value, null);

        producer.TriggerChange();

        Assert.Equal(2, valueSeenByConsumer);
    }

    [Fact]
    public void Signal_WhenTheBuildThrows_KeepsTheValueAndTheToken()
    {
        var counter = new Counter();
        var producer = new TestProducer();
        var cache = CreateCache(producer, counter);
        var value = cache.Value;
        var token = cache.GetChangeToken();
        counter.Fail = true;

        producer.TriggerChange();
        var tokenAfterFailure = cache.GetChangeToken();

        Assert.Equal(value, cache.Value);
        Assert.Same(token, tokenAfterFailure);
        Assert.False(token.HasChanged);
    }

    [Fact]
    public void Signal_AfterAFailedBuild_RebuildsAndSignalsTheTokenTakenBeforeTheFailure()
    {
        var counter = new Counter();
        var producer = new TestProducer();
        var cache = CreateCache(producer, counter);
        _ = cache.Value;
        var token = cache.GetChangeToken();
        counter.Fail = true;
        producer.TriggerChange();
        counter.Fail = false;

        producer.TriggerChange();

        Assert.True(token.HasChanged);
        Assert.Equal(3, cache.Value);
    }

    [Fact]
    public void Signal_WhenAConsumerCallbackThrows_DoesNotThrowIntoTheProducer()
    {
        var producer = new TestProducer();
        var cache = CreateCache(producer, new Counter());
        _ = cache.Value;
        using var registration = cache.GetChangeToken().RegisterChangeCallback(_ => throw new InvalidOperationException("consumer"), null);

        var exception = Record.Exception(producer.TriggerChange);

        Assert.Null(exception);
        Assert.Equal(2, cache.Value);
    }

    [Fact]
    public void Signal_AfterClose_DoesNothing()
    {
        var counter = new Counter();
        var producer = new TestProducer();
        var cache = CreateCache(producer, counter);
        _ = cache.Value;
        cache.Close([]);

        producer.TriggerChange();

        Assert.Equal(1, counter.Builds);
    }

    #endregion

    #region Close Tests

    [Fact]
    public void Close_ReturnsTheClosedSignalThenOwnedThenRegistrations()
    {
        var owned = new object();
        var cache = CreateCache(new TestProducer(), new Counter());
        _ = cache.Value;
        var token = cache.GetChangeToken();

        var disposables = cache.Close([owned]);

        Assert.NotNull(disposables);
        Assert.Equal(3, disposables.Count);
        var closedSignal = Assert.IsAssignableFrom<IDisposable>(disposables[0]);
        Assert.Same(owned, disposables[1]);
        Assert.IsAssignableFrom<IDisposable>(disposables[2]);

        closedSignal.Dispose();

        Assert.True(token.HasChanged);
    }

    [Fact]
    public void Close_BeforeAnyRead_ReturnsOnlyOwned()
    {
        var owned = new object();
        var cache = CreateCache(new TestProducer(), new Counter());

        var disposables = cache.Close([owned]);

        Assert.NotNull(disposables);
        var single = Assert.Single(disposables);
        Assert.Same(owned, single);
        Assert.True(cache.IsDisposed);
    }

    [Fact]
    public void Close_Twice_ReturnsNullTheSecondTime()
    {
        var cache = CreateCache(new TestProducer(), new Counter());

        var first = cache.Close([]);
        var second = cache.Close([]);

        Assert.NotNull(first);
        Assert.Null(second);
    }

    #endregion

    #region Metrics and Traces Tests

    private static ChangeSignalingCache<int> CreateMeteredCache(
        TestMeterFactory meterFactory,
        TimeProvider timeProvider,
        IReadOnlyCollection<ISupportChangeToken> producers,
        Func<int> build)
    {
        var metrics = new LiveCollectionsMetrics(meterFactory, timeProvider);
        var owner = new Counter();
        return new ChangeSignalingCache<int>(owner, producers, build, metrics);
    }

    private static MetricCollector<double> CreateRebuildCollector(TestMeterFactory meterFactory) =>
        new(meterFactory, LiveCollectionsTelemetry.MeterName, RebuildDurationName);

    [Fact]
    public void Value_WhenMetered_RecordsTheRebuildDurationInSeconds()
    {
        const double expectedSeconds = 2;
        using var meterFactory = new TestMeterFactory();
        using var collector = CreateRebuildCollector(meterFactory);
        var timeProvider = new FakeTimeProvider();
        var buildDuration = TimeSpan.FromSeconds(expectedSeconds);
        var cache = CreateMeteredCache(meterFactory, timeProvider, [], () =>
        {
            timeProvider.Advance(buildDuration);
            return 1;
        });

        _ = cache.Value;

        var snapshot = collector.GetMeasurementSnapshot();
        var measurement = Assert.Single(snapshot);
        Assert.Equal(expectedSeconds, measurement.Value);
        Assert.Empty(measurement.Tags);
        Assert.Equal("s", collector.Instrument?.Unit);
    }

    [Fact]
    public void Value_WhenMetered_AdvisesTheRebuildBucketBoundaries()
    {
        double[] expected = [0.0001, 0.0005, 0.001, 0.005, 0.01, 0.05, 0.1, 0.5, 1];
        using var meterFactory = new TestMeterFactory();
        using var collector = CreateRebuildCollector(meterFactory);
        var timeProvider = new FakeTimeProvider();
        var cache = CreateMeteredCache(meterFactory, timeProvider, [], () => 1);

        _ = cache.Value;

        var instrument = Assert.IsAssignableFrom<Instrument<double>>(collector.Instrument);
        Assert.NotNull(instrument.Advice);
        var boundaries = instrument.Advice.HistogramBucketBoundaries;
        Assert.NotNull(boundaries);
        Assert.Equal<double>(expected, boundaries);
    }

    [Fact]
    public void Value_WhenMeteredBuildThrows_RecordsTheErrorType()
    {
        using var meterFactory = new TestMeterFactory();
        using var collector = CreateRebuildCollector(meterFactory);
        var timeProvider = new FakeTimeProvider();
        var cache = CreateMeteredCache(meterFactory, timeProvider, [], () => throw new InvalidOperationException("build failed"));

        Assert.Throws<InvalidOperationException>(() => cache.Value);

        var snapshot = collector.GetMeasurementSnapshot();
        var measurement = Assert.Single(snapshot);
        var tag = Assert.Single(measurement.Tags);
        Assert.Equal(ErrorTypeAttribute, tag.Key);
        Assert.Equal(InvalidOperationType, tag.Value);
    }

    [Fact]
    public void Value_WhenMeteredAndAProducerSignals_RecordsEachRebuild()
    {
        using var meterFactory = new TestMeterFactory();
        using var collector = CreateRebuildCollector(meterFactory);
        var producer = new TestProducer();
        var counter = new Counter();
        var timeProvider = new FakeTimeProvider();
        var cache = CreateMeteredCache(meterFactory, timeProvider, [producer], counter.Build);
        _ = cache.Value;

        producer.TriggerChange();

        var snapshot = collector.GetMeasurementSnapshot();
        Assert.Equal(2, snapshot.Count);
        Assert.Equal(2, counter.Builds);
    }

    [Fact]
    public void Value_WhenMetered_StartsAndStopsOneRebuildSpan()
    {
        using var meterFactory = new TestMeterFactory();
        using var spans = new SpanRecorder();
        var timeProvider = new FakeTimeProvider();
        var cache = CreateMeteredCache(meterFactory, timeProvider, [], () => 1);

        _ = cache.Value;

        var span = Assert.Single(spans.Stopped);
        Assert.Equal(RebuildSpanName, span.OperationName);
        Assert.Equal(ActivityStatusCode.Unset, span.Status);
    }

    [Fact]
    public void Value_WhenMeteredBuildThrows_SetsTheSpanStatusToError()
    {
        using var meterFactory = new TestMeterFactory();
        using var spans = new SpanRecorder();
        var timeProvider = new FakeTimeProvider();
        var cache = CreateMeteredCache(meterFactory, timeProvider, [], () => throw new InvalidOperationException("build failed"));

        Assert.Throws<InvalidOperationException>(() => cache.Value);

        var span = Assert.Single(spans.Stopped);
        var errorType = span.GetTagItem(ErrorTypeAttribute);
        Assert.Equal(ActivityStatusCode.Error, span.Status);
        Assert.Equal(InvalidOperationType, errorType);
    }

    [Fact]
    public void Value_WhenNotMetered_StartsNoSpan()
    {
        using var spans = new SpanRecorder();
        var owner = new Counter();
        var cache = new ChangeSignalingCache<int>(owner, [], () => 1);

        _ = cache.Value;

        Assert.Empty(spans.Stopped);
    }

    #endregion
}
