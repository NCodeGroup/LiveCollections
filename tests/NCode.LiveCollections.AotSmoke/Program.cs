// Copyright © NCode Group
// SPDX-License-Identifier: Apache-2.0

using System.Collections.ObjectModel;
using System.Diagnostics.Metrics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Primitives;
using NCode.LiveCollections;
using NCode.LiveCollections.PeriodicPolling;

var services = new ServiceCollection();
services.AddMetrics();
services.AddLiveCollections();
await using var serviceProvider = services.BuildServiceProvider();

var dataSourceFactory = serviceProvider.GetRequiredService<ICollectionDataSourceFactory>();
var providerFactory = serviceProvider.GetRequiredService<ICollectionProviderFactory>();

const string rebuildDuration = "ncode.livecollections.provider.rebuild.duration";
const string refreshDuration = "ncode.livecollections.polling.refresh.duration";
var rebuildMeasurements = 0;
var refreshMeasurements = 0;
using var listener = new MeterListener();
listener.InstrumentPublished = (instrument, meterListener) =>
{
    if (instrument.Meter.Name == LiveCollectionsTelemetry.MeterName)
        meterListener.EnableMeasurementEvents(instrument);
};
listener.SetMeasurementEventCallback<double>(
    (instrument, _, _, _) =>
    {
        if (instrument.Name == rebuildDuration)
            rebuildMeasurements++;
        else if (instrument.Name == refreshDuration)
            refreshMeasurements++;
    }
);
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

