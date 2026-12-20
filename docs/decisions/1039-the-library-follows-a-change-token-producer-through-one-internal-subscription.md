# 1039. The library follows a change token producer through one internal subscription, not ChangeToken.OnChange

- **Status:** Accepted
- **Date:** 2026-12-05
- **Deciders:** @polewskm (maintainer)
- **Amends:** 1007, 1029, 1032

## Context

`ChangeToken.OnChange` (Microsoft.Extensions.Primitives) follows a producer: it registers a callback on the
producer's token, and in the callback it reads the next token, calls the consumer and registers on that token. After
it registers, it disposes the registration when the token has already changed, on the assumption that the callback
has run. When another thread cancels the token at that moment, `CancellationTokenSource.Cancel` has marked it
cancelled but not yet run the callback, so the dispose removes the callback and nothing follows the next token. A
rarer loss comes from a token source disposed right after it is cancelled, as the library's sources do: a
registration that sees the source not cancelled and then disposed gets an empty registration, and its callback never
runs.

Over a source written by several threads at once, a `ChangeToken.OnChange` subscription can stop following, and so can
a provider's, a derived source's and a debounced source's, which subscribe through it; the measurements are in
[#168](https://github.com/NCodeGroup/LiveCollections/issues/168). The provider and the composite
([ADR-1007](1007-a-provider-rebuilds-its-collection-when-any-change-token-it-aggregates-signals.md)), the change-token
data source
([ADR-1029](1029-a-change-token-data-source-loads-on-first-read-and-a-failed-reload-keeps-its-last-snapshot.md)), the
derived sources and `Debounce` subscribe this way, and
[ADR-1032](1032-the-consumer-helpers-extend-the-narrowest-receiver-and-watchasync-yields-only-the-latest-collection.md)
has `OnChange` subscribe this way.

## Decision

- Every subscription the library makes to a change token producer goes through one internal subscription, never
  `ChangeToken.OnChange`: the provider's and the composite's, the change-token data source's, the derived sources',
  `Debounce`'s and the consumer helpers' `OnChange`.
- It reads the producer's token and registers its callback. On each signal it reads the producer's next token, calls
  the consumer, and follows that token. It does not register on a token that has already changed: it moves on to the
  next token at once.
- Each token's signal advances it exactly once. The callback and the thread that registered it claim the signal with
  one atomic exchange, so a token that changes while its callback is being registered advances the subscription once,
  whether the callback runs at once, runs later on another thread, or never runs.
- It keeps only the newest registration, by the order in which registrations started. An older one's signal has
  been claimed already, so it is dropped without being disposed.
- `Dispose` unregisters the newest registration without waiting for a callback that is running, as
  [ADR-1022](1022-providers-and-built-in-data-sources-are-both-idisposable-and-iasyncdisposable-and-dispose-never-waits.md)
  has `Dispose` never wait. A consumer call that is running finishes; no later signal calls the consumer, and nothing
  registers again.
- An exception from the consumer is dropped and the subscription goes on, as
  [ADR-1016](1016-an-exception-from-a-consumers-change-callback-never-reaches-the-source-that-signalled.md) says,
  whoever signalled. An exception from the producer while it follows a signal is dropped too, and ends the
  subscription without calling the consumer. A producer that returns `null` ends the subscription.

## Options considered

- Keeping `ChangeToken.OnChange`. Rejected: it stops following under concurrent signals, and the type that
  implements it is private to Microsoft.Extensions.Primitives, so the library can't fix it.
- Calling the consumer under the subscription's lock, so a signal and the registration can't interleave. Rejected:
  the consumer takes its owner's lock, and the owner subscribes while it holds that lock, so the two locks would be
  taken in both orders.
- Cancelling a token source without disposing it. Rejected: it removes only the rarer loss, and a producer outside
  the library, such as a configuration reload token, may still dispose its sources.
- Disposing each registration the subscription replaces. Rejected: its signal has been claimed already, and
  disposing a registration whose callback runs on another thread waits for that callback, so two threads following
  one producer could wait on each other.
- One internal subscription that claims each signal once (chosen).

## Consequences

- A provider, a composite, a derived source, a debounced source and a change-token data source keep following their
  sources however many threads signal them.
- A consumer that subscribes with `ChangeToken.OnChange` itself can still stop following when the source signals
  from several threads at once; ADR-1032's `OnChange` follows through this subscription.
- A subscription's `Dispose` can return while its consumer runs on another thread; that call finishes afterwards.

## References

- [ChangeSubscription.cs](../../src/NCode.LiveCollections/ChangeSubscription.cs)
- [ChangeToken.cs in dotnet/runtime](https://github.com/dotnet/runtime/blob/release/10.0/src/libraries/Microsoft.Extensions.Primitives/src/ChangeToken.cs)
  (read 2026-12-05)
- [CancellationTokenSource.cs in dotnet/runtime](https://github.com/dotnet/runtime/blob/release/10.0/src/libraries/System.Private.CoreLib/src/System/Threading/CancellationTokenSource.cs)
  (read 2026-12-05)
- [ADR-1007](1007-a-provider-rebuilds-its-collection-when-any-change-token-it-aggregates-signals.md): A provider
  rebuilds its collection when any change token it aggregates signals
- [ADR-1016](1016-an-exception-from-a-consumers-change-callback-never-reaches-the-source-that-signalled.md): An
  exception from a consumer's change callback never reaches the source that signalled
- [ADR-1022](1022-providers-and-built-in-data-sources-are-both-idisposable-and-iasyncdisposable-and-dispose-never-waits.md):
  Providers and built-in data sources are both `IDisposable` and `IAsyncDisposable`, and `Dispose` never waits
- [ADR-1029](1029-a-change-token-data-source-loads-on-first-read-and-a-failed-reload-keeps-its-last-snapshot.md): A
  change-token data source loads on first read, and a failed reload keeps its last snapshot
- [ADR-1032](1032-the-consumer-helpers-extend-the-narrowest-receiver-and-watchasync-yields-only-the-latest-collection.md):
  The consumer helpers extend the narrowest receiver, and WatchAsync yields only the latest collection
- [#168](https://github.com/NCodeGroup/LiveCollections/issues/168)
