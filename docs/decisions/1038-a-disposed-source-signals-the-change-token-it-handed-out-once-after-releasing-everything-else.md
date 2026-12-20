# 1038. A disposed source signals the change token it handed out once, after releasing everything else

- **Status:** Accepted (amends 1022, 1031, 1032)
- **Date:** 2026-12-05
- **Deciders:** @polewskm (maintainer)

## Context

A consumer holds a source's change token to learn when to read the source again: it registers a callback with
`IChangeToken.RegisterChangeCallback`, subscribes with `ChangeToken.OnChange`, or waits with the helpers
[ADR-1032](1032-the-consumer-helpers-extend-the-narrowest-receiver-and-watchasync-yields-only-the-latest-collection.md)
decides. One internal `ChangeSignal` owns the token source behind the token of every provider and built-in data source
([ADR-1021](1021-one-internal-change-signal-and-one-internal-cached-rebuild-serve-every-provider-and-data-source.md)).
Disposal closes it, and the owner disposes the token source without cancelling it, so the token a consumer holds
never signals: a callback never runs, `HasChanged` stays `false`, and a wait ends only through the waiter's own
cancellation token, as ADR-1032's consequences record. A consumer can't tell a quiet source from a source that is gone
([#162](https://github.com/NCodeGroup/LiveCollections/issues/162)).

After disposal, `Collection` and `GetChangeToken()` throw `ObjectDisposedException`
([ADR-1011](1011-reads-take-no-lock-and-rebuilds-run-one-at-a-time-under-the-providers-lock.md)), as .NET's dispose
pattern asks of a disposed object's members
([Implement a Dispose method](https://learn.microsoft.com/dotnet/standard/garbage-collection/implementing-dispose),
read 2026-12-05). `ChangeToken.OnChange` asks its producer for the next token before it calls its consumer, and
registers on that token after the consumer returns
([ChangeToken.cs](https://github.com/dotnet/runtime/blob/release/10.0/src/libraries/Microsoft.Extensions.Primitives/src/ChangeToken.cs),
read 2026-12-05).

A source signals after it has released its lock, so consumers' callbacks run outside it (ADR-1011). A build that
disposes its own provider, composite, derived or debounced source runs under that source's re-entrant lock
([ADR-1020](1020-a-build-that-disposes-its-own-source-caches-nothing-and-collection-throws-objectdisposedexception.md)).

## Decision

- Disposing a provider or a built-in data source signals the change token it handed out once, so every consumer that
  holds the token learns that the source is gone. `ChangeSignal.Close` returns an `IDisposable` whose first disposal
  cancels the token source, drops the `AggregateException` of the consumers' callbacks, as a change does
  ([ADR-1016](1016-an-exception-from-a-consumers-change-callback-never-reaches-the-source-that-signalled.md),
  [ADR-1019](1019-the-observable-source-the-composite-and-the-provider-drop-a-consumers-callback-exception.md)), and
  disposes the token source; a later disposal does nothing. When no consumer has asked for a token, nothing signals.
- The signal comes last: after the source has released everything else it disposes, its subscriptions, its timer, the
  sources it owns and the items it disposes, and after it has released its lock, on the thread that disposes it. A
  consumer that hears it finds the source fully disposed. A polling source's `DisposeAsync` signals after its polling
  loop has ended. Every provider and built-in source is both `IDisposable` and `IAsyncDisposable` and its `Dispose`
  never waits
  ([ADR-1022](1022-providers-and-built-in-data-sources-are-both-idisposable-and-iasyncdisposable-and-dispose-never-waits.md)),
  so the signal fires the same way through either, and `Dispose` doesn't wait for a running consumer. A debounced
  source drops a pending signal, as
  [ADR-1031](1031-debounce-signals-once-after-a-quiet-period-with-its-sources-latest-snapshot.md) decides, and signals
  once for the disposal.
- `Collection` and `GetChangeToken()` throw `ObjectDisposedException` after disposal, in a callback that runs on the
  signal too, where the source drops the exception like any other from a consumer's callback.
- The consumer helpers of ADR-1032 follow: a pending `WaitForChangeAsync` completes; `WatchAsync` then asks for the next
  token, which throws `ObjectDisposedException` out of the stream; `OnChange` doesn't call its callback, because
  `ChangeToken.OnChange` asks for the next token first, that call throws, the source drops the exception, and the
  subscription ends. A subscription made with `ChangeToken.OnChange` directly ends the same way.
- `StaticCollectionDataSource<T>` hands out `NullChangeToken.Singleton`, which never signals, disposal included.
- A build that disposes its own source signals on the build's thread, under that source's re-entrant lock, because the
  disposal runs there.
- The change is breaking: a consumer's callback runs at disposal, and one that expects every signal to leave the source
  readable gets `ObjectDisposedException` there. It ships in 5.0.0 with the breaking stories of epic
  [#94](https://github.com/NCodeGroup/LiveCollections/issues/94). A change of behavior has no `[Obsolete]` step, so the
  template's deprecate-then-remove rule
  ([ADR-0136](project-template/0136-packages-follow-semantic-versioning-and-the-assembly-version-moves-only-with-the-major.md))
  has nothing to deprecate.

## Options considered

- Leaving the token unsignalled and documenting that a waiter passes a cancellation token. Rejected: a consumer can't
  tell a quiet source from a gone one, and a callback registered on the token is held until its registration is
  disposed.
- Signalling first, before the source releases what it owns. Rejected: a consumer that hears it may still reach an
  owned source or an item that is about to be disposed.
- Having `GetChangeToken()` return a token that has already changed after disposal, so `ChangeToken.OnChange` calls its
  consumer once more. Rejected: every other member throws `ObjectDisposedException` after disposal, a cancelled
  `CancellationChangeToken` makes `ChangeToken.OnChange` register and fire without end, and a wait started after
  disposal would complete instead of throwing.
- Deferring the signal of a build that disposes its own source until the build's lock is released. Rejected: the
  disposing code already runs under that lock, as everything its build calls does, and the deferral adds state that
  every rebuild and first read must release.
- Giving the static source a token that its disposal signals. Rejected: its collection never changes, so it holds no
  token source, and a waiter on a token that never signals passes a cancellation token, as ADR-1032 says.

## Consequences

- A wait on a source that is disposed while it waits ends at once, and a `WatchAsync` stream ends with
  `ObjectDisposedException`, so a caller needs no cancellation token to stop waiting on a source that is gone.
- A provider or a composite over a source that is disposed before it keeps its collection: its subscription to that
  source asks for the next token at the signal, which throws, and the subscription ends. Its own consumers hear when it
  is disposed itself.
- A class derived from `BaseCollectionProvider<TItem, TCollection>` that releases its own resources before it calls
  `base.DisposeCore()` or `base.DisposeAsyncCore()` releases them before its consumers hear.
- The disposal signal is one more signal through `ChangeToken.OnChange`, whose loss of a subscription under concurrent
  signals [#168](https://github.com/NCodeGroup/LiveCollections/issues/168) tracks; it changes nothing there.

## References

- [ChangeSignal.cs](../../src/NCode.LiveCollections/ChangeSignal.cs)
- [ChangeSignalingCache.cs](../../src/NCode.LiveCollections/ChangeSignalingCache.cs)
- [ADR-1011](1011-reads-take-no-lock-and-rebuilds-run-one-at-a-time-under-the-providers-lock.md): Reads take no lock,
  and rebuilds run one at a time under the provider's lock
- [ADR-1020](1020-a-build-that-disposes-its-own-source-caches-nothing-and-collection-throws-objectdisposedexception.md):
  A build that disposes its own source caches nothing, and `Collection` throws `ObjectDisposedException`
- [ADR-1021](1021-one-internal-change-signal-and-one-internal-cached-rebuild-serve-every-provider-and-data-source.md):
  One internal change signal and one internal cached rebuild serve every provider and data source, and a provider
  subscribes to its sources directly
- [ADR-1022](1022-providers-and-built-in-data-sources-are-both-idisposable-and-iasyncdisposable-and-dispose-never-waits.md):
  Providers and built-in data sources are both `IDisposable` and `IAsyncDisposable`, and `Dispose` never waits
- [ADR-1031](1031-debounce-signals-once-after-a-quiet-period-with-its-sources-latest-snapshot.md): Debounce signals once
  after a quiet period, with its source's latest snapshot
- [ADR-1032](1032-the-consumer-helpers-extend-the-narrowest-receiver-and-watchasync-yields-only-the-latest-collection.md):
  The consumer helpers extend the narrowest receiver, and WatchAsync yields only the latest collection
- [#162](https://github.com/NCodeGroup/LiveCollections/issues/162)
