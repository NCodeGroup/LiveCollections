# 1017. A public constructor or factory method rejects a null argument it cannot use

- **Status:** Accepted (amended by 1023)
- **Date:** 2026-12-04
- **Deciders:** @polewskm (maintainer)

## Context

Only `DefaultCollectionDataSourceFactory(TimeProvider)` checked an argument for `null`. Every other public constructor
and factory method accepted `null` and failed later, or silently: a `null` refresh callback for a polling source threw a
`NullReferenceException` inside the polling loop, where the default handler rethrows it and the loop swallows it
([ADR-1010](1010-a-polling-refresh-reports-changed-or-unchanged-and-a-failure-goes-to-the-exception-handler.md)), so
polling ended with no error anywhere; a `null` collection factory threw on the first read of `Collection`; a `null` data
source or collection threw later, or from deep inside a constructor.

## Decision

- Each public or protected constructor of a provider or data source
  ([CollectionProvider.cs](../../src/NCode.LiveCollections/CollectionProvider.cs),
  [PeriodicPollingCollectionDataSource.cs](../../src/NCode.LiveCollections/DataSources/PeriodicPollingCollectionDataSource.cs)
  and the others beside them), each method of
  [DefaultCollectionDataSourceFactory](../../src/NCode.LiveCollections/DefaultCollectionDataSourceFactory.cs) and
  `DefaultCollectionProviderFactory`, and `AsDataSource` calls
  `ArgumentNullException.ThrowIfNull` before it uses a reference parameter that must not be `null`, so the exception
  names the parameter and is thrown at the call that passed it.
- It documents each with an `<exception cref="ArgumentNullException">` tag.
- A parameter that may be `null` stays as it is: `state`, `handleExceptionAsync` and `timeProvider` on the polling
  source.
- Only the argument itself is checked. A `null` element of a data source list, or a value other than `null` such as a
  polling interval, is outside this rule.
- A factory method checks its own arguments before it calls the constructor, so the check does not depend on which
  constructor it reaches.

## Options considered

- Leaving the failures where they surface. Rejected: the polling failure ends polling with no error anywhere.
- Checking only in the constructors and letting the factories delegate. Rejected: a factory's contract would then be
  whatever the constructor it calls happens to check.
- Checking each element of an enumerable argument. Rejected: it enumerates a lazy argument at a point the caller does not
  expect, and the elements fail on first use with a stack that names the data source.

## Consequences

- A caller that passed `null` now gets an `ArgumentNullException` where it called, instead of a later failure.
- Calls with valid arguments behave as before, and the public API is unchanged.
- The release is a patch. The template's ADR-0136 makes a change to validation that a consumer can observe a major
  version, and it means a change to what a supported input does. Every parameter this decision checks is annotated as
  non-nullable, so `null` was never a supported input: the nullable annotations already made it a compiler warning, and
  every path it took ended in an exception, a swallowed failure or a value that was never read. Making that contract
  hold at the call is a fix, as the issue's `bug` label says, and no call that was inside the contract changes.

## References

- [CollectionProvider.cs](../../src/NCode.LiveCollections/CollectionProvider.cs)
- [PeriodicPollingCollectionDataSource.cs](../../src/NCode.LiveCollections/DataSources/PeriodicPollingCollectionDataSource.cs)
- [DefaultCollectionDataSourceFactory.cs](../../src/NCode.LiveCollections/DefaultCollectionDataSourceFactory.cs)
- [ADR-1010](1010-a-polling-refresh-reports-changed-or-unchanged-and-a-failure-goes-to-the-exception-handler.md): A
  polling refresh reports Changed or Unchanged, and a failure goes to the exception handler
- [#109](https://github.com/NCodeGroup/LiveCollections/issues/109)
