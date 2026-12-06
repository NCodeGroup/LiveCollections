# Architecture

How NCode.LiveCollections is built. [assurance-case.md](assurance-case.md) explains why the design meets its security
requirements.

## Components

```mermaid
flowchart LR
    App[Application] -->|AddLiveCollections| DI[Service collection]
    DI --> DSF[DefaultCollectionDataSourceFactory]
    DI --> PF[DefaultCollectionProviderFactory]
    DSF --> Static[StaticCollectionDataSource]
    DSF --> Observable[ObservableCollectionDataSource]
    DSF --> Mutable[MutableCollectionDataSource]
    DSF --> ChangeToken[ChangeTokenCollectionDataSource]
    DSF --> Composite[CompositeCollectionDataSource]
    DSF --> Polling[PeriodicPollingCollectionDataSource]
    Static & Observable & Mutable & ChangeToken & Composite & Polling -->|Transform, SelectItems, WhereItems, ConcatSources, Debounce| Derived[Derived data source]
    PF --> Provider[CollectionProvider]
    Static & Observable & Mutable & ChangeToken & Composite & Polling & Derived -->|items and change token| Provider
    Provider -->|Collection, GetChangeToken, OnChange, WatchAsync| App
```

| Component | Role |
| --- | --- |
| `NCode.LiveCollections.Abstractions` | The contracts: `ICollectionDataSource<T>`, `IDisposableCollectionDataSource<T>`, `IMutableCollectionDataSource<T>`, `IRefreshableCollectionDataSource<T>`, `ICollectionProvider<TItem, TCollection>`, `ISupportChangeToken`, the two factory interfaces with their options types, and the periodic polling delegates and results. |
| `NCode.LiveCollections` | The default implementations of those contracts and their dependency injection registration. |
| `StaticCollectionDataSource<T>` | A data source over a collection that never changes; its change token never signals. |
| `ObservableCollectionDataSource<T>` | A data source over an `ObservableCollection<T>`, whose change token signals when items are added, removed, replaced or moved, or the collection is cleared. |
| `MutableCollectionDataSource<T>` | Holds an immutable snapshot of items your code replaces, updates, adds or removes from any thread, and signals once per call that changes them. |
| `ChangeTokenCollectionDataSource<T>` | Loads its items from a function on the first read and reloads them each time its producer's change token signals; a failed reload keeps the last items and goes to an optional handler. |
| `CompositeCollectionDataSource<T>` | Aggregates several data sources into one collection, with one change token that signals when any of them changes. |
| `PeriodicPollingCollectionDataSource<TItem, TState>` | Refreshes its collection on an interval from a delegate, such as a call to an API, a database or a file, and signals a change only when the refresh reports one; a delegate handles refresh errors; its timer ticks on a `TimeProvider`, the system clock by default; with `MaxBackoffDelay` set in its options, a failed refresh backs off exponentially, with jitter, up to that cap. |
| `RefreshCollectionResults.ChangedIfDifferent` | Compares a poll's items with the current ones, so a refresh that finds the same items in the same order reports no change. |
| `Transform`, `SelectItems`, `WhereItems` and `ConcatSources` | Extension members on `ICollectionDataSource<T>` that derive a live data source from any data source or provider: they reshape the whole collection, map or filter each item, or concatenate sources, rebuild once per signal of their source, and own it unless `owns` is `false`. |
| `Debounce` | An extension member on `ICollectionDataSource<T>` that signals once after its source has been quiet for a period, timed on a `TimeProvider`, and hands out the source's latest snapshot. |
| `CollectionProvider<TItem, TCollection>` | Builds its collection from its data sources with a factory delegate, lazily, and rebuilds it when their change tokens signal. |
| `WaitForChangeAsync`, `OnChange`, `WatchAsync` and `WatchDiffsAsync` | Consumer helpers: wait for the next change of any data source, provider or `ISupportChangeToken`, call a callback on each change, or yield the latest collection, or the items each change added and removed, for `await foreach`. |
| `CollectionDiff` and `CollectionDiff<T>` | Compute the items one collection adds to and removes from another, counting duplicates and ignoring order. |
| `DefaultCollectionDataSourceFactory` and `DefaultCollectionProviderFactory` | Create the data sources and providers above, behind `ICollectionDataSourceFactory` and `ICollectionProviderFactory`. |
| `AddLiveCollections()` | Registers both factories and `TimeProvider.System`, unless a `TimeProvider` is registered, as singletons in an `IServiceCollection`. |
| `AddCollectionProvider()` and `AddKeyedCollectionProvider()` | Register a collection provider that a factory delegate builds as a singleton, optionally under a key, adding the factories when they are missing; the container disposes it. |
| `LiveCollectionsTelemetry` | Names the meter and activity source, `NCode.LiveCollections`, to which providers and polling sources record their rebuild and refresh durations and spans when they have an `IMeterFactory`; [metrics.md](metrics.md) lists each. |

## Design Rules

- Decisions the design rests on are recorded in [decisions/](decisions/README.md).
- Warnings are errors ([ADR-0100](decisions/project-template/0100-warnings-are-errors-in-every-project.md)), and
  disallowed APIs are banned at build time
  ([ADR-0102](decisions/project-template/0102-disallowed-apis-are-banned-at-build-time.md)).
- The public API is tracked and evolves compatibly
  ([ADR-0131](decisions/project-template/0131-public-api-is-tracked-and-evolves-compatibly.md)), and each package is
  validated against the last published package
  ([ADR-0147](decisions/project-template/0147-packages-are-validated-against-the-last-published-package.md)).

## Build and Release

CI runs the project's commands on every pull request
(`.github/workflows/ci.yml`). Each release is tagged and published as its pull request merges, as
[ADR-0016](decisions/project-template/0016-releases-are-tagged-and-published-when-their-pull-request-merges.md)
and [ADR-1000](decisions/1000-each-release-is-tagged-and-published-as-its-pull-request-merges.md) record.
`publish.yml` tests and packs the tagged commit, pushes to nuget.org through trusted publishing from the
`nuget` environment, which takes release tags only, and calls `release-provenance.yml` and `raise-baseline.yml`
([ADR-0137](decisions/project-template/0137-the-release-workflow-starts-package-publishing.md),
[ADR-0151](decisions/project-template/0151-release-follow-ups-are-jobs-publish-calls.md),
[ADR-1001](decisions/1001-packages-are-published-through-the-templates-publish-workflow-and-trusted-publishing.md)).
