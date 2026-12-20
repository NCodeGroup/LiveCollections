# 1023. Every collection provider is a data source, `AsDataSource()` is removed, and the breaking stories ship together as 4.0.0

- **Status:** Accepted (amends 1008, 1009, 1017)
- **Date:** 2026-12-05
- **Deciders:** @polewskm (maintainer)

## Context

The library had two ways to feed one provider into another, and neither worked through the interface the factories
return for every collection type:

- `AsDataSource()` extended only `ICollectionProvider<TItem, IEnumerable<TItem>>`. A provider of `List<T>` reached it
  through covariance, which doesn't apply to value types, so a provider of `ImmutableArray<T>`, or of any other struct
  collection, couldn't call it (CS1929).
- `BaseCollectionProvider<TItem, TCollection>` was already an `ICollectionDataSource<TItem>`, but
  `ICollectionProvider<TItem, TCollection>` wasn't. The factories return the interface, so callers didn't see it, and the
  internal `CollectionDataSourceAdapter<TItem>` existed only to bridge that gap.

Because the concrete provider implemented both interfaces, an extension member defined on both of them was ambiguous
(CS0121) on a variable of the concrete type. The extension members planned in
[#94](https://github.com/NCodeGroup/LiveCollections/issues/94) would each have needed an extra overload on
`BaseCollectionProvider`.

ADR-1009 decided that the `AsDataSource()` adapter disposes nothing, so an outer provider that owned the adapter left
the inner provider to its caller. Without the adapter, an owning outer provider is given the inner provider itself, so
this record decides what `owns: true` does to it.

[#115](https://github.com/NCodeGroup/LiveCollections/issues/115) shipped alone as 3.0.0. The epic
[#105](https://github.com/NCodeGroup/LiveCollections/issues/105) still has breaking stories: this one,
[#117](https://github.com/NCodeGroup/LiveCollections/issues/117),
[#118](https://github.com/NCodeGroup/LiveCollections/issues/118),
[#120](https://github.com/NCodeGroup/LiveCollections/issues/120) and
[#121](https://github.com/NCodeGroup/LiveCollections/issues/121).

## Decision

- `ICollectionProvider<out TItem, out TCollection>` extends `IDisposableCollectionDataSource<TItem>`, which is
  `ICollectionDataSource<TItem>`, `ISupportChangeToken`, `IDisposable` and `IAsyncDisposable`. Every provider, whatever
  its collection type, is a data source through the interface the factories return, and passes straight to another
  provider or a composite. Its own `Collection` is declared `new TCollection Collection { get; }`;
  `ICollectionDataSource<TItem>.Collection` returns the same items.
- The interface has no default implementation of `ICollectionDataSource<TItem>.Collection`, because the Abstractions
  assembly holds contracts only. `BaseCollectionProvider` implements it explicitly, as it did, and no longer lists
  `ICollectionDataSource<TItem>` itself, since the provider interface brings it.
- `AsDataSource()`, its `CollectionProviderExtensions` class and the internal `CollectionDataSourceAdapter<TItem>` are
  removed. This amends ADR-1008, which named the adapter as one way a provider is a source, and ADR-1017, which named
  `AsDataSource` among the members that reject `null`.
- `owns` keeps one meaning. An owning provider or composite disposes each data source it owns, an inner provider
  included, through `Dispose()` or `DisposeAsync()` as ADR-1022 says. This amends ADR-1009's line on the adapter. A
  caller keeps an inner provider's lifetime its own:
  - by passing `owns: false` to the outer provider, which then disposes none of its sources; or
  - when the outer provider owns its other sources, by wrapping the inner provider in a composite that doesn't own it,
    `CreateComposite([inner], owns: false)`, and giving the outer provider that composite.
- The remaining breaking stories, [#116](https://github.com/NCodeGroup/LiveCollections/issues/116),
  [#117](https://github.com/NCodeGroup/LiveCollections/issues/117),
  [#118](https://github.com/NCodeGroup/LiveCollections/issues/118),
  [#120](https://github.com/NCodeGroup/LiveCollections/issues/120) and
  [#121](https://github.com/NCodeGroup/LiveCollections/issues/121), release together as one major, 4.0.0. This is the
  maintainer's decision of 2026-12-05, recorded in the epic [#105](https://github.com/NCodeGroup/LiveCollections/issues/105):
  - This story is the first of them to land, so it sets `version.json`'s `version` to 4.0.0.
  - Each of them lands with no `Release:` line, so no merge tags a release, and its changelog entries wait in
    `changelog.d/`. The last of them to land carries `Release: 4.0.0`, and that release's notes collect every entry file
    since v3.0.1.
  - No other release ships from `main` between this story's merge and 4.0.0.
- These changes are breaking, so they ship in 4.0.0, and they depart from the template's ADR-0136 deprecate-then-remove
  rule, as ADR-1002 did for 2.0.0 and ADR-1022 did for 3.0.0:
  - A class that implements `ICollectionProvider<TItem, TCollection>` itself must add
    `ICollectionDataSource<TItem>.Collection`. An interface member can't be marked `[Obsolete]` for its implementers.
  - `AsDataSource()` is removed with no `[Obsolete]` 3.x release first: a 3.x release would have to ship while 4.0.0's
    stories wait, which the bullet above rules out, and the replacement is to pass the provider itself.
  - An outer provider that owns an inner provider disposes it, where the adapter left it open.
  - The intended break against the 2.0.0 package validation baseline, the removed `CollectionProviderExtensions`, is
    recorded in `src/NCode.LiveCollections/CompatibilitySuppressions.xml`. Package validation reports nothing for
    `ICollectionProvider<TItem, TCollection>` gaining a base interface, as it reported nothing when 3.0.0 added
    `IDisposable` to it, so the Abstractions package's `CompatibilitySuppressions.xml` is unchanged.

## Options considered

- Keeping the adapter and making `AsDataSource()` generic over `TCollection`. Rejected: it works for struct
  collections, but a provider is a data source already, so the adapter adds a wrapper, an allocation and a second
  extension surface, and an extension on both interfaces stays ambiguous on `BaseCollectionProvider`.
- A default implementation of `ICollectionDataSource<TItem>.Collection` on `ICollectionProvider`. Rejected: the
  Abstractions assembly holds contracts only, and a class that implements the interface itself is rare, so the break
  costs little.
- A public non-owning wrapper type for an inner provider. Rejected: a composite that doesn't own its sources already
  does that, with no new API.
- `owns: true` skipping a source that is a provider. Rejected: `owns` would mean one thing for providers and another for
  every other source, and a provider made only to feed another one would leak.

## Consequences

- A provider of any collection type, `ImmutableArray<T>` included, feeds another provider through the interface, and the
  outer provider rebuilds when the inner one signals.
- An extension member defined on `ICollectionDataSource<T>` alone reaches every provider, so #94's extension members need
  no overload on `BaseCollectionProvider`.
- An owning outer provider disposes its inner provider and, through it, the sources the inner provider owns.
- `main` carries version 4.0.0 from this merge until the 4.0.0 release, and ships no release before it.

## References

- [ICollectionProvider.cs](../../src/NCode.LiveCollections.Abstractions/ICollectionProvider.cs)
- [BaseCollectionProvider.cs](../../src/NCode.LiveCollections/BaseCollectionProvider.cs)
- [DefaultCollectionProviderFactoryTests.cs](../../tests/NCode.LiveCollections.Tests/DefaultCollectionProviderFactoryTests.cs)
- [Combine data sources](../site/guides/combine-data-sources.mdx)
- [Own and dispose](../site/guides/own-and-dispose.mdx)
- [ADR-1002](1002-version-2-targets-only-supported-lts-and-renames-the-polling-delegates.md): Version 2 targets only a
  supported LTS and renames the polling delegates
- [ADR-1008](1008-data-comes-from-static-observable-composite-and-periodic-polling-sources.md): Data comes from static,
  observable, composite and periodic polling sources
- [ADR-1009](1009-owns-decides-who-disposes-a-data-source-or-its-items.md): owns decides who disposes a data source or
  its items
- [ADR-1017](1017-a-public-constructor-or-factory-method-rejects-a-null-argument-it-cannot-use.md): A public constructor
  or factory method rejects a null argument it cannot use
- [ADR-1022](1022-providers-and-built-in-data-sources-are-both-idisposable-and-iasyncdisposable-and-dispose-never-waits.md):
  Providers and built-in data sources are both `IDisposable` and `IAsyncDisposable`, and `Dispose` never waits
- [#116](https://github.com/NCodeGroup/LiveCollections/issues/116)
