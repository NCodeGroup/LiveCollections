# 1009. owns decides who disposes a data source or its items

- **Status:** Superseded by 1027 (amended by 1018, 1021, 1022, 1023)
- **Date:** 2026-12-04
- **Deciders:** @polewskm (maintainer)

## Context

A data source can hold a timer, an event subscription or disposable items. It reaches a provider either made for that
provider or resolved from a DI container, which disposes what it resolved.

## Decision

- A provider's single-source constructors default `owns` to `true` and dispose that source in `DisposeAsync`
  (`DisposeAsync_DisposesOwnedDataSource`, `DisposeAsync_DoesNotDisposeUnownedDataSource`).
- Its several-source constructors default `owns` to `false`, since such sources usually come from DI. The provider
  disposes each source only when `owns` is `true`
  (`DisposeAsync_DisposesOwnedDataSourcesInComposite`).
- `additionalChangeTokenProducers` are never disposed.
- `CompositeCollectionDataSource<T>.Owns` is an `init` property, `false` by default (`Owns_DefaultsToFalse`).
- On `StaticCollectionDataSource<T>` and `ObservableCollectionDataSource<T>`, `owns` (default `true`) means the items:
  `Dispose` disposes each item when the items are `IDisposable` (`Dispose_DisposesOwnedItems`,
  `Dispose_DoesNotDisposeUnownedItems` in both test files).
- `PeriodicPollingCollectionDataSource` owns neither its state nor its items. `DisposeAsync` cancels the refresh's token,
  awaits the polling task and empties the collection (`DisposeAsync_StopsPeriodicPolling`,
  `DisposeAsync_CancelsRefreshDelegate`, `DisposeAsync_ClearsCollection`).
- The `AsDataSource()` adapter is not disposable (`Adapter_DoesNotImplementIDisposable`), so the provider it wraps stays
  its caller's to dispose.
- The factory defaults match: `Create` with one source `true`, with several `false`; `CreateStatic` and
  `CreateObservable` `true`; `CreateComposite` `false`.
- Disposal is idempotent (`DisposeAsync_IsIdempotent`, `Dispose_IsIdempotent`).

## Options considered

- The provider always disposes its sources. Rejected: a DI-resolved source would be disposed twice.
- The provider never disposes them. Rejected: a polling source made for one provider would poll after the provider is
  gone.
- Reference counting. Rejected: the cost buys nothing a flag doesn't.
- An `owns` flag whose default follows how sources usually arrive (chosen).

## Consequences

- `owns` means the data sources on a provider or composite and the items on a static or observable source.
- After disposal, `Collection` throws `ObjectDisposedException`, except on the static source
  (`Dispose_CollectionStillAccessible_AfterDispose`). [ADR-1018](1018-an-owning-static-or-observable-source-disposes-each-item-that-implements-idisposable-at-run-time.md)
  reverses this exception and replaces that test with `Dispose_CollectionThrowsObjectDisposedException_AfterDispose`.

## References

- [BaseCollectionProvider.cs](../../src/NCode.LiveCollections/BaseCollectionProvider.cs)
- [StaticCollectionDataSource.cs](../../src/NCode.LiveCollections/DataSources/StaticCollectionDataSource.cs)
- [ObservableCollectionDataSource.cs](../../src/NCode.LiveCollections/DataSources/ObservableCollectionDataSource.cs)
- [CompositeCollectionDataSource.cs](../../src/NCode.LiveCollections/DataSources/CompositeCollectionDataSource.cs)
- [PeriodicPollingCollectionDataSource.cs](../../src/NCode.LiveCollections/DataSources/PeriodicPollingCollectionDataSource.cs)
- [DefaultCollectionProviderFactory.cs](../../src/NCode.LiveCollections/DefaultCollectionProviderFactory.cs)
- [DefaultCollectionDataSourceFactory.cs](../../src/NCode.LiveCollections/DefaultCollectionDataSourceFactory.cs)
- [BaseCollectionProviderTests.cs](../../tests/NCode.LiveCollections.Tests/BaseCollectionProviderTests.cs)
- [StaticCollectionDataSourceTests.cs](../../tests/NCode.LiveCollections.Tests/DataSources/StaticCollectionDataSourceTests.cs)
- [ObservableCollectionDataSourceTests.cs](../../tests/NCode.LiveCollections.Tests/DataSources/ObservableCollectionDataSourceTests.cs)
- [CompositeCollectionDataSourceTests.cs](../../tests/NCode.LiveCollections.Tests/DataSources/CompositeCollectionDataSourceTests.cs)
- [PeriodicPollingCollectionDataSourceTests.cs](../../tests/NCode.LiveCollections.Tests/DataSources/PeriodicPollingCollectionDataSourceTests.cs)
- [CollectionDataSourceAdapterTests.cs](https://github.com/NCodeGroup/LiveCollections/blob/v3.0.1/tests/NCode.LiveCollections.Tests/DataSources/CollectionDataSourceAdapterTests.cs)
- [ADR-1008](1008-data-comes-from-static-observable-composite-and-periodic-polling-sources.md): Data comes from static,
  observable, composite and periodic polling sources
- [#52](https://github.com/NCodeGroup/Collections.Providers/issues/52)
