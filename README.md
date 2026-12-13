<!-- template:readme-header -->
<p align="center">
  <img src="NCodeGroup.png" alt="NCode Group" width="96" height="96">
</p>

<h1 align="center">NCode.LiveCollections</h1>

<p align="center">
  A .NET library that combines several data sources into one collection and rebuilds it whenever their IChangeTokens signal.
</p>

<p align="center">
  <a href="https://www.nuget.org/packages/NCode.LiveCollections/"><img alt="NuGet version" src="https://img.shields.io/nuget/v/NCode.LiveCollections?logo=nuget"></a>
  <a href="https://www.nuget.org/packages/NCode.LiveCollections/"><img alt="NuGet downloads" src="https://img.shields.io/nuget/dt/NCode.LiveCollections?logo=nuget"></a>
  <a href="https://github.com/NCodeGroup/LiveCollections/actions/workflows/ci.yml?query=branch%3Amain"><img alt="CI" src="https://github.com/NCodeGroup/LiveCollections/actions/workflows/ci.yml/badge.svg?branch=main"></a>
  <a href="https://www.nuget.org/packages/NCode.LiveCollections#supportedframeworks-body-tab"><img alt="Target framework" src="https://img.shields.io/badge/dynamic/xml?url=https%3A%2F%2Fraw.githubusercontent.com%2FNCodeGroup%2FLiveCollections%2Fmain%2Fsrc%2FNCode.LiveCollections%2FNCode.LiveCollections.csproj&query=%2F%2FTargetFramework%20%7C%20%2F%2FTargetFrameworks&label=target&logo=dotnet&color=512BD4"></a>
  <a href="LICENSE.txt"><img alt="License" src="https://img.shields.io/github/license/NCodeGroup/LiveCollections"></a>
  <a href="https://scorecard.dev/viewer/?uri=github.com/NCodeGroup/LiveCollections"><img alt="OpenSSF Scorecard" src="https://api.scorecard.dev/projects/github.com/NCodeGroup/LiveCollections/badge"></a>
  <a href="https://www.bestpractices.dev/projects/17486"><img alt="OpenSSF Best Practices" src="https://www.bestpractices.dev/projects/17486/badge"></a>
</p>
<!-- /template:readme-header -->

Issues and discussion are welcome, and code is by invitation while the design settles, as [CONTRIBUTING.md](CONTRIBUTING.md) says.

A collection provider gives consumers one collection built from several data sources, and an `IChangeToken` that signals when any of them changes, so the collection is rebuilt only when its data does. Data sources can be static, wrap an `ObservableCollection<T>`, hold items your code pushes, reload when a change token signals, combine other sources, derive from another source with `Transform`, `SelectItems`, `WhereItems`, `ConcatSources` or `Debounce`, or poll an external system such as an API, a database or a file.

