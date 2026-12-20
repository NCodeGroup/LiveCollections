# 1010. A polling refresh reports Changed or Unchanged, and a failure goes to the exception handler

- **Status:** Accepted (amended by 1016, 1034, 1036)
- **Date:** 2026-12-04
- **Deciders:** @polewskm (maintainer)

## Context

A polled source can't tell whether data changed without the caller's own comparison, such as an ETag or a version
column, and a remote call fails at times. The delegate names follow
[ADR-1002](1002-version-2-targets-only-supported-lts-and-renames-the-polling-delegates.md).

## Decision

- `RefreshCollectionCallback<TItem, TState>` receives the constructor's `state` (`PeriodicRefresh_PassesStateToDelegate`),
  `current`, the collection last stored, which is the initial one or the last changed one
  (`PeriodicRefresh_PassesCurrentCollectionToDelegate`), and a token that `DisposeAsync` cancels
  (`DisposeAsync_CancelsRefreshDelegate`).
- It returns a `RefreshCollectionResult<TItem>`, whose `IsChanged` is `NewCollection != null`.
  `RefreshCollectionResultFactory.Unchanged<TItem>()`, the default value, keeps the collection and signals nothing
  (`PeriodicRefresh_DoesNotUpdateCollection_WhenRefreshReturnsUnchanged`,
  `ChangeToken_DoesNotSignal_WhenRefreshReturnsUnchanged`). `Changed(newCollection)` stores `newCollection` as given and
  signals, with no comparison to `current` (`ChangeToken_SignalsChange_WhenRefreshReturnsChanged`).
- A `PeriodicTimer` made in the constructor ticks every `refreshInterval`. The first refresh follows the first tick.
  Refreshes run one after another on one thread-pool task and never overlap. A tick that falls during a refresh is kept,
  so the next refresh then starts at once.
- `HandleExceptionCallback` receives each exception the refresh throws, as an `ExceptionDispatchInfo`, with the same
  token (`RefreshException_IsPassedToExceptionHandler`), except an `OperationCanceledException` thrown while that token
  is cancelled, whichever token the exception carries, which ends polling
  (`RefreshCancellation_FromLinkedTokenDuringDispose_DoesNotCallExceptionHandler`). One thrown while the token is not
  cancelled still goes to the handler (`RefreshCancellation_FromUnrelatedToken_ReachesExceptionHandler`). A handler that
  returns keeps the collection and polling goes on
  (`RefreshException_ContinuesPolling_WhenHandlerDoesNotRethrow`, `RefreshException_PreservesCollection_WhenExceptionOccurs`).
  A handler that throws ends polling, and the exception is swallowed.
- Without a handler, `DefaultHandleExceptionAsync` rethrows, so the first failure ends polling.

## Options considered

- Comparing collections inside the data source. Rejected: only the caller knows what equality means.
- Returning a nullable collection. Rejected: a named result says which case it is.
- A default handler that swallows the failure and polls on. Rejected: a failure no one handles would repeat unseen.
- A result type, a handler, and a default that stops (chosen).

## Consequences

- Once polling ends, consumers see no signal and no exception, and the collection stays as last stored. A caller that
  wants retries passes a handler that logs and returns.
- A refresh slower than the interval is followed at once by the next.

## References

- [HandleExceptionCallback.cs](../../src/NCode.LiveCollections.Abstractions/PeriodicPolling/HandleExceptionCallback.cs)
- [RefreshCollectionCallback.cs](../../src/NCode.LiveCollections.Abstractions/PeriodicPolling/RefreshCollectionCallback.cs)
- [RefreshCollectionResult.cs](../../src/NCode.LiveCollections.Abstractions/PeriodicPolling/RefreshCollectionResult.cs)
- [RefreshCollectionResultFactory.cs](../../src/NCode.LiveCollections.Abstractions/PeriodicPolling/RefreshCollectionResultFactory.cs)
- [PeriodicPollingCollectionDataSource.cs](../../src/NCode.LiveCollections/DataSources/PeriodicPollingCollectionDataSource.cs)
- [PeriodicPollingCollectionDataSourceTests.cs](../../tests/NCode.LiveCollections.Tests/DataSources/PeriodicPollingCollectionDataSourceTests.cs)
- [PeriodicTimer](https://learn.microsoft.com/dotnet/api/system.threading.periodictimer) (read 2026-12-04)
- [ADR-1002](1002-version-2-targets-only-supported-lts-and-renames-the-polling-delegates.md): Version 2 targets only a
  supported LTS and renames the polling delegates
- [ADR-1008](1008-data-comes-from-static-observable-composite-and-periodic-polling-sources.md): Data comes from static,
  observable, composite and periodic polling sources
- [#52](https://github.com/NCodeGroup/Collections.Providers/issues/52)
