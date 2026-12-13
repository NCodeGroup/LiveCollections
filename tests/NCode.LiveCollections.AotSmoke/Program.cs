// Copyright © NCode Group
// SPDX-License-Identifier: Apache-2.0

using System.Collections.ObjectModel;
using System.Diagnostics.Metrics;
using Microsoft.Extensions.DependencyInjection;
using NCode.LiveCollections;
using NCode.LiveCollections.PeriodicPolling;

var services = new ServiceCollection();
services.AddMetrics();
services.AddLiveCollections();
await using var serviceProvider = services.BuildServiceProvider();

var dataSourceFactory = serviceProvider.GetRequiredService<ICollectionDataSourceFactory>();
var providerFactory = serviceProvider.GetRequiredService<ICollectionProviderFactory>();

var measurements = 0;
using var listener = new MeterListener();
listener.InstrumentPublished = (instrument, meterListener) =>
{
    if (instrument.Meter.Name == LiveCollectionsTelemetry.MeterName)
        meterListener.EnableMeasurementEvents(instrument);
};
listener.SetMeasurementEventCallback<double>((_, _, _, _) => measurements++);
listener.Start();

ObservableCollection<string> observable = ["alpha"];
using var observableSource = dataSourceFactory.CreateObservable(observable);
using var mutableSource = dataSourceFactory.CreateMutable<string>();
using var staticSource = dataSourceFactory.CreateStatic<string>(["static"]);

await using var provider = providerFactory.Create<string, IReadOnlyList<string>>(
    collectionFactory: items => items.OrderBy(item => item, StringComparer.Ordinal).ToList(),
    dataSources: [observableSource, mutableSource, staticSource],
    owns: false
);

var rebuilds = 0;
using var subscription = provider.OnChange(_ => rebuilds++);

observable.Add("beta");
mutableSource.Add("gamma");

string[] expected = ["alpha", "beta", "gamma", "static"];
if (!provider.Collection.SequenceEqual(expected) || rebuilds != 2)
{
    var actual = string.Join(',', provider.Collection);
    Console.Error.WriteLine($"Provider: {actual} after {rebuilds} rebuilds.");
    return 1;
}

using var lengths = mutableSource.SelectItems(item => item.Length);
using var longOnly = lengths.WhereItems(length => length > 3);
if (!longOnly.Collection.SequenceEqual([5]))
{
    var derived = string.Join(',', longOnly.Collection);
    Console.Error.WriteLine($"Derived: {derived}.");
    return 1;
}

var diff = CollectionDiff.Compute<int>([1, 2, 2], [2, 3]);
if (diff.Added.Length != 1 || diff.Removed.Length != 2)
{
    Console.Error.WriteLine($"Diff: {diff.Added.Length} added, {diff.Removed.Length} removed.");
    return 1;
}

using var polling = dataSourceFactory.CreatePeriodicPolling(
    state: "next",
    initialCollection: (IReadOnlyCollection<string>)["initial"],
    refreshInterval: TimeSpan.FromHours(1),
    refreshCollectionAsync: (state, _, _) =>
    {
        var result = RefreshCollectionResultFactory.Changed<string>([state]);
        return ValueTask.FromResult(result);
    }
);
await polling.RefreshAsync();
if (!polling.Collection.SequenceEqual(["next"]))
{
    var refreshed = string.Join(',', polling.Collection);
    Console.Error.WriteLine($"Polling: {refreshed}.");
    return 1;
}

if (measurements == 0)
{
    Console.Error.WriteLine("Metrics: no measurement was recorded.");
    return 1;
}

Console.WriteLine("OK");
return 0;
