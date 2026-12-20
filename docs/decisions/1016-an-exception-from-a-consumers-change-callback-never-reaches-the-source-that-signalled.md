# 1016. An exception from a consumer's change callback never reaches the source that signalled

- **Status:** Accepted (amended by 1019)
- **Date:** 2026-12-04
- **Deciders:** @polewskm (maintainer)
- **Amends:** 1010, 1011

## Context

A source signals by cancelling the `CancellationTokenSource` behind its change token. That runs every callback a
consumer registered on the token: a provider's rebuild (`CreateCollection`), a composite's `CombineFunc`, or a callback a
caller passed to `RegisterChangeCallback`. `CancellationTokenSource.CancelAsync` runs all of them, then throws an
`AggregateException` holding whatever they threw.

In `PeriodicPollingCollectionDataSource<TItem, TState>` that call sits inside the `try` that guards the refresh, so a
consumer's exception reached `HandleExceptionCallback` as if the refresh had failed. With the default handler, which
rethrows ([ADR-1010](1010-a-polling-refresh-reports-changed-or-unchanged-and-a-failure-goes-to-the-exception-handler.md)),
polling ended after the first signal, and every other consumer of the source stopped getting updates with no error
anywhere. The same call is in every source that signals ([ADR-1011](1011-reads-take-no-lock-and-rebuilds-run-one-at-a-time-under-the-providers-lock.md)).

## Decision

- A consumer's change callback is the consumer's code. An exception it throws stays with the consumer: a source that
  signals catches it, drops it, and goes on as if the callback had returned. It never reaches the source's exception
  handler, never ends polling, never fails the signal, and never stops another consumer's callback, because every
  callback runs.
- This holds for every source in this library that signals. A callback that wants to observe its own failures catches
  them itself.
- `HandleExceptionCallback` receives only what the refresh throws, the exceptions ADR-1010 names, never one from a
  consumer's callback
  (`ConsumerCallbackException_DoesNotEndPolling_WhenUsingDefaultHandler`,
  `ConsumerCallbackException_IsNotPassedToExceptionHandler`). A refresh that throws still goes to the handler, with
  or without a consumer's callback that throws
  (`RefreshException_IsPassedToExceptionHandler`, `RefreshException_IsStillHandled_AfterConsumerCallbackThrew`).
- The collection and the change token are replaced before the callbacks run, as ADR-1011 says, so a callback that
  throws leaves the source in the state it would have had otherwise
  (`ConsumerCallbackException_StillUpdatesCollectionAndChangeToken`, `ConsumerCallbackException_StillSignalsOtherConsumers`).
- The polling source applies this now. The observable source, the composite and the provider apply it in their own
  story ([#112](https://github.com/NCodeGroup/LiveCollections/issues/112),
  [ADR-1019](1019-the-observable-source-the-composite-and-the-provider-drop-a-consumers-callback-exception.md)).

## Options considered

- Rethrowing to the signaller, as `CancelAsync` does. Rejected: the signaller can't act on a consumer's bug, and in
  the polling source it ends polling for everyone.
- Passing the exception to the polling source's handler. Rejected: ADR-1010 defines the handler as the place
  for a failed refresh, and a consumer's callback isn't the refresh.
- Letting it escape on a thread-pool thread. Rejected: it takes the process down for a bug in one consumer.
- Dropping it in the source (chosen). Reporting such exceptions to a consumer-facing hook is a new capability, which
  [#101](https://github.com/NCodeGroup/LiveCollections/issues/101) adds on top of this rule.

## Consequences

- A consumer callback that throws is silent unless it logs the failure itself, as an exception from a handler that ends
  polling already is ([ADR-1010](1010-a-polling-refresh-reports-changed-or-unchanged-and-a-failure-goes-to-the-exception-handler.md)).
- Every consumer of a source keeps getting updates when one consumer's callback throws.

## References

- [PeriodicPollingCollectionDataSource.cs](../../src/NCode.LiveCollections/DataSources/PeriodicPollingCollectionDataSource.cs)
- [PeriodicPollingCollectionDataSourceTests.cs](../../tests/NCode.LiveCollections.Tests/DataSources/PeriodicPollingCollectionDataSourceTests.cs)
- [CancellationTokenSource.CancelAsync](https://learn.microsoft.com/dotnet/api/system.threading.cancellationtokensource.cancelasync) (read 2026-12-04)
- [ADR-1010](1010-a-polling-refresh-reports-changed-or-unchanged-and-a-failure-goes-to-the-exception-handler.md): A
  polling refresh reports Changed or Unchanged, and a failure goes to the exception handler
- [ADR-1011](1011-reads-take-no-lock-and-rebuilds-run-one-at-a-time-under-the-providers-lock.md): Reads take no lock,
  and rebuilds run one at a time under the provider's lock
- [#108](https://github.com/NCodeGroup/LiveCollections/issues/108)