// An hour never passes during the run, so the timer never refreshes and RefreshAsync is the one refresh.
var neverTicks = TimeSpan.FromHours(1);
using var polling = dataSourceFactory.CreatePeriodicPolling(
    state: "next",
    initialCollection: (IReadOnlyCollection<string>)["initial"],
    refreshInterval: neverTicks,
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

if (rebuildMeasurements != rebuilds || refreshMeasurements != 1)
{
    Console.Error.WriteLine($"Metrics: {rebuildMeasurements} rebuild and {refreshMeasurements} refresh measurements.");
    return 1;
}

using var letters = dataSourceFactory.CreateMutable<string>(["a", "b"]);
using var digits = dataSourceFactory.CreateStatic<string>(["1"]);

using var upper = letters.Transform(items => items.Select(item => item.ToUpperInvariant()), owns: false);
if (!upper.Collection.SequenceEqual(["A", "B"]))
{
    var transformed = string.Join(',', upper.Collection);
    Console.Error.WriteLine($"Transform: {transformed}.");
    return 1;
}

using var concatenated = letters.ConcatSources([digits], owns: false);
if (!concatenated.Collection.SequenceEqual(["a", "b", "1"]))
{
    var concatenatedItems = string.Join(',', concatenated.Collection);
    Console.Error.WriteLine($"ConcatSources: {concatenatedItems}.");
    return 1;
}

using var composite = dataSourceFactory.CreateComposite<string>([digits, letters], owns: false);
if (!composite.Collection.SequenceEqual(["1", "a", "b"]))
{
    var compositeItems = string.Join(',', composite.Collection);
    Console.Error.WriteLine($"Composite: {compositeItems}.");
    return 1;
}

using var reload = new CancellationTokenSource();
var changeTokens = 0;
var loads = 0;
using var reloading = dataSourceFactory.CreateChangeToken<int>(
    changeTokenProducer: () =>
    {
        changeTokens++;
        return changeTokens == 1 ? new CancellationChangeToken(reload.Token) : null;
    },
    load: () =>
    {
        loads++;
        return [loads];
    }
);
var beforeReload = string.Join(',', reloading.Collection);
await reload.CancelAsync();
if (beforeReload != "1" || !reloading.Collection.SequenceEqual([2]) || changeTokens != 2 || loads != 2)
{
    var reloaded = string.Join(',', reloading.Collection);
    Console.Error.WriteLine($"Change token: {beforeReload} then {reloaded}, {changeTokens} tokens, {loads} loads.");
    return 1;
}

var timeProvider = serviceProvider.GetRequiredService<TimeProvider>();
// A second, not milliseconds, so that a slow runner that stalls between the two adds still sees one burst.
var quietPeriod = TimeSpan.FromSeconds(1);
var debounceLimit = TimeSpan.FromSeconds(10);
// Twice the quiet period, so a second signal for the same burst, if any, arrives before the count is checked.
var debounceSettle = quietPeriod * 2;
using var burst = dataSourceFactory.CreateMutable<string>();
using var debounced = burst.Debounce(quietPeriod, timeProvider);
var debounceSignals = 0;
var debounceSignal = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
using var debounceSubscription = debounced.OnChange(collection =>
{
    debounceSignals++;
    // Completes debounceSignal, so the check stops waiting for it; later signals find it completed already.
    _ = debounceSignal.TrySetResult();
});
// A burst of two changes that each signal is one debounced signal, a quiet period after the second.
burst.Add("first");
burst.Add("second");
var debounceTimeout = Task.Delay(debounceLimit, timeProvider);
var debounceFinished = await Task.WhenAny(debounceSignal.Task, debounceTimeout);
var debouncedInTime = debounceFinished == debounceSignal.Task;
await Task.Delay(debounceSettle, timeProvider);
if (!debouncedInTime || debounceSignals != 1 || !debounced.Collection.SequenceEqual(["first", "second"]))
{
    var debouncedItems = string.Join(',', debounced.Collection);
    Console.Error.WriteLine($"Debounce: {debouncedItems} after {debounceSignals} signals.");
    return 1;
}

using var watched = dataSourceFactory.CreateMutable<string>(["one"]);
var watchSequence = watched.WatchAsync();
await using var watch = watchSequence.GetAsyncEnumerator();
var watchedFirst = await watch.MoveNextAsync();
var firstWatched = string.Join(',', watch.Current);
watched.Add("two");
var watchedSecond = await watch.MoveNextAsync();
var secondWatched = string.Join(',', watch.Current);
if (!watchedFirst || !watchedSecond || firstWatched != "one" || secondWatched != "one,two")
{
    Console.Error.WriteLine($"WatchAsync: {firstWatched} then {secondWatched}.");
    return 1;
}

using var diffed = dataSourceFactory.CreateMutable<string>(["kept", "dropped"]);
var diffSequence = diffed.WatchDiffsAsync(CancellationToken.None);
await using var diffs = diffSequence.GetAsyncEnumerator();
var diffedFirst = await diffs.MoveNextAsync();
var initiallyAdded = diffs.Current.Added.Length;
diffed.Remove("dropped");
var diffedSecond = await diffs.MoveNextAsync();
var laterAdded = diffs.Current.Added.Length;
var laterRemoved = string.Join(',', diffs.Current.Removed);
if (!diffedFirst || !diffedSecond || initiallyAdded != 2 || laterAdded != 0 || laterRemoved != "dropped")
{
    Console.Error.WriteLine($"WatchDiffsAsync: {initiallyAdded}, then {laterAdded} added and {laterRemoved} removed.");
    return 1;
}

var registrations = new ServiceCollection();
registrations.AddCollectionProvider<string, IReadOnlyList<string>>(registered =>
{
    var registeredSources = registered.GetRequiredService<ICollectionDataSourceFactory>();
    var registeredProviders = registered.GetRequiredService<ICollectionProviderFactory>();
    var registeredSource = registeredSources.CreateStatic<string>(["registered"]);
    return registeredProviders.Create<string, IReadOnlyList<string>>(
        collectionFactory: items => items.ToList(),
        dataSource: registeredSource
    );
});
await using var registeredServices = registrations.BuildServiceProvider();
var registeredProvider = registeredServices.GetRequiredService<ICollectionProvider<string, IReadOnlyList<string>>>();
if (!registeredProvider.Collection.SequenceEqual(["registered"]))
{
    var registeredItems = string.Join(',', registeredProvider.Collection);
    Console.Error.WriteLine($"AddCollectionProvider: {registeredItems}.");
    return 1;
}

Console.WriteLine("OK");
return 0;
