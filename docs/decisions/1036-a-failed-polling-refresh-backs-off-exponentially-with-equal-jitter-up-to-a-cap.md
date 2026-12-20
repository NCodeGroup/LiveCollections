# 1036. A failed polling refresh backs off exponentially, with equal jitter, up to a cap

- **Status:** Accepted
- **Date:** 2026-12-05
- **Deciders:** @polewskm (maintainer)
- **Amends:** 1010

## Context

A polling source whose exception handler returns keeps calling a failing remote at its full rate. A service that is
down or throttling a caller sees one request per refresh interval from every source, for as long as the failure lasts,
which keeps the remote down and fills the logs.
[#102](https://github.com/NCodeGroup/LiveCollections/issues/102) asks for a backoff.

The timer ticks on a fixed period
([ADR-1010](1010-a-polling-refresh-reports-changed-or-unchanged-and-a-failure-goes-to-the-exception-handler.md)) on an
injected `TimeProvider`
([ADR-1014](1014-a-polling-sources-timer-ticks-on-an-injected-timeprovider.md)). A later options type follows the shape
of the options types that exist, and `CreatePeriodicPolling` splits into overloads when it gains one
([ADR-1024](1024-collectionprovider-and-the-factories-take-every-option-through-one-sealed-options-type-per-kind.md)).
On-demand refreshes belong to the source's contract
([ADR-1034](1034-a-polling-source-refreshes-on-demand-and-changedifdifferent-reports-an-unchanged-poll.md)).

## Decision

- `public sealed class PeriodicPollingCollectionDataSourceOptions` lives in `NCode.LiveCollections.Abstractions`
  (namespace `NCode.LiveCollections`) and declares `TimeSpan? MaxBackoffDelay { get; init; }`. It is `null` by default,
  which keeps the fixed period of ADR-1010. When it is set, it must be at least twice the refresh interval and at most
  4,294,967,294 ms, the longest period a timer accepts. Otherwise the constructor or the factory throws
  `ArgumentOutOfRangeException`.
- The constructor of
  [PeriodicPollingCollectionDataSource.cs](../../src/NCode.LiveCollections/DataSources/PeriodicPollingCollectionDataSource.cs)
  has four overloads and no optional parameter (ADR-1024):
  `(state, initialCollection, refreshInterval, refreshCollectionAsync)`; the same plus
  `HandleExceptionCallback? handleExceptionAsync`; that plus `TimeProvider? timeProvider`; and that plus
  `PeriodicPollingCollectionDataSourceOptions options`.
  `CreatePeriodicPolling` in
  [ICollectionDataSourceFactory.cs](../../src/NCode.LiveCollections.Abstractions/ICollectionDataSourceFactory.cs) has
  three overloads: the four required parameters; those plus `HandleExceptionCallback? handleExceptionAsync`; and those
  plus the options. Each returns `IRefreshableCollectionDataSource<TItem>` (ADR-1034). A `null` options throws
  `ArgumentNullException`. A caller that uses the container passes the options through the factory, as ADR-1024 shapes
  it, not through `IOptions<T>`. Adding overloads to the factory breaks every class that implements it, so the story
  ships in a major version with the other breaking stories, as the project's conventions say.
- The algorithm is capped exponential backoff with equal jitter, after the AWS Architecture Blog's
  [Exponential Backoff and Jitter](https://aws.amazon.com/blogs/architecture/exponential-backoff-and-jitter/)
  (read 2026-12-05). After the n-th consecutive failed timer refresh (n ≥ 1) whose handler returned, the next refresh
  waits d = b / 2 + U × b / 2, where b = min(`MaxBackoffDelay`, refresh interval × 2^n) and U is uniform in [0, 1). The
  doubling saturates at the cap, so it never overflows. The first wait is from one to two intervals, and no wait is
  shorter than the interval.
- While timer refreshes succeed, the ticks follow ADR-1010. After a failure, the loop waits d on the `TimeProvider`
  instead of for the next tick. After the next success, the ticks restart from that success: the next refresh follows
  one interval later, and no tick that fell during the backoff counts, such as by replacing the `PeriodicTimer`. This
  amends ADR-1010's fixed period for a source that sets `MaxBackoffDelay`.
- The handler receives each timer failure. A handler that throws, as the default does, ends polling, so the backoff
  applies only with a handler that returns.
- On-demand refreshes (ADR-1034) run at once whatever the backoff. They neither count as failures nor reset the
  backoff.
- The randomness sits behind `internal interface IRandomSource` with `double NextDouble()`, and an `internal sealed`
  default forwards to `Random.Shared`. The source and `DefaultCollectionDataSourceFactory` take it through internal
  constructors that tests reach through `InternalsVisibleTo`. The container does not register it, because the public
  constructors cannot take an internal type.

## Options considered

- Full jitter, a wait in [0, b). Rejected: a wait shorter than the interval polls faster than the configured rate right
  after a failure.
- No jitter. Rejected: sources that failed together retry together.
- A public `Random` option. Rejected: the project's conventions wrap randomness in an internal interface.
- An `IOptions<T>` registration. Rejected: the shape of ADR-1024 is a factory parameter.

## Consequences

- A failing remote sees at most one refresh per backoff wait, and a source with a long cap polls it rarely.
- A source that does not set `MaxBackoffDelay` behaves as ADR-1010 decides.
- A backoff wait ends when the source is disposed, and `Dispose` never waits for it
  ([ADR-1022](1022-providers-and-built-in-data-sources-are-both-idisposable-and-iasyncdisposable-and-dispose-never-waits.md)).
- Tests drive the waits with `FakeTimeProvider` and a fixed `IRandomSource`.

## References

- [PeriodicPollingCollectionDataSource.cs](../../src/NCode.LiveCollections/DataSources/PeriodicPollingCollectionDataSource.cs)
- [ICollectionDataSourceFactory.cs](../../src/NCode.LiveCollections.Abstractions/ICollectionDataSourceFactory.cs)
- [ADR-1010](1010-a-polling-refresh-reports-changed-or-unchanged-and-a-failure-goes-to-the-exception-handler.md): A
  polling refresh reports Changed or Unchanged, and a failure goes to the exception handler
- [ADR-1014](1014-a-polling-sources-timer-ticks-on-an-injected-timeprovider.md): A polling source's timer ticks on an
  injected TimeProvider
- [ADR-1022](1022-providers-and-built-in-data-sources-are-both-idisposable-and-iasyncdisposable-and-dispose-never-waits.md):
  Providers and built-in data sources are both `IDisposable` and `IAsyncDisposable`, and `Dispose` never waits
- [ADR-1024](1024-collectionprovider-and-the-factories-take-every-option-through-one-sealed-options-type-per-kind.md):
  `CollectionProvider` and the factories take every option through one sealed options type per kind
- [ADR-1034](1034-a-polling-source-refreshes-on-demand-and-changedifdifferent-reports-an-unchanged-poll.md): A polling
  source refreshes on demand, and ChangedIfDifferent reports an unchanged poll
- [Exponential Backoff and Jitter](https://aws.amazon.com/blogs/architecture/exponential-backoff-and-jitter/)
- [#102](https://github.com/NCodeGroup/LiveCollections/issues/102)
