# 1022. Providers and built-in data sources are both `IDisposable` and `IAsyncDisposable`, and `Dispose` never waits

- **Status:** Accepted (amends 1009; amended by 1038)
- **Date:** 2026-12-05
- **Deciders:** @polewskm (maintainer)

## Context

The library mixed three disposal shapes, and the type a caller held didn't say which one applied:

- `StaticCollectionDataSource<T>` was `IDisposable`, but `ICollectionDataSourceFactory.CreateStatic` returned a plain
  `ICollectionDataSource<T>`, so an owning source gave no sign that it must be disposed.
- `ObservableCollectionDataSource<T>` was only `IDisposable`.
- `CompositeCollectionDataSource<T>`, `PeriodicPollingCollectionDataSource<TItem, TState>` and every provider were only
  `IAsyncDisposable`.

A provider in a DI container that is disposed synchronously, such as `using var serviceProvider =
services.BuildServiceProvider();`, threw `InvalidOperationException` ("type only implements IAsyncDisposable"). The
planned DI registration helper (#104) makes that path common.

## Decision

- `ICollectionProvider<TItem, TCollection>` is `IDisposable` and `IAsyncDisposable`. `BaseCollectionProvider` gets
  `Dispose()` and a virtual `DisposeCore()`, the synchronous counterpart of `DisposeAsyncCore()`.
- One interface describes a disposable data source: `IDisposableCollectionDataSource<T>` is `IDisposable` and
  `IAsyncDisposable`. `IAsyncDisposableCollectionDataSource<T>` is removed. `StaticCollectionDataSource<T>`,
  `ObservableCollectionDataSource<T>`, `CompositeCollectionDataSource<T>` and `PeriodicPollingCollectionDataSource<TItem,
  TState>` implement it, and every `ICollectionDataSourceFactory` method returns it, `CreateStatic` included.
- Both calls dispose the same things. Where disposal is asynchronous today, a synchronous call does what it can without
  waiting:
  - The static and observable sources do all their work synchronously, so `DisposeAsync()` runs `Dispose()` and returns a
    completed task.
  - The polling source's `Dispose()` marks the source disposed, empties its collection, cancels the token the refresh
    callback gets, and releases the timer and the cancellation source. It doesn't wait for the polling loop, because
    waiting would block on a task, which `build/BannedSymbols.txt` bans (the template's ADR-0102): a refresh already
    running finishes on its own, and `NotifyChange` drops its result once the source is disposed. `DisposeAsync()` still
    waits for the loop, and only then releases the timer.
  - A provider's and a composite's `Dispose()` disposes each owned source through `IDisposable`. `DisposeAsync()`
    prefers `IAsyncDisposable`, as it does today.
- An owned source that implements only `IAsyncDisposable`, such as a custom one, can't be disposed synchronously. The
  provider's or composite's `Dispose()` disposes everything else, then throws `InvalidOperationException`, as the
  Microsoft DI container does and as `DisposeAll()` of `NCode.Disposables` does. It is neither disposed
  by blocking on its `DisposeAsync()`, nor started and left unobserved, because either hides a failure or a leak that the
  caller can fix by implementing `IDisposableCollectionDataSource<T>` or by calling `DisposeAsync()`.
- `DisposeAsync()` keeps disposing what it disposes today.
- This is a breaking change, so it ships in 3.0.0, and it departs from the template's ADR-0136 deprecate-then-remove
  rule, as ADR-1002 did for 2.0.0 and as the epic [#105](https://github.com/NCodeGroup/LiveCollections/issues/105) allows:
  - A class that implements `ICollectionProvider<TItem, TCollection>` must add `Dispose()`. A caller that implemented the
    interface fails to compile without it, and a compatibility check reports the new member as a break.
  - `IAsyncDisposableCollectionDataSource<T>` is removed, and the factory methods return a different type. A caller that
    names the old return type, or that registers `CreateStatic`'s result with `services.AddSingleton(dataSource)` and
    expects `ICollectionDataSource<T>` to resolve, must change its code. A 2.x release that marks them `[Obsolete]`
    can't help: an interface member can't be deprecated for its implementers, and a changed return type has no
    overload to steer callers to.
  - The intended breaks against the 2.0.0 package validation baseline are recorded in each package's
    `CompatibilitySuppressions.xml`, which the template's ADR-0147 says to delete when the baseline moves to this
    major's first release.

## Options considered

- Keeping `IAsyncDisposableCollectionDataSource<T>` next to `IDisposableCollectionDataSource<T>`. Rejected: a source of
  either kind would still leave a synchronous disposer with a type that can't say which call works.
- A synchronous `Dispose()` that blocks on `DisposeAsync()`. Rejected: sync-over-async is banned and deadlocks under a
  synchronization context.
- A synchronous `Dispose()` that starts an owned async-only source's `DisposeAsync()` and doesn't wait. Rejected: a
  failure is lost, and the source may be still running when the process ends.
- Skipping an owned async-only source silently. Rejected: it leaks what the source holds, with no sign.

## Consequences

- A provider over each built-in source can be built, resolved and disposed synchronously in a container.
- A polling source disposed synchronously may run a last refresh callback after `Dispose()` returns, with a cancelled
  token, and the result is dropped. Callers that need the loop to have ended call `DisposeAsync()`.
- A custom source that only implements `IAsyncDisposable` can still be owned by a provider that is disposed with
  `DisposeAsync()`.

## References

- [BaseCollectionProvider.cs](../../src/NCode.LiveCollections/BaseCollectionProvider.cs)
- [PeriodicPollingCollectionDataSource.cs](../../src/NCode.LiveCollections/DataSources/PeriodicPollingCollectionDataSource.cs)
- [ICollectionDataSource.cs](../../src/NCode.LiveCollections.Abstractions/ICollectionDataSource.cs)
- [Own and dispose](../site/guides/own-and-dispose.mdx)
- [ADR-1002](1002-version-2-targets-only-supported-lts-and-renames-the-polling-delegates.md): Version 2 targets only a
  supported LTS and renames the polling delegates
- [ADR-1009](1009-owns-decides-who-disposes-a-data-source-or-its-items.md): owns decides who disposes a data source or
  its items
- [#115](https://github.com/NCodeGroup/LiveCollections/issues/115)
