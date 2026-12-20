# 1021. One internal change signal and one internal cached rebuild serve every provider and data source, and a provider subscribes to its sources directly

- **Status:** Accepted (amends 1007, 1009, 1011)
- **Date:** 2026-12-05
- **Deciders:** @polewskm (maintainer)

## Context

[ADR-1011](1011-reads-take-no-lock-and-rebuilds-run-one-at-a-time-under-the-providers-lock.md) describes one pattern: reads
take no lock, a rebuild runs under the lock, and the old token is cancelled after the lock is released. Four classes
carried their own copy of it. `BaseCollectionProvider<TItem, TCollection>` and `CompositeCollectionDataSource<T>`
matched almost line for line, and the observable and polling sources repeated the token half. The copies had drifted,
so the provider's rebuild had no `try`/`finally` where the composite's had one, and the polling source cancelled with
`CancelAsync` where the others used `Cancel`. A provider over several sources also wrapped them in an internal
composite, so each signal passed through two locks, two token swaps and two caches.

## Decision

- `ChangeSignal` owns the token source behind a change token. It hands out the current token, swaps it for a new one
  only when a consumer holds the old one, and returns the old source for the caller to cancel after its lock is
  released. `ChangeSignal.CancelAndDispose` cancels with `Cancel`, drops the `AggregateException` of consumer callbacks
  ([ADR-1016](1016-an-exception-from-a-consumers-change-callback-never-reaches-the-source-that-signalled.md),
  [ADR-1019](1019-the-observable-source-the-composite-and-the-provider-drop-a-consumers-callback-exception.md)) and
  disposes the source. All four classes use it.
- `ChangeSignalingCache<TValue>` owns the lock, the disposed flag, the cached value, the subscriptions and the rebuild.
  The provider and the composite use it. A value type is cached by reference in a holder, so "built" differs from
  `default`.
- Both types are `internal`, and the public API is unchanged.
- A provider over several sources subscribes to each source directly and concatenates their collections in source
  order, instead of wrapping them in an internal composite. A signal swaps the provider's token once.
- `owns` keeps its meaning ([ADR-1009](1009-owns-decides-who-disposes-a-data-source-or-its-items.md)): a provider
  built with several sources and `owns` set to `true` disposes each source, and one with `owns` set to `false` disposes
  none.
- The change is not a breaking change, and ships as a patch release. No signature changes, and a consumer sees the
  same collection, the same token, the same single `CreateCollection` call per signal and the same disposal, so no
  departure from the template's ADR-0136 deprecate-then-remove rule is recorded here.

## Options considered

- Keeping the four copies. Rejected: every fix must be made four times, as
  [#107](https://github.com/NCodeGroup/LiveCollections/issues/107),
  [#112](https://github.com/NCodeGroup/LiveCollections/issues/112) and
  [#113](https://github.com/NCodeGroup/LiveCollections/issues/113) showed.
- Keeping the internal composite under a provider over several sources. Rejected: it adds a lock, a token swap and a
  cache to each signal for no behavior a consumer can see.
- Making the shared types public. Rejected: nothing outside the library needs them.

## Consequences

- A fix to the signalling pattern is made once.
- The polling source renews its token only when a consumer holds one, as the others do, and cancels with `Cancel`.
  Consumers' callbacks run on the polling thread either way.

## References

- [ChangeSignal.cs](../../src/NCode.LiveCollections/ChangeSignal.cs)
- [ChangeSignalingCache.cs](../../src/NCode.LiveCollections/ChangeSignalingCache.cs)
- [ChangeSignalTests.cs](../../tests/NCode.LiveCollections.Tests/ChangeSignalTests.cs)
- [ChangeSignalingCacheTests.cs](../../tests/NCode.LiveCollections.Tests/ChangeSignalingCacheTests.cs)
- [ADR-1007](1007-a-provider-rebuilds-its-collection-when-any-change-token-it-aggregates-signals.md): A provider
  rebuilds its collection when any change token it aggregates signals
- [ADR-1009](1009-owns-decides-who-disposes-a-data-source-or-its-items.md): owns decides who disposes a data source or
  its items
- [ADR-1011](1011-reads-take-no-lock-and-rebuilds-run-one-at-a-time-under-the-providers-lock.md): Reads take no lock,
  and rebuilds run one at a time under the provider's lock
- [#114](https://github.com/NCodeGroup/LiveCollections/issues/114)
