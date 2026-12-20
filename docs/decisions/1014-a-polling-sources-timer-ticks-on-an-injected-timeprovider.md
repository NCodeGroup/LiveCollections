# 1014. A polling source's timer ticks on an injected TimeProvider

- **Status:** Accepted
- **Date:** 2026-12-04
- **Deciders:** @polewskm (maintainer)

## Context

The polling source's `PeriodicTimer` ticks on the system clock, so a test of polling code waits in real time, which the
template's test conventions forbid: such a test is slow and fails when the machine is busy. The C# conventions inject
`TimeProvider` for the clock and have the project that owns a feature register its framework dependencies with
`TryAdd*`. The need comes from [#74](https://github.com/NCodeGroup/LiveCollections/issues/74).

## Decision

The polling timer ticks on a `TimeProvider` that the composition root supplies, `TimeProvider.System` by default.

- `PeriodicPollingCollectionDataSource<TItem, TState>`
  ([PeriodicPollingCollectionDataSource.cs](../../src/NCode.LiveCollections/DataSources/PeriodicPollingCollectionDataSource.cs))
  takes an optional trailing `TimeProvider? timeProvider = null` and builds its `PeriodicTimer` on it, through the
  [`PeriodicTimer(TimeSpan, TimeProvider)`](https://learn.microsoft.com/dotnet/api/system.threading.periodictimer.-ctor)
  constructor; `null` means `TimeProvider.System`.
- `DefaultCollectionDataSourceFactory`
  ([DefaultCollectionDataSourceFactory.cs](../../src/NCode.LiveCollections/DefaultCollectionDataSourceFactory.cs)) has a
  constructor `DefaultCollectionDataSourceFactory(TimeProvider timeProvider)` beside the parameterless one, which uses
  `TimeProvider.System`. The constructor rejects `null` with `ArgumentNullException`, and `CreatePeriodicPolling` passes
  the clock to each source it creates.
- `AddLiveCollections()` ([DefaultRegistration.cs](../../src/NCode.LiveCollections/DefaultRegistration.cs)) calls
  `TryAddSingleton(TimeProvider.System)`, so a `TimeProvider` registered first wins, and the container picks the
  factory's `TimeProvider` constructor.
- `ICollectionDataSourceFactory.CreatePeriodicPolling` keeps its signature: the clock is application-wide.
- The tick, refresh and failure rules of
  [ADR-1010](1010-a-polling-refresh-reports-changed-or-unchanged-and-a-failure-goes-to-the-exception-handler.md) hold on
  any clock.
- Tests drive ticks with
  [`FakeTimeProvider.Advance`](https://learn.microsoft.com/dotnet/api/microsoft.extensions.time.testing.faketimeprovider),
  one interval per awaited refresh, because two ticks the loop hasn't taken yet collapse into one
  (`DefaultExceptionHandler_WhenRefreshThrows_EndsPolling` in
  [PeriodicPollingCollectionDataSourceTests.cs](../../tests/NCode.LiveCollections.Tests/DataSources/PeriodicPollingCollectionDataSourceTests.cs),
  `AddLiveCollections_WhenTimeProviderIsRegistered_PollingSourcesTickOnIt` in
  [DefaultRegistrationTests.cs](../../tests/NCode.LiveCollections.Tests/DefaultRegistrationTests.cs)).

## Options considered

- A `timeProvider` parameter on `ICollectionDataSourceFactory.CreatePeriodicPolling`. Rejected: every implementer
  changes, and the clock is application-wide.
- Only the source constructor. Rejected: code that uses the factory or DI can't reach it.
- An options type. Rejected: one setting doesn't need one.
- A source parameter, a factory constructor and a registration (chosen).

## Consequences

- An app or test registers a `TimeProvider` before `AddLiveCollections()` to change the clock of every polling source.
- `AddLiveCollections()` adds a `TimeProvider` registration the container may not have had.
- The members ship in 2.0.0, the major version
  [ADR-1002](1002-version-2-targets-only-supported-lts-and-renames-the-polling-delegates.md) prepares, so a defaulted
  constructor parameter breaks no released caller.

## References

- [PeriodicPollingCollectionDataSource.cs](../../src/NCode.LiveCollections/DataSources/PeriodicPollingCollectionDataSource.cs)
- [DefaultCollectionDataSourceFactory.cs](../../src/NCode.LiveCollections/DefaultCollectionDataSourceFactory.cs)
- [DefaultRegistration.cs](../../src/NCode.LiveCollections/DefaultRegistration.cs)
- [PeriodicPollingCollectionDataSourceTests.cs](../../tests/NCode.LiveCollections.Tests/DataSources/PeriodicPollingCollectionDataSourceTests.cs)
- [DefaultRegistrationTests.cs](../../tests/NCode.LiveCollections.Tests/DefaultRegistrationTests.cs)
- [PeriodicTimer(TimeSpan, TimeProvider)](https://learn.microsoft.com/dotnet/api/system.threading.periodictimer.-ctor) (read 2026-12-04)
- [FakeTimeProvider](https://learn.microsoft.com/dotnet/api/microsoft.extensions.time.testing.faketimeprovider) (read 2026-12-04)
- [ADR-1010](1010-a-polling-refresh-reports-changed-or-unchanged-and-a-failure-goes-to-the-exception-handler.md): A
  polling refresh reports Changed or Unchanged, and a failure goes to the exception handler
- [ADR-1002](1002-version-2-targets-only-supported-lts-and-renames-the-polling-delegates.md): Version 2 targets only a
  supported LTS and renames the polling delegates
