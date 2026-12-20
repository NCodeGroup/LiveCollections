# 1032. The consumer helpers extend the narrowest receiver, and WatchAsync yields only the latest collection

- **Status:** Accepted (amended by 1038, 1039, 1040)
- **Date:** 2026-12-05
- **Deciders:** @polewskm (maintainer)

## Context

A consumer that wants to react to a change in a source or a provider writes the plumbing itself: it calls
`GetChangeToken()`, registers with `ChangeToken.OnChange`, reads `Collection` in the callback, and disposes the
registration. Code that is async and wants to wait for the next change wraps the token in a `TaskCompletionSource`.
[#99](https://github.com/NCodeGroup/LiveCollections/issues/99) asks for helpers that remove that plumbing.

The receiver is the open question. A provider is an `ICollectionDataSource<TItem>`
([ADR-1023](1023-every-collection-provider-is-a-data-source-asdatasource-is-removed-and-the-breaking-stories-ship-together-as-4-0-0.md)),
and the `Collection` it exposes through that interface is an `IEnumerable<TItem>`. The provider's own `Collection` is a
`TCollection`, the type its consumer chose in
[ICollectionProvider.cs](../../src/NCode.LiveCollections.Abstractions/ICollectionProvider.cs). A helper for data sources
alone hands a provider's consumer the weaker type. A change token is exposed by
[ISupportChangeToken.cs](../../src/NCode.LiveCollections.Abstractions/ISupportChangeToken.cs), which has no collection.

The shape the helpers build on is settled. A source signals after it releases its lock
([ADR-1011](1011-reads-take-no-lock-and-rebuilds-run-one-at-a-time-under-the-providers-lock.md)). A consumer's
change-callback exception never reaches the source that signalled
([ADR-1016](1016-an-exception-from-a-consumers-change-callback-never-reaches-the-source-that-signalled.md),
[ADR-1019](1019-the-observable-source-the-composite-and-the-provider-drop-a-consumers-callback-exception.md)). Every
source is `IDisposable` and `IAsyncDisposable`, and `Dispose` never waits
([ADR-1022](1022-providers-and-built-in-data-sources-are-both-idisposable-and-iasyncdisposable-and-dispose-never-waits.md)).

## Decision

- `ValueTask WaitForChangeAsync(CancellationToken cancellationToken = default)` extends `ISupportChangeToken`, in
  `public static class SupportChangeTokenExtensions`, because waiting needs no collection.
- `IDisposable OnChange(Action<IEnumerable<T>> callback)` and
  `IAsyncEnumerable<IEnumerable<T>> WatchAsync(CancellationToken cancellationToken = default)` extend
  `ICollectionDataSource<T>`, in `public static class CollectionDataSourceWatchExtensions`.
- `IDisposable OnChange(Action<TCollection> callback)` and
  `IAsyncEnumerable<TCollection> WatchAsync(CancellationToken cancellationToken = default)` extend
  `ICollectionProvider<TItem, TCollection>`, in `public static class CollectionProviderWatchExtensions`.
- All three classes live in the namespace `NCode.LiveCollections`. On a provider, or on a
  `CollectionProvider<TItem, TCollection>` variable, the provider members win overload resolution, because
  `ICollectionProvider<TItem, TCollection>` converts to `ICollectionDataSource<TItem>` and not back. So there is no
  CS0121 ambiguity and no overload on `BaseCollectionProvider<TItem, TCollection>`.
- `WaitForChangeAsync` reads the token once and completes when it signals, at once when `HasChanged` is already `true`.
  Its `TaskCompletionSource` uses `TaskCreationOptions.RunContinuationsAsynchronously`, so the awaiting code never runs
  on the signalling thread. Cancellation throws `OperationCanceledException`. A token that never signals, such as
  `NullChangeToken.Singleton`, completes only through cancellation.
- `OnChange` registers through `ChangeToken.OnChange(source.GetChangeToken, ...)`
  ([ChangeToken.OnChange](https://learn.microsoft.com/dotnet/api/microsoft.extensions.primitives.changetoken.onchange),
  read 2026-12-05). On each signal it reads `Collection` and calls the callback synchronously on the signalling thread,
  after the source released its lock, as ADR-1011 decides. It does not call the callback at registration. A callback
  that throws keeps receiving later changes, because `ChangeToken.OnChange` registers for the next token in a
  `finally`, and the exception is dropped by the source, as ADR-1016 and ADR-1019 decide. Disposing the result stops
  later calls, and a call that is already running finishes.
- `WatchAsync` reads the token, then `Collection`, yields it, then awaits `WaitForChangeAsync` and repeats. The first
  yield is the current collection, and each later yield is the latest collection after the signals since the last
  yield, so a burst during the consumer's processing is one yield. It queues nothing. Cancellation throws
  `OperationCanceledException` from `MoveNextAsync`, through `[EnumeratorCancellation]` on the parameter. A disposed
  source makes `Collection` throw `ObjectDisposedException` out of the stream.
- The helpers are additive: they are extension members, not part of an interface, so no implementer breaks.

## Options considered

- One receiver, `ICollectionDataSource<T>`, for every helper. Rejected: a provider's consumer would get an
  `IEnumerable<TItem>` and cast it to the `TCollection` the provider already has.
- `ISupportChangeToken` as the receiver of `OnChange`. Rejected: it has no `Collection` to pass to the callback.
- Queueing every rebuild in `WatchAsync`. Rejected: a slow consumer would sit behind an unbounded queue of collections
  that later ones have already superseded.
- Calling the `OnChange` callback at registration. Rejected: the name promises changes, and `WatchAsync` is the helper
  that yields the current collection.

## Consequences

- A consumer reacts to a change in one call, and a provider's consumer gets its `TCollection`.
- A burst of signals while a consumer processes one collection is one more yield, so a consumer sees the latest
  collection and not every intermediate one.
- A source does not signal when it is disposed, because ADR-1022 closes the signal without cancelling it. So a wait on
  a disposed source ends only through its cancellation token, and a caller passes one.
- `OnChange` runs the callback on the signalling thread, so a slow callback delays the code that signalled. A consumer
  that needs another thread uses `WatchAsync`.

## References

- [ISupportChangeToken.cs](../../src/NCode.LiveCollections.Abstractions/ISupportChangeToken.cs)
- [ICollectionProvider.cs](../../src/NCode.LiveCollections.Abstractions/ICollectionProvider.cs)
- [ChangeToken.OnChange](https://learn.microsoft.com/dotnet/api/microsoft.extensions.primitives.changetoken.onchange) (read 2026-12-05)
- [ADR-1011](1011-reads-take-no-lock-and-rebuilds-run-one-at-a-time-under-the-providers-lock.md): Reads take no lock,
  and rebuilds run one at a time under the provider's lock
- [ADR-1016](1016-an-exception-from-a-consumers-change-callback-never-reaches-the-source-that-signalled.md): An
  exception from a consumer's change callback never reaches the source that signalled
- [ADR-1019](1019-the-observable-source-the-composite-and-the-provider-drop-a-consumers-callback-exception.md): The
  observable source, the composite and the provider drop a consumer's callback exception
- [ADR-1022](1022-providers-and-built-in-data-sources-are-both-idisposable-and-iasyncdisposable-and-dispose-never-waits.md):
  Providers and built-in data sources are both `IDisposable` and `IAsyncDisposable`, and `Dispose` never waits
- [ADR-1023](1023-every-collection-provider-is-a-data-source-asdatasource-is-removed-and-the-breaking-stories-ship-together-as-4-0-0.md):
  Every collection provider is a data source, `AsDataSource()` is removed, and the breaking stories ship together as
  4.0.0
- [#99](https://github.com/NCodeGroup/LiveCollections/issues/99)
