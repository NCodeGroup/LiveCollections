# 1008. Data comes from static, observable, composite and periodic polling sources

- **Status:** Accepted (amended by 1023, 1025, 1028, 1029, 1030, 1031)
- **Date:** 2026-12-04
- **Deciders:** @polewskm (maintainer)

## Context

Data arrives fixed, pushed in-process, from several sources, or only by asking a remote system. One
`ICollectionDataSource<T>` contract, a `Collection` plus `GetChangeToken()`, serves a provider all of them.

## Decision

- `StaticCollectionDataSource<T>` copies the items into a list at construction
  (`Constructor_CapturesSnapshot_DoesNotReflectSourceChanges`) and returns `NullChangeToken.Singleton`, which never
  signals (`GetChangeToken_ReturnsNullChangeToken`).
- `ObservableCollectionDataSource<T>` returns the `ObservableCollection<T>` itself, not a copy
  (`Collection_ReturnsUnderlyingObservableCollection`, `Collection_ReflectsChangesToUnderlyingCollection`), and signals
  on every `CollectionChanged` event (`ChangeToken_SignalsChange_WhenItemAdded` to
  `ChangeToken_SignalsChange_WhenCollectionCleared`).
- `CompositeCollectionDataSource<T>` combines sources with `CombineFunc` (`CombineFunc_CanBeCustomized_ToDistinct`) and
  signals when any source or extra producer signals (`ChangeToken_SignalsChange_WhenAnyDataSourceChanges`).
- `PeriodicPollingCollectionDataSource<TItem, TState>` serves its `initialCollection` until a refresh callback reports a
  change (`Collection_ReturnsInitialCollection_BeforeFirstRefresh`,
  `PeriodicRefresh_UpdatesCollection_WhenRefreshReturnsChanged`).
- A provider is itself a data source, since `BaseCollectionProvider` implements `ICollectionDataSource<TItem>`
  (`ICollectionDataSource_Collection_ReturnsItemsFromDataSource`), and `AsDataSource()` in `CollectionProviderExtensions`
  wraps an `ICollectionProvider<TItem, IEnumerable<TItem>>`
  (`Adapter_WithRealProvider_ChangeTokenSignals_WhenProviderChanges`).
- `ICollectionDataSourceFactory` creates each kind (`CreateStatic`, `CreateObservable`, `CreateComposite`,
  `CreatePeriodicPolling`), and `AddLiveCollections()` registers `DefaultCollectionDataSourceFactory` as a singleton.
- Any other source implements `ICollectionDataSource<T>`.

## Options considered

- One general source driven by a callback. Rejected: push and pull sources differ in who starts a change.
- Push sources only. Rejected: a REST API or database offers nothing to subscribe to.
- The four kinds plus composition (chosen).

## Consequences

- The observable source adds no lock around the `ObservableCollection<T>`, which isn't thread-safe, and hands it out
  live (`Collection_IsMutable_CanBeModifiedDirectly`).
- The composite's default `CombineFunc` returns a deferred query that reads each source when enumerated.
- A provider's collection factory copies the items, such as `items => items.ToList()` in `ReadmeSamplesTests.cs`, to hold
  a snapshot.
- [ADR-1007](1007-a-provider-rebuilds-its-collection-when-any-change-token-it-aggregates-signals.md) records how changes
  propagate; ADR-1010 records the polling callbacks.

## References

- [StaticCollectionDataSource.cs](../../src/NCode.LiveCollections/DataSources/StaticCollectionDataSource.cs)
- [ObservableCollectionDataSource.cs](../../src/NCode.LiveCollections/DataSources/ObservableCollectionDataSource.cs)
- [CompositeCollectionDataSource.cs](../../src/NCode.LiveCollections/DataSources/CompositeCollectionDataSource.cs)
- [PeriodicPollingCollectionDataSource.cs](../../src/NCode.LiveCollections/DataSources/PeriodicPollingCollectionDataSource.cs)
- [CollectionProviderExtensions.cs](https://github.com/NCodeGroup/LiveCollections/blob/v3.0.1/src/NCode.LiveCollections/CollectionProviderExtensions.cs)
- [DefaultCollectionDataSourceFactory.cs](../../src/NCode.LiveCollections/DefaultCollectionDataSourceFactory.cs)
- [ICollectionDataSourceFactory.cs](../../src/NCode.LiveCollections.Abstractions/ICollectionDataSourceFactory.cs)
- [StaticCollectionDataSourceTests.cs](../../tests/NCode.LiveCollections.Tests/DataSources/StaticCollectionDataSourceTests.cs)
- [ObservableCollectionDataSourceTests.cs](../../tests/NCode.LiveCollections.Tests/DataSources/ObservableCollectionDataSourceTests.cs)
- [CompositeCollectionDataSourceTests.cs](../../tests/NCode.LiveCollections.Tests/DataSources/CompositeCollectionDataSourceTests.cs)
- [PeriodicPollingCollectionDataSourceTests.cs](../../tests/NCode.LiveCollections.Tests/DataSources/PeriodicPollingCollectionDataSourceTests.cs)
- [CollectionDataSourceAdapterTests.cs](https://github.com/NCodeGroup/LiveCollections/blob/v3.0.1/tests/NCode.LiveCollections.Tests/DataSources/CollectionDataSourceAdapterTests.cs)
- [ADR-1007](1007-a-provider-rebuilds-its-collection-when-any-change-token-it-aggregates-signals.md): A provider
  rebuilds its collection when any change token it aggregates signals
- [#52](https://github.com/NCodeGroup/Collections.Providers/issues/52)
