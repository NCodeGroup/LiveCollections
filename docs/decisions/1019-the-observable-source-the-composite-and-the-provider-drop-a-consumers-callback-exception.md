# 1019. The observable source, the composite and the provider drop a consumer's callback exception

- **Status:** Accepted (amends 1016)
- **Date:** 2026-12-04
- **Deciders:** @polewskm (maintainer)

## Context

[ADR-1016](1016-an-exception-from-a-consumers-change-callback-never-reaches-the-source-that-signalled.md) decides that
a source that signals drops an exception a consumer's change callback throws, and applies the rule to the polling
source. It leaves the observable source, the composite and the provider to this story.

Each of the three cancels its old `CancellationTokenSource` with `Cancel()`, which runs every consumer's callback and
throws an `AggregateException` holding whatever they threw:

- `ObservableCollectionDataSource<T>` cancels inside its `CollectionChanged` handler, so the code that called `Add`,
  `Remove` or another edit got the exception after the edit had been applied.
- `CompositeCollectionDataSource<T>` and `BaseCollectionProvider<TItem, TCollection>` cancel inside the callback they
  registered on a producer's token through `ChangeToken.OnChange`, so the exception passed up into the producer, and
  from the observable source out to the editor, wrapped once more by each `Cancel`.

A provider's rebuild (`CreateCollection`) and a composite's `CombineFunc` are consumer callbacks of the source below
them, so a rebuild that throws was surfaced to the editor of the collection at the bottom of the chain, and nowhere
else.

## Decision

- `ObservableCollectionDataSource<T>`, `CompositeCollectionDataSource<T>` and `BaseCollectionProvider<TItem, TCollection>`
  catch the `AggregateException` that `Cancel()` throws and drop it, as ADR-1016 says. The edit of an
  `ObservableCollection<T>` never throws what a consumer's callback threw, and every other consumer's callback still
  runs, because `Cancel()` runs all of them before it throws.
- The collection and the change token are replaced before the callbacks run, as ADR-1011 says, so a callback that
  throws leaves the source in the state it would have had otherwise. A rebuild that throws keeps the previous
  collection and the current token, as [#107](https://github.com/NCodeGroup/LiveCollections/issues/107) made it, and the
  source below it drops the exception rather than passing it on.
- The three classes' XML docs and `docs/site/guides/react-to-changes.mdx` say this.
- The change is not a breaking change, and ships as a patch release:
  - No public signature changes.
  - What changes is a defect the epic names: an exception from code that is not the editor's leaked into the edit,
    after the edit had been applied, so the edit looked failed when it was not. Nothing documented the exception, and
    ADR-1016, which the polling source already applies as a patch release, ruled it out for every source.
  - A caller affected is one that caught `AggregateException` from `Add` to learn that a consumer or a rebuild failed.
    Such a caller read an accident, and the rule gives it no replacement here: reporting these exceptions to a hook is
    a new capability that [#101](https://github.com/NCodeGroup/LiveCollections/issues/101) adds. Until then a consumer
    that wants to see its own failures catches them in its callback, and a provider whose `CreateCollection` can fail
    handles that inside it.
  - It stays within ADR-1002's single 2.0.0 break and the epic's rule that only a breaking change waits for 3.0.0, so
    no departure from the template's ADR-0136 deprecate-then-remove rule is recorded here.

## Options considered

- Rethrowing, as `Cancel()` does. Rejected: the editor of a collection can't act on a consumer's bug.
- Marking the change breaking and holding it for 3.0.0. Rejected: the behavior it changes was a defect that no document
  promised, and ADR-1016 shipped the same rule for the polling source as a patch.
- Dropping the exception with `CancelAsync` instead. Rejected: it also gathers the exceptions into an
  `AggregateException`, and a synchronous `Cancel()` keeps the callbacks running on the signalling thread, as ADR-1011
  has them.

## Consequences

- A rebuild that throws is silent: the previous collection and the current token stay until the next signal rebuilds
  them, and no caller sees why.
- Every source in this library that signals follows ADR-1016.

## References

- [ObservableCollectionDataSource.cs](../../src/NCode.LiveCollections/DataSources/ObservableCollectionDataSource.cs)
- [CompositeCollectionDataSource.cs](../../src/NCode.LiveCollections/DataSources/CompositeCollectionDataSource.cs)
- [BaseCollectionProvider.cs](../../src/NCode.LiveCollections/BaseCollectionProvider.cs)
- [ObservableCollectionDataSourceTests.cs](../../tests/NCode.LiveCollections.Tests/DataSources/ObservableCollectionDataSourceTests.cs)
- [CompositeCollectionDataSourceTests.cs](../../tests/NCode.LiveCollections.Tests/DataSources/CompositeCollectionDataSourceTests.cs)
- [BaseCollectionProviderTests.cs](../../tests/NCode.LiveCollections.Tests/BaseCollectionProviderTests.cs)
- [ADR-1016](1016-an-exception-from-a-consumers-change-callback-never-reaches-the-source-that-signalled.md): An
  exception from a consumer's change callback never reaches the source that signalled
- [ADR-1011](1011-reads-take-no-lock-and-rebuilds-run-one-at-a-time-under-the-providers-lock.md): Reads take no lock,
  and rebuilds run one at a time under the provider's lock
- [#112](https://github.com/NCodeGroup/LiveCollections/issues/112)
