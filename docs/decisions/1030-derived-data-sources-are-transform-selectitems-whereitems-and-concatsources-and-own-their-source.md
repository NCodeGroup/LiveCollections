# 1030. Derived data sources are Transform, SelectItems, WhereItems and ConcatSources, and own their source

- **Status:** Accepted
- **Date:** 2026-12-05
- **Deciders:** @polewskm (maintainer)
- **Amends:** 1008

## Context

A consumer that wants a live collection derived from another, such as the enabled entries of a list or the names of its
items, subclasses a provider or writes its own `ICollectionDataSource<T>` and its change token. The sources of
[ADR-1008](1008-data-comes-from-static-observable-composite-and-periodic-polling-sources.md) combine other sources
but never transform one. [#97](https://github.com/NCodeGroup/LiveCollections/issues/97) asks for a way to derive a live
source without a provider subclass.

The obvious names are `Select`, `Where` and `Concat` on `ICollectionDataSource<T>`. They are a poor fit for two
reasons. On a type that is both an `IEnumerable<T>` and a data source, as a collection provider can be, they are
ambiguous with LINQ's methods (CS0121). And they read as cheap LINQ views, while each result is a disposable source
that owns its input.

The shape it builds on is settled. Every collection provider is a data source, so one receiver reaches every provider
([ADR-1023](1023-every-collection-provider-is-a-data-source-asdatasource-is-removed-and-the-breaking-stories-ship-together-as-4-0-0.md)).
One internal cached rebuild serves every provider and data source
([ADR-1021](1021-one-internal-change-signal-and-one-internal-cached-rebuild-serve-every-provider-and-data-source.md)).
A consumer's change-callback exception never reaches the source that signalled
([ADR-1016](1016-an-exception-from-a-consumers-change-callback-never-reaches-the-source-that-signalled.md)). A public
method rejects a `null` argument it cannot use
([ADR-1017](1017-a-public-constructor-or-factory-method-rejects-a-null-argument-it-cannot-use.md)). Every source is
`IDisposable` and `IAsyncDisposable`, and `Dispose` never waits
([ADR-1022](1022-providers-and-built-in-data-sources-are-both-idisposable-and-iasyncdisposable-and-dispose-never-waits.md)).
An overloaded method has no optional parameter
([ADR-1024](1024-collectionprovider-and-the-factories-take-every-option-through-one-sealed-options-type-per-kind.md)).
Every source hands out a snapshot that is safe to read from any thread
([ADR-1025](1025-every-built-in-source-and-provider-hands-out-a-snapshot-that-is-safe-to-read-from-any-thread.md)).
`owns` means the data sources a provider or composite is given, and it defaults to `true`
([ADR-1027](1027-owns-means-the-data-sources-a-provider-or-composite-is-given-and-defaults-to-true-and-disposeitems-disposes-a-sources-items.md)).

## Decision

- The operators are extension members in a C# 14 `extension(ICollectionDataSource<T> source)` block of
  `public static class CollectionDataSourceTransformExtensions` in the namespace `NCode.LiveCollections`:
  - `Transform<TResult>(Func<IEnumerable<T>, IEnumerable<TResult>> transform)` derives a source from the whole
    collection.
  - `SelectItems<TResult>(Func<T, TResult> selector)` maps each item.
  - `WhereItems(Func<T, bool> predicate)` keeps the items that match.
  - `ConcatSources(IEnumerable<ICollectionDataSource<T>> others)` concatenates the receiver and `others`.
- Each operator has a second overload with a trailing `bool owns`. The overload without it passes `true`, as
  ADR-1027 decides, and no parameter is optional, as ADR-1024 decides. A `null` argument throws
  `ArgumentNullException`, as ADR-1017 decides.
- Each operator returns `IDisposableCollectionDataSource<TResult>`, or `IDisposableCollectionDataSource<T>` for
  `WhereItems` and `ConcatSources`, as every factory method does under ADR-1022.
- `Transform`, `SelectItems` and `WhereItems` build on `ChangeSignalingCache<TValue>` in
  [ChangeSignalingCache.cs](../../src/NCode.LiveCollections/ChangeSignalingCache.cs), as ADR-1021 decides. The first
  read builds, and each signal of the source rebuilds once, under the derived source's lock on the signalling thread.
  The result is enumerated once into an `ImmutableArray<TResult>` snapshot, as ADR-1025 decides. A delegate that throws
  on the first read throws to the reader. A delegate that throws on a rebuild leaves the last result and the token as
  they were, and the source that signalled drops the exception, as ADR-1016 decides.
- `ConcatSources` builds the composite that `CreateComposite` builds, over the receiver and then `others` in order. It
  signals when any of its sources does and concatenates their snapshots in that order, as ADR-1025 decides. The type is
  [CompositeCollectionDataSource.cs](../../src/NCode.LiveCollections/DataSources/CompositeCollectionDataSource.cs).
- With `owns` `true`, a derived source disposes its source, and `ConcatSources` disposes each of its sources, through
  `Dispose` or `DisposeAsync`. Disposing the last link of a chain such as `source.WhereItems(...).SelectItems(...)`
  disposes the whole chain. A caller passes `owns: false` for a source that a container or the caller still uses.
- The operators have no factory members. A derived source is made from a source the caller holds and needs nothing from
  the container, so the extension members are its entry point, and a factory member would only forward to them.
- Adding the extension members is additive. The type is not part of any interface, so no implementer breaks.

## Options considered

- `Select`, `Where` and `Concat` as the names. Rejected: they are ambiguous with LINQ (CS0121) on a type that is both an
  `IEnumerable<T>` and a data source, and they hide that the result is a disposable source that owns its input.
- Returning the concrete class. Rejected: the return type of the factories is the disposal contract, and the operators
  match it.
- A source that does not own its input by default. Rejected: ADR-1027 gives `owns` one default, and a second default
  for these operators would make the meaning of `owns` depend on the method.

## Consequences

- Chains stay live and dispose as one.
- A selector or predicate that throws on a rebuild keeps the last result and says nothing, because the source that
  signalled drops the exception.
- Each rebuild copies the result into a new array.
- A caller that shares a source between chains passes `owns: false`, or the first chain to dispose takes the source
  with it.

## References

- [ChangeSignalingCache.cs](../../src/NCode.LiveCollections/ChangeSignalingCache.cs)
- [CompositeCollectionDataSource.cs](../../src/NCode.LiveCollections/DataSources/CompositeCollectionDataSource.cs)
- [ADR-1008](1008-data-comes-from-static-observable-composite-and-periodic-polling-sources.md): Data comes from static,
  observable, composite and periodic polling sources
- [ADR-1016](1016-an-exception-from-a-consumers-change-callback-never-reaches-the-source-that-signalled.md): An
  exception from a consumer's change callback never reaches the source that signalled
- [ADR-1017](1017-a-public-constructor-or-factory-method-rejects-a-null-argument-it-cannot-use.md): A public constructor
  or factory method rejects a null argument it cannot use
- [ADR-1021](1021-one-internal-change-signal-and-one-internal-cached-rebuild-serve-every-provider-and-data-source.md):
  One internal change signal and one internal cached rebuild serve every provider and data source, and a provider
  subscribes to its sources directly
- [ADR-1022](1022-providers-and-built-in-data-sources-are-both-idisposable-and-iasyncdisposable-and-dispose-never-waits.md):
  Providers and built-in data sources are both `IDisposable` and `IAsyncDisposable`, and `Dispose` never waits
- [ADR-1023](1023-every-collection-provider-is-a-data-source-asdatasource-is-removed-and-the-breaking-stories-ship-together-as-4-0-0.md):
  Every collection provider is a data source, `AsDataSource()` is removed, and the breaking stories ship together as
  4.0.0
- [ADR-1024](1024-collectionprovider-and-the-factories-take-every-option-through-one-sealed-options-type-per-kind.md):
  `CollectionProvider` and the factories take every option through one sealed options type per kind
- [ADR-1025](1025-every-built-in-source-and-provider-hands-out-a-snapshot-that-is-safe-to-read-from-any-thread.md):
  Every built-in source and provider hands out a snapshot that is safe to read from any thread
- [ADR-1027](1027-owns-means-the-data-sources-a-provider-or-composite-is-given-and-defaults-to-true-and-disposeitems-disposes-a-sources-items.md):
  `owns` means the data sources a provider or composite is given and defaults to `true`, and `disposeItems` disposes a
  source's items
- [#97](https://github.com/NCodeGroup/LiveCollections/issues/97)
