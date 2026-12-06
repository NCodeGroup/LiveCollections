# 1007. A provider rebuilds its collection when any change token it aggregates signals

- **Status:** Accepted (amended by 1021, 1024, 1039)
- **Date:** 2026-12-04
- **Deciders:** @polewskm (maintainer)

## Context

A consumer wants one collection, built from several sources, that stays current. A source reports change through
`ISupportChangeToken.GetChangeToken()`, which returns an `IChangeToken` from Microsoft.Extensions.Primitives. A token
signals once, and the caller asks for a fresh one.

## Decision

- A `BaseCollectionProvider<TItem, TCollection>`'s change-token producers are its data sources, plus the
  `additionalChangeTokenProducers` its constructors take.
- It subscribes to each producer with `ChangeToken.OnChange(producer.GetChangeToken, HandleChange)` on the first read of
  `Collection` or the first call of `GetChangeToken()`, never in the constructor.
- On any signal it replaces its own token and, only when its collection is already built, calls `CreateCollection` with
  the data source's whole `Collection`: a full rebuild, never a diff. A collection never read is built on its first read
  (`Collection_NotRefreshed_WhenOnlyChangeTokenWasAccessed`).
- It cancels the old token after the rebuild, so a callback on it reads the rebuilt collection
  (`ChangeToken_CallbackIsInvoked_WhenDataSourceChanges`, `Collection_RefreshesAutomatically_WhenDataSourceChanges`,
  `CreateCollection_CalledAgain_WhenDataSourceChanges`).
- A consumer calls `GetChangeToken()` again after each signal (`GetChangeToken_ReturnsNewToken_AfterChange`).
- `CompositeCollectionDataSource<T>` aggregates the same way, building its collection with `CombineFunc`, which
  concatenates in source order by default (`CombineFunc_DefaultsConcatenation`).

## Options considered

- Per-item change notifications applied to the collection. Rejected: every source would have to report item changes, and
  `CreateCollection` builds any `TCollection` from the items.
- Subscribing and building in the constructor. Rejected: a provider never read still pays for both.
- Events or `IObservable<T>`. Rejected: `IChangeToken` is the Microsoft.Extensions convention, and
  `ChangeToken.OnChange` re-subscribes after each signal.
- Change tokens and a full rebuild (chosen).

## Consequences

- Each signal costs one full `CreateCollection`.
- A burst of N edits to an `ObservableCollection<T>` makes N signals (`ChangeNotification_WorksWithMultipleRapidChanges`)
  and N rebuilds.
- An extra producer, such as a configuration reload token, forces a rebuild
  (`AdditionalChangeTokenProducer_TriggersRefresh_WhenItChanges`).
- `CreateCollection` returns a separate instance each time.
- ADR-1008 to ADR-1011 record the kinds of data source, who disposes what, the polling callbacks and the concurrency
  guarantees.

## References

- [#52](https://github.com/NCodeGroup/Collections.Providers/issues/52)
- [BaseCollectionProvider.cs](../../src/NCode.LiveCollections/BaseCollectionProvider.cs),
  [CompositeCollectionDataSource.cs](../../src/NCode.LiveCollections/DataSources/CompositeCollectionDataSource.cs),
  [ISupportChangeToken.cs](../../src/NCode.LiveCollections.Abstractions/ISupportChangeToken.cs)
- [BaseCollectionProviderTests.cs](../../tests/NCode.LiveCollections.Tests/BaseCollectionProviderTests.cs),
  [CompositeCollectionDataSourceTests.cs](../../tests/NCode.LiveCollections.Tests/DataSources/CompositeCollectionDataSourceTests.cs),
  [ObservableCollectionDataSourceTests.cs](../../tests/NCode.LiveCollections.Tests/DataSources/ObservableCollectionDataSourceTests.cs)
