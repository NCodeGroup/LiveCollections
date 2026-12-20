# 1034. A polling source refreshes on demand, and ChangedIfDifferent reports an unchanged poll

- **Status:** Accepted
- **Date:** 2026-12-05
- **Deciders:** @polewskm (maintainer)
- **Amends:** 1010

## Context

A consumer that writes to a remote, such as a service that saves a setting and then reads the list back, wants the
polling source to refresh at once, not at the next tick. Without a refresh on demand, the only way to see its own write
is to wait for the timer. [#101](https://github.com/NCodeGroup/LiveCollections/issues/101), a story of
[#94](https://github.com/NCodeGroup/LiveCollections/issues/94), asks for a refresh on demand.

A refresh that returns `Changed` signals with no comparison to the current collection
([ADR-1010](1010-a-polling-refresh-reports-changed-or-unchanged-and-a-failure-goes-to-the-exception-handler.md)),
so a poll that returns equal items rebuilds every provider downstream. A caller that has no ETag or version column
writes the same comparison in each refresh delegate.

The shape it builds on is settled. The timer ticks on an injected `TimeProvider`
([ADR-1014](1014-a-polling-sources-timer-ticks-on-an-injected-timeprovider.md)). The source drops an exception from a
consumer's change callback
([ADR-1016](1016-an-exception-from-a-consumers-change-callback-never-reaches-the-source-that-signalled.md)). Every
source is `IDisposable` and `IAsyncDisposable`, and `Dispose` never waits
([ADR-1022](1022-providers-and-built-in-data-sources-are-both-idisposable-and-iasyncdisposable-and-dispose-never-waits.md)).

## Decision

- `IRefreshableCollectionDataSource<out T>` lives in `NCode.LiveCollections.Abstractions` (namespace
  `NCode.LiveCollections`), extends `IDisposableCollectionDataSource<T>` and declares
  `ValueTask RefreshAsync(CancellationToken cancellationToken = default)`. It extends the disposable contract so the
  factory's return type keeps disposal.
- [PeriodicPollingCollectionDataSource.cs](../../src/NCode.LiveCollections/DataSources/PeriodicPollingCollectionDataSource.cs)
  implements `IRefreshableCollectionDataSource<TItem>`, and `ICollectionDataSourceFactory.CreatePeriodicPolling`
  returns it. A changed return type breaks the binaries of existing callers and every class that implements the
  factory, so the story ships in a major version with the other breaking stories, as the project's conventions say.
- Timer refreshes and on-demand refreshes take one async gate, a `SemaphoreSlim(1, 1)`, so they never overlap. A call
  made while a refresh runs waits for it, then runs a refresh of its own, so it sees a write made before the call. The
  caller's token cancels the wait. The callback receives a token that the caller's token or disposal cancels. A tick
  that falls during an on-demand refresh is kept, as ADR-1010 decides for any refresh.
- An exception from an on-demand refresh goes to the caller of `RefreshAsync`, not to `HandleExceptionCallback`, and
  polling goes on. A `Changed` result signals and an `Unchanged` result does not, as for a timer refresh. A consumer's
  callback exception is dropped, as ADR-1016 decides, and never reaches the caller. After disposal `RefreshAsync`
  throws `ObjectDisposedException`. This amends ADR-1010: the handler receives the exceptions of timer refreshes only.
- `public static class RefreshCollectionResults` lives in `NCode.LiveCollections`, in the namespace
  `NCode.LiveCollections.PeriodicPolling`. It declares
  `RefreshCollectionResult<TItem> ChangedIfDifferent<TItem>(IReadOnlyCollection<TItem> current, IReadOnlyCollection<TItem> next)`
  and an overload with a trailing `IEqualityComparer<TItem> comparer`. A `null` argument throws
  `ArgumentNullException`. It returns `RefreshCollectionResultFactory.Unchanged<TItem>()` when both collections have the
  same count and equal items in the same order, and `Changed(next)` otherwise. Order counts, because a provider's
  collection keeps its sources' order and a reorder is visible to readers.
- `RefreshCollectionResults` lives in the implementation package because the Abstractions package holds contracts and
  data only. The
  [RefreshCollectionResultFactory.cs](../../src/NCode.LiveCollections.Abstractions/PeriodicPolling/RefreshCollectionResultFactory.cs)
  it returns through stays where it is.

## Options considered

- Sending an on-demand failure to the handler. Rejected: the default handler rethrows, so one caller's failed refresh
  would end polling for everyone, and the caller that awaits the call is the one who can act on the failure.
- Joining a refresh that is already running. Rejected: it may have read the remote before the caller's write.
- Keeping `IDisposableCollectionDataSource<TItem>` as the factory's return type. Rejected: a caller that wants to
  refresh would cast, and a cast hides the capability from the type system.
- Order-insensitive equality in `ChangedIfDifferent`. Rejected: a reorder changes what a reader sees.

## Consequences

- A caller refreshes right after a write and reads its own change.
- A polling source whose callback uses `ChangedIfDifferent` signals only on a real change, at the cost of one
  comparison per poll.
- A caller of `RefreshAsync` handles its own exceptions, while the handler sees the timer's.
- An implementer of `ICollectionDataSourceFactory` returns `IRefreshableCollectionDataSource<TItem>` from
  `CreatePeriodicPolling`, and a caller that stored the result as `IDisposableCollectionDataSource<TItem>` recompiles.

## References

- [PeriodicPollingCollectionDataSource.cs](../../src/NCode.LiveCollections/DataSources/PeriodicPollingCollectionDataSource.cs)
- [RefreshCollectionResultFactory.cs](../../src/NCode.LiveCollections.Abstractions/PeriodicPolling/RefreshCollectionResultFactory.cs)
- [ADR-1010](1010-a-polling-refresh-reports-changed-or-unchanged-and-a-failure-goes-to-the-exception-handler.md): A
  polling refresh reports Changed or Unchanged, and a failure goes to the exception handler
- [ADR-1014](1014-a-polling-sources-timer-ticks-on-an-injected-timeprovider.md): A polling source's timer ticks on an
  injected TimeProvider
- [ADR-1016](1016-an-exception-from-a-consumers-change-callback-never-reaches-the-source-that-signalled.md): An
  exception from a consumer's change callback never reaches the source that signalled
- [ADR-1022](1022-providers-and-built-in-data-sources-are-both-idisposable-and-iasyncdisposable-and-dispose-never-waits.md):
  Providers and built-in data sources are both `IDisposable` and `IAsyncDisposable`, and `Dispose` never waits
- [#101](https://github.com/NCodeGroup/LiveCollections/issues/101)
- [#94](https://github.com/NCodeGroup/LiveCollections/issues/94)
