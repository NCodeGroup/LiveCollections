# 1031. Debounce signals once after a quiet period, with its source's latest snapshot

- **Status:** Accepted (amended by 1038)
- **Date:** 2026-12-05
- **Deciders:** @polewskm (maintainer)
- **Amends:** 1008

## Context

A source that signals for each edit makes a provider rebuild once per signal. The site's "Expecting one rebuild per
burst" pitfall in [react to changes](../site/guides/react-to-changes.mdx) describes it: ten edits are ten rebuilds, and
the first nine produce collections nobody reads. A consumer that wants one rebuild per burst writes its own timer and
its own change token around a source. [#98](https://github.com/NCodeGroup/LiveCollections/issues/98) asks for an
operator that waits for a source to go quiet and signals once.

The operator needs a clock, and the project takes its clock from a `TimeProvider`, as the polling source does
([ADR-1014](1014-a-polling-sources-timer-ticks-on-an-injected-timeprovider.md)). A timer period must be from 1 ms to
4,294,967,294 ms, as the C# conventions require, so the operator checks the period it is given.

The shape it builds on is settled. One internal change signal swaps the token under a lock and cancels the old one
after the lock is released
([ADR-1021](1021-one-internal-change-signal-and-one-internal-cached-rebuild-serve-every-provider-and-data-source.md),
[ADR-1011](1011-reads-take-no-lock-and-rebuilds-run-one-at-a-time-under-the-providers-lock.md)). Every source is
`IDisposable` and `IAsyncDisposable`, and `Dispose` never waits
([ADR-1022](1022-providers-and-built-in-data-sources-are-both-idisposable-and-iasyncdisposable-and-dispose-never-waits.md)).
Every source hands out an immutable snapshot
([ADR-1025](1025-every-built-in-source-and-provider-hands-out-a-snapshot-that-is-safe-to-read-from-any-thread.md)).
`owns` means the data sources a provider or composite is given, and it defaults to `true`
([ADR-1027](1027-owns-means-the-data-sources-a-provider-or-composite-is-given-and-defaults-to-true-and-disposeitems-disposes-a-sources-items.md)).
The derived sources are extension members that own their source
([ADR-1030](1030-derived-data-sources-are-transform-selectitems-whereitems-and-concatsources-and-own-their-source.md)).

## Decision

- The operator is two extension members in a C# 14 `extension(ICollectionDataSource<T> source)` block of
  `public static class CollectionDataSourceDebounceExtensions` in the namespace `NCode.LiveCollections`:
  `Debounce(TimeSpan quietPeriod, TimeProvider timeProvider)` and
  `Debounce(TimeSpan quietPeriod, TimeProvider timeProvider, bool owns)`. Each returns
  `IDisposableCollectionDataSource<T>`. The overload without `owns` passes `true`, as ADR-1027 decides.
- A `quietPeriod` whose `TotalMilliseconds` is below 1 or above 4,294,967,294 throws `ArgumentOutOfRangeException` at
  the call, not on a timer thread later. A `null` source or `timeProvider` throws `ArgumentNullException`.
- The operator signals on the trailing edge only. Each signal of its source restarts a one-shot timer made by
  `timeProvider.CreateTimer`
  ([TimeProvider.CreateTimer](https://learn.microsoft.com/dotnet/api/system.timeprovider.createtimer), read
  2026-12-05). When `quietPeriod` passes with no further signal, the debounced source signals once. It has no maximum
  wait, so a source that never stays quiet for `quietPeriod` never signals through it. That case calls for a shorter
  period.
- When the quiet period ends, the operator reads its source's `Collection` once under its lock and caches that
  reference as its own snapshot. The snapshot is already immutable under ADR-1025, so the operator does not copy it. It
  signals after it releases the lock. Between signals `Collection` returns the cached snapshot, so a reader sees the
  collection from before the burst until the burst settles. The first read of `Collection` reads the source, and the
  first read of `Collection` or `GetChangeToken()` subscribes to the source.
- A read of the source that throws when the quiet period ends keeps the cached snapshot, signals nothing and drops the
  exception, because it runs on a timer thread and has no caller to reach.
- The operator's consumers run their callbacks on the timer's thread, after the lock is released, as ADR-1011 decides,
  through the internal `ChangeSignal` of ADR-1021.
- `Dispose` disposes the timer, so a pending signal never fires, unsubscribes from the source, and disposes the source
  when the operator owns it, as ADR-1022 decides. A timer callback that is already running drops its result.
  `DisposeAsync` also waits for a running callback through `ITimer.DisposeAsync`.
- The operator has no factory member. As ADR-1030 decides for the derived sources, a debounced source is made from a
  source the caller holds, and the caller passes the clock instead of taking it from the container.
- A debounced source is a derived source, so this amends ADR-1008, which lists the kinds of source. The operator is
  additive: it is not part of any interface, so no implementer breaks.

## Options considered

- A maximum wait during a continuous burst. Rejected for this record: it is a second setting that no story needs yet,
  and a later overload can add it.
- Handing out the snapshot that the operator read when the burst began. Rejected: that snapshot is stale by the length
  of the burst, and the signal tells a consumer to read the latest collection.
- A leading-edge signal. Rejected: the rebuild it causes is the one a burst repeats, so it saves nothing.

## Consequences

- A burst of any length, as long as each gap is shorter than `quietPeriod`, is one signal and one provider rebuild.
- A continuous burst starves the operator, so a source that never goes quiet never signals through it.
- Readers see the collection from before a burst until the burst settles, and a consumer that needs the latest value
  reads the source it wraps.
- Tests drive the operator with `FakeTimeProvider.Advance` and never sleep.

## References

- [React to changes](../site/guides/react-to-changes.mdx)
- [TimeProvider.CreateTimer](https://learn.microsoft.com/dotnet/api/system.timeprovider.createtimer) (read 2026-12-05)
- [ADR-1008](1008-data-comes-from-static-observable-composite-and-periodic-polling-sources.md): Data comes from static,
  observable, composite and periodic polling sources
- [ADR-1011](1011-reads-take-no-lock-and-rebuilds-run-one-at-a-time-under-the-providers-lock.md): Reads take no lock,
  and rebuilds run one at a time under the provider's lock
- [ADR-1014](1014-a-polling-sources-timer-ticks-on-an-injected-timeprovider.md): A polling source's timer ticks on an
  injected TimeProvider
- [ADR-1021](1021-one-internal-change-signal-and-one-internal-cached-rebuild-serve-every-provider-and-data-source.md):
  One internal change signal and one internal cached rebuild serve every provider and data source, and a provider
  subscribes to its sources directly
- [ADR-1022](1022-providers-and-built-in-data-sources-are-both-idisposable-and-iasyncdisposable-and-dispose-never-waits.md):
  Providers and built-in data sources are both `IDisposable` and `IAsyncDisposable`, and `Dispose` never waits
- [ADR-1025](1025-every-built-in-source-and-provider-hands-out-a-snapshot-that-is-safe-to-read-from-any-thread.md):
  Every built-in source and provider hands out a snapshot that is safe to read from any thread
- [ADR-1027](1027-owns-means-the-data-sources-a-provider-or-composite-is-given-and-defaults-to-true-and-disposeitems-disposes-a-sources-items.md):
  `owns` means the data sources a provider or composite is given and defaults to `true`, and `disposeItems` disposes a
  source's items
- [ADR-1030](1030-derived-data-sources-are-transform-selectitems-whereitems-and-concatsources-and-own-their-source.md):
  Derived data sources are Transform, SelectItems, WhereItems and ConcatSources, and own their source
- [#98](https://github.com/NCodeGroup/LiveCollections/issues/98)