The guides, concepts and API map are at [livecollections.ncode.io](https://livecollections.ncode.io/).

## Installation

```shell
dotnet add package NCode.LiveCollections
```

Or for abstractions only:

```shell
dotnet add package NCode.LiveCollections.Abstractions
```

## Quick start

Register the factories, create a data source and aggregate it in a provider:

<!-- snippet: QuickStart -->
```cs
services.AddLiveCollections();
await using var serviceProvider = services.BuildServiceProvider();

var dataSourceFactory = serviceProvider.GetRequiredService<ICollectionDataSourceFactory>();
var dataSource = dataSourceFactory.CreateStatic(["item1", "item2", "item3"]);

var providerFactory = serviceProvider.GetRequiredService<ICollectionProviderFactory>();
await using var provider = providerFactory.Create(
    collectionFactory: items => items.ToList(),
    dataSource: dataSource
);

var items = provider.Collection;

using var subscription = provider.OnChange(updatedItems =>
{
    Console.WriteLine($"The collection holds {updatedItems.Count} items.");
});
```
<!-- endSnippet -->

## Usage

### Core Abstractions (`NCode.LiveCollections.Abstractions`)

- **`ICollectionDataSource<T>`** - Interface for data sources that provide a collection of items with change token support
- **`ICollectionProvider<TItem, TCollection>`** - Interface for providers that aggregate multiple data sources into a unified collection
- **`ISupportChangeToken`** - Interface for objects that support change notification via `IChangeToken`

### Data Source Implementations (`NCode.LiveCollections`)

- **Static Data Source** - Wraps an immutable collection that never changes
- **Observable Data Source** - Wraps an `ObservableCollection<T>` with automatic change notifications when items are added, removed, or modified
- **Mutable Data Source** - Holds a list your code replaces or edits from any thread, signalling once per call
- **Change Token Data Source** - Loads items from a function and reloads them whenever an `IChangeToken` signals, such as a configuration reload
- **Composite Data Source** - Aggregates multiple data sources into a single unified collection with consolidated change notifications
- **Derived Data Sources** - `Transform`, `SelectItems`, `WhereItems`, `ConcatSources` and `Debounce` derive a live source from any data source or provider, rebuilding when it signals
- **Debounced Data Source** - `Debounce` wraps any data source or provider and signals once after it has been quiet for a period, so a burst of edits is one rebuild
- **Periodic Polling Data Source** - Periodically fetches data from external sources (APIs, databases, files) with configurable refresh intervals, on-demand refresh, error handling and backoff after failed refreshes

### Factory Interfaces

- **`ICollectionDataSourceFactory`** - Creates data source instances for different scenarios
- **`ICollectionProviderFactory`** - Creates collection provider instances that aggregate data sources

### Change Token Support

- Automatic propagation of change notifications from data sources to consumers
- Lazy initialization of change tokens for efficiency
- Thread-safe collection updates when changes are detected
- Support for additional change token producers beyond data sources (e.g., configuration changes)

### Dependency Injection Integration

- `AddLiveCollections()` extension method for `IServiceCollection`
- `AddCollectionProvider<TItem, TCollection>()` and `AddKeyedCollectionProvider<TItem, TCollection>()` register a provider as a singleton, optionally under a key, that the container builds and disposes
- Singleton registration of factories for optimal performance
- Support for DI-managed data source lifetimes

### Register Services

<!-- snippet: RegisterServices -->
```cs
services.AddLiveCollections();
```
<!-- endSnippet -->

### Create a Static Data Source

<!-- snippet: CreateStaticDataSource -->
```cs
var factory = serviceProvider.GetRequiredService<ICollectionDataSourceFactory>();
var dataSource = factory.CreateStatic(["item1", "item2", "item3"]);
```
<!-- endSnippet -->

### Create an Observable Data Source

<!-- snippet: CreateObservableDataSource -->
```cs
var observableCollection = new ObservableCollection<string>();
using var dataSource = factory.CreateObservable(observableCollection);

// Changes to observableCollection will trigger change notifications
var changeToken = dataSource.GetChangeToken();
observableCollection.Add("new item");
```
<!-- endSnippet -->

### Create a Periodic Polling Data Source

<!-- snippet: CreatePeriodicPollingDataSource -->
```cs
IReadOnlyCollection<User> initialCollection = [];
var refreshInterval = TimeSpan.FromMinutes(5);
await using var dataSource = factory.CreatePeriodicPolling(
    state: httpClient,
    initialCollection: initialCollection,
    refreshInterval: refreshInterval,
    refreshCollectionAsync: async (client, current, ct) =>
    {
        var users = await client.GetFromJsonAsync<List<User>>("/api/users", ct);
        return users is null
            ? RefreshCollectionResultFactory.Unchanged<User>()
            : RefreshCollectionResultFactory.Changed(users);
    },
    handleExceptionAsync: (ex, ct) =>
    {
        Console.Error.WriteLine($"Failed to refresh users: {ex.SourceException.Message}");
        return ValueTask.CompletedTask;
    }
);
```
<!-- endSnippet -->

### Create a Collection Provider

<!-- snippet: CreateCollectionProvider -->
```cs
var providerFactory = serviceProvider.GetRequiredService<ICollectionProviderFactory>();
var dataSources = serviceProvider.GetServices<ICollectionDataSource<User>>();
// The container owns the registered sources, so the provider leaves them open.
await using var provider = providerFactory.Create(
    collectionFactory: items => items.ToList(),
    dataSources: dataSources,
    owns: false
);

// Access the aggregated collection
var users = provider.Collection;

// Subscribe to changes
using var subscription = provider.OnChange(updatedUsers =>
{
    Console.WriteLine($"Collection changed! It holds {updatedUsers.Count} users.");
});
```
<!-- endSnippet -->

## Target Frameworks

The packages target the current .NET LTS release, the `TargetFramework` each project file names, as the target framework badge above shows, and move to each new LTS before the one they target reaches its end of support ([ADR-0155](docs/decisions/project-template/0155-dotnet-code-targets-only-lts-releases-and-prose-names-no-dotnet-version.md)).

## Trimming and Native AOT

Both packages are trimmable and native AOT compatible: they set `IsTrimmable` and `IsAotCompatible`, use no reflection the trimmer cannot see, and build with no trim or AOT warning, so an application that publishes with trimming or `PublishAot` can use them. A smoke application, `tests/NCode.LiveCollections.AotSmoke`, published with `PublishAot`, exercises the static, observable, mutable, composite, change token and periodic polling data sources, the provider and its registration with `AddCollectionProvider`, the `SelectItems`, `WhereItems`, `Transform`, `ConcatSources` and `Debounce` operators, `WatchAsync`, `WatchDiffsAsync`, `CollectionDiff` and the rebuild and refresh metrics; `./build/Test-Aot.ps1` publishes and runs it, and CI runs that script ([ADR-1043](docs/decisions/1043-both-packages-are-trim-and-native-aot-compatible-and-a-published-smoke-application-proves-it.md)).

## Release Notes

What changed in each release is in [CHANGELOG.md](CHANGELOG.md), and each release's notes are on the [GitHub releases](https://github.com/NCodeGroup/LiveCollections/releases) page.

## Project

<!-- template:readme-project -->
- [Issues](https://github.com/NCodeGroup/LiveCollections/issues): report a bug or ask for a feature.
- [CONTRIBUTING.md](CONTRIBUTING.md): how to set up, build, test and propose a change.
- [SECURITY.md](SECURITY.md): how to report a vulnerability privately.
- [CODE_OF_CONDUCT.md](CODE_OF_CONDUCT.md), [GOVERNANCE.md](GOVERNANCE.md) and [ROADMAP.md](ROADMAP.md): how we work together, who decides, and where the project is going.
- [docs/architecture.md](docs/architecture.md) and [docs/assurance-case.md](docs/assurance-case.md): how the project is built, and why it meets its security requirements.
- [docs/decisions/](docs/decisions/README.md): the decisions behind the design, the project's and the template's.
- [docs/replies.md](docs/replies.md): the replies the maintainers post to people outside the project.
- [CHANGELOG.md](CHANGELOG.md): in the Keep a Changelog format, what changed in each release.
- [LICENSE.txt](LICENSE.txt): the license.
<!-- /template:readme-project -->

## License

Licensed under the Apache License, Version 2.0. See [LICENSE.txt](LICENSE.txt) for details.
