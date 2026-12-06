// Copyright © NCode Group
// SPDX-License-Identifier: Apache-2.0

using System.Collections.Concurrent;
using System.Diagnostics;
using System.Diagnostics.Metrics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.Metrics.Testing;
using NCode.LiveCollections.PeriodicPolling;

namespace NCode.LiveCollections.Site.Tests;

public sealed class MetricsSamples
{
    private const string RebuildDurationName = "ncode.livecollections.provider.rebuild.duration";
    private const string RefreshDurationName = "ncode.livecollections.polling.refresh.duration";
    private const string RebuildSpanName = "ncode.livecollections.provider.rebuild";
    private const string TriggerAttribute = "ncode.livecollections.polling.refresh.trigger";
    private const string OnDemandTrigger = "on_demand";

    [Fact]
    public async Task MetricsFromTheContainer_WhenAProviderRebuilds_RecordsEachRebuild()
    {
        // begin-snippet: MetricsFromTheContainer
        var services = new ServiceCollection();
        services.AddMetrics();
        services.AddLiveCollections();
        await using var serviceProvider = services.BuildServiceProvider();
        // end-snippet

        var meterFactory = serviceProvider.GetRequiredService<IMeterFactory>();
        using var collector = new MetricCollector<double>(
            meterFactory,
            LiveCollectionsTelemetry.MeterName,
            RebuildDurationName);
        var dataSourceFactory = serviceProvider.GetRequiredService<ICollectionDataSourceFactory>();
        var providerFactory = serviceProvider.GetRequiredService<ICollectionProviderFactory>();
        var flags = dataSourceFactory.CreateMutable(["beta"]);
        await using var provider = providerFactory.Create(items => items.ToList(), flags);

        _ = provider.Collection;

        flags.Add("search");

        _ = provider.Collection;

        var snapshot = collector.GetMeasurementSnapshot();
        Assert.Equal(2, snapshot.Count);
    }

    [Fact]
    public async Task MetricsThroughOptions_WhenASourceRefreshes_RecordsTheRefresh()
    {
        var services = new ServiceCollection();
        services.AddMetrics();
        await using var serviceProvider = services.BuildServiceProvider();
        var meterFactory = serviceProvider.GetRequiredService<IMeterFactory>();
        using var collector = new MetricCollector<double>(
            meterFactory,
            LiveCollectionsTelemetry.MeterName,
            RefreshDurationName);

        // begin-snippet: MetricsThroughOptions
        var options = new PeriodicPollingCollectionDataSourceOptions { MeterFactory = meterFactory };
        var dataSourceFactory = new DefaultCollectionDataSourceFactory();
        var refreshInterval = TimeSpan.FromMinutes(5);
        var unchanged = RefreshCollectionResultFactory.Unchanged<string>();

        await using var dataSource = dataSourceFactory.CreatePeriodicPolling<string, string>(
            "state",
            [],
            refreshInterval,
            (_, _, _) => ValueTask.FromResult(unchanged),
            handleExceptionAsync: null,
            options
        );

        await dataSource.RefreshAsync(CancellationToken.None);
        // end-snippet

        var snapshot = collector.GetMeasurementSnapshot();
        var measurement = Assert.Single(snapshot);
        Assert.Equal(OnDemandTrigger, measurement.Tags[TriggerAttribute]);
    }

    [Fact]
    public async Task ListenToSpans_WhenAProviderRebuilds_ReceivesTheRebuildSpan()
    {
        var services = new ServiceCollection();
        services.AddMetrics();
        services.AddLiveCollections();
        await using var serviceProvider = services.BuildServiceProvider();

        // begin-snippet: ListenToSpans
        var spans = new ConcurrentQueue<Activity>();

        using var listener = new ActivityListener
        {
            ShouldListenTo = source => source.Name == LiveCollectionsTelemetry.ActivitySourceName,
            Sample = (ref ActivityCreationOptions<ActivityContext> options) => ActivitySamplingResult.AllData,
            ActivityStopped = activity => spans.Enqueue(activity),
        };
        ActivitySource.AddActivityListener(listener);
        // end-snippet

        // The listener hears every span of the source, from every test running in parallel, so the test reads only the
        // spans of its own trace: it starts a parent activity and builds and reads the provider inside it.
        const string parentSourceName = "NCode.LiveCollections.Site.Tests.MetricsSamples";
        using var parentSource = new ActivitySource(parentSourceName);
        using var parentListener = new ActivityListener
        {
            ShouldListenTo = source => source.Name == parentSourceName,
            Sample = (ref ActivityCreationOptions<ActivityContext> options) => ActivitySamplingResult.AllData,
        };
        ActivitySource.AddActivityListener(parentListener);

        using var parent = parentSource.StartActivity("ListenToSpans");
        Assert.NotNull(parent);

        var dataSourceFactory = serviceProvider.GetRequiredService<ICollectionDataSourceFactory>();
        var providerFactory = serviceProvider.GetRequiredService<ICollectionProviderFactory>();
        var flags = dataSourceFactory.CreateMutable(["beta"]);
        await using var provider = providerFactory.Create(items => items.ToList(), flags);

        _ = provider.Collection;

        var ownSpans = spans.Where(span => span.TraceId == parent.TraceId);
        var ownNames = ownSpans.Select(span => span.OperationName);
        Assert.Equal([RebuildSpanName], ownNames);
    }
}
