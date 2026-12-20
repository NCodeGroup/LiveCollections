# 1029. A change-token data source loads on first read, and a failed reload keeps its last snapshot

- **Status:** Accepted (amended by 1039)
- **Date:** 2026-12-05
- **Deciders:** @polewskm (maintainer)
- **Amends:** 1008

## Context

A consumer often rebuilds a collection from anything that exposes an `IChangeToken`, such as
`IConfiguration.GetReloadToken()` or `IFileProvider.Watch(...)`. The four sources of
[ADR-1008](1008-data-comes-from-static-observable-composite-and-periodic-polling-sources.md) hold a fixed collection,
wrap one that changes through `INotifyCollectionChanged`, combine other sources, or poll on a timer. None of them
listens to a change token, so a consumer writes its own `ICollectionDataSource<T>` and wires the token by hand. A load
can fail, as a polling refresh can, and the polling source settles that case: a failure goes to an exception handler,
and a handler that is missing or throws ends the refreshing
([ADR-1010](1010-a-polling-refresh-reports-changed-or-unchanged-and-a-failure-goes-to-the-exception-handler.md)).
[#96](https://github.com/NCodeGroup/LiveCollections/issues/96) asks for a source that reloads from a change token.

The shape it builds on is settled. One internal change signal swaps the token under the lock and cancels the old one
after the lock is released, and one internal cache subscribes to a token through `ChangeToken.OnChange`
([ADR-1021](1021-one-internal-change-signal-and-one-internal-cached-rebuild-serve-every-provider-and-data-source.md),
[ADR-1011](1011-reads-take-no-lock-and-rebuilds-run-one-at-a-time-under-the-providers-lock.md)). A consumer's
change-callback exception never reaches the source that signalled
([ADR-1016](1016-an-exception-from-a-consumers-change-callback-never-reaches-the-source-that-signalled.md)). Every
source is `IDisposable` and `IAsyncDisposable`, and `Dispose` never waits
([ADR-1022](1022-providers-and-built-in-data-sources-are-both-idisposable-and-iasyncdisposable-and-dispose-never-waits.md)).
Every source hands out a snapshot that is safe to read from any thread
([ADR-1025](1025-every-built-in-source-and-provider-hands-out-a-snapshot-that-is-safe-to-read-from-any-thread.md)).
`owns` means the data sources a provider is given
([ADR-1027](1027-owns-means-the-data-sources-a-provider-or-composite-is-given-and-defaults-to-true-and-disposeitems-disposes-a-sources-items.md)).
A factory method takes its options as the last parameter, and an overloaded method has no optional parameter
([ADR-1024](1024-collectionprovider-and-the-factories-take-every-option-through-one-sealed-options-type-per-kind.md)).

## Decision

- `ChangeTokenCollectionDataSource<T>` is `public sealed`, lives in `NCode.LiveCollections.DataSources`, and implements
  `IDisposableCollectionDataSource<T>`. It has one constructor:
  `(Func<IChangeToken?> changeTokenProducer, Func<IEnumerable<T>> load, Action<Exception>? handleException = null)`. A
  `null` producer or `null` load throws `ArgumentNullException`. The constructor is the only overload, so its optional
  parameter stays, as ADR-1024 allows.
- The first read of `Collection` loads. The first read of `Collection` or `GetChangeToken()` subscribes to the producer
  through `ChangeToken.OnChange`, as
  [ChangeSignalingCache.cs](../../src/NCode.LiveCollections/ChangeSignalingCache.cs) does for ADR-1021. Each load copies
  its items once into an `ImmutableArray<T>` under the lock, as ADR-1025 decides. A signal from the producer's token
  reloads under the lock on the signalling thread, and the source then signals its own token after the lock is
  released, as ADR-1011 decides.
- When the first load fails, the read throws, nothing is cached, and the next read loads again. The handler is not
  called.
- When a reload fails, the last snapshot and the token stay, nothing signals, and the exception goes to
  `handleException`. A handler that returns keeps the source listening. Without a handler, or when the handler throws,
  reloading ends: the source keeps its last snapshot, never signals again, and drops the exception, as a polling source
  does under ADR-1010. A consumer's callback exception is dropped, as ADR-1016 decides, and is no reload failure.
- The producer returns a fresh token after each signal, as `IConfiguration.GetReloadToken()` and
  `IFileProvider.Watch(...)` do. A producer that returns `null` ends the subscription, as
  [ChangeToken.OnChange](https://learn.microsoft.com/dotnet/api/microsoft.extensions.primitives.changetoken.onchange)
  does (read 2026-12-05).
- The source owns nothing, so it has no `owns` and no `disposeItems`, as ADR-1027 frames them. Its delegates are not
  data sources, and loaded items may still be read from older snapshots.
- `Dispose` ends the subscription, drops the snapshot and closes the signal, and `DisposeAsync` runs `Dispose`, as
  ADR-1022 decides. A reload that is running then drops its result. Afterwards `Collection` throws
  `ObjectDisposedException`.
- `ICollectionDataSourceFactory` gains
  `IDisposableCollectionDataSource<T> CreateChangeToken<T>(Func<IChangeToken?> changeTokenProducer, Func<IEnumerable<T>> load, Action<Exception>? handleException = null)`.
  A member added to the interface breaks every class that implements it, so the story ships in a major version with the
  other breaking stories, as the project's conventions say. This amends ADR-1008: a change-token source is a sixth kind
  of source.

## Options considered

- Loading at construction. Rejected: a source built at startup would read configuration before it is needed, and a
  failure would throw from a constructor.
- Rethrowing a failed reload on the next read. Rejected: a provider reads only after a signal, so it never sees the
  failure, while a direct reader loses a good snapshot.
- Reusing `HandleExceptionCallback`. Rejected: it returns a `ValueTask`, and a reload runs synchronously in a token
  callback that cannot await it.
- A default that keeps listening after a failed reload. Rejected, as ADR-1010 rejects a default that hides a repeating
  failure.

## Consequences

- A caller passes a handler that logs and returns to keep reloading through a bad configuration edit.
- A slow `load` delays the code that fired the token, because the reload runs on the signalling thread.
- An implementer of `ICollectionDataSourceFactory` adds the `CreateChangeToken` member.

## References

- [ChangeSignalingCache.cs](../../src/NCode.LiveCollections/ChangeSignalingCache.cs)
- [ChangeToken.OnChange](https://learn.microsoft.com/dotnet/api/microsoft.extensions.primitives.changetoken.onchange)
- [ADR-1008](1008-data-comes-from-static-observable-composite-and-periodic-polling-sources.md): Data comes from static,
  observable, composite and periodic polling sources
- [ADR-1010](1010-a-polling-refresh-reports-changed-or-unchanged-and-a-failure-goes-to-the-exception-handler.md): A
  polling refresh reports Changed or Unchanged, and a failure goes to the exception handler
- [ADR-1011](1011-reads-take-no-lock-and-rebuilds-run-one-at-a-time-under-the-providers-lock.md): Reads take no lock,
  and rebuilds run one at a time under the provider's lock
- [ADR-1016](1016-an-exception-from-a-consumers-change-callback-never-reaches-the-source-that-signalled.md): An
  exception from a consumer's change callback never reaches the source that signalled
- [ADR-1021](1021-one-internal-change-signal-and-one-internal-cached-rebuild-serve-every-provider-and-data-source.md):
  One internal change signal and one internal cached rebuild serve every provider and data source, and a provider
  subscribes to its sources directly
- [ADR-1022](1022-providers-and-built-in-data-sources-are-both-idisposable-and-iasyncdisposable-and-dispose-never-waits.md):
  Providers and built-in data sources are both `IDisposable` and `IAsyncDisposable`, and `Dispose` never waits
- [ADR-1024](1024-collectionprovider-and-the-factories-take-every-option-through-one-sealed-options-type-per-kind.md):
  `CollectionProvider` and the factories take every option through one sealed options type per kind
- [ADR-1025](1025-every-built-in-source-and-provider-hands-out-a-snapshot-that-is-safe-to-read-from-any-thread.md):
  Every built-in source and provider hands out a snapshot that is safe to read from any thread
- [ADR-1027](1027-owns-means-the-data-sources-a-provider-or-composite-is-given-and-defaults-to-true-and-disposeitems-disposes-a-sources-items.md):
  `owns` means the data sources a provider or composite is given and defaults to `true`, and `disposeItems` disposes a
  source's items
- [#96](https://github.com/NCodeGroup/LiveCollections/issues/96)
