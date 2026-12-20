# 1040. On a provider, an OnChange method group over IEnumerable is ambiguous, and no member is added for it

- **Status:** Accepted
- **Date:** 2026-12-05
- **Deciders:** @polewskm (maintainer)
- **Amends:** 1032

## Context

[ADR-1032](1032-the-consumer-helpers-extend-the-narrowest-receiver-and-watchasync-yields-only-the-latest-collection.md)
gives `OnChange` two receivers: `ICollectionDataSource<T>` with an `Action<IEnumerable<T>>` callback, and
`ICollectionProvider<TItem, TCollection>` with an `Action<TCollection>` callback. It says the provider member wins on a
provider, with no CS0121. The two members are in
[CollectionDataSourceWatchExtensions.cs](../../src/NCode.LiveCollections/CollectionDataSourceWatchExtensions.cs) and
[CollectionProviderWatchExtensions.cs](../../src/NCode.LiveCollections/CollectionProviderWatchExtensions.cs), added with
the other consumer helpers by [#99](https://github.com/NCodeGroup/LiveCollections/issues/99).

That holds for a lambda, for a delegate value and for `WatchAsync`. A method group whose parameter is
`IEnumerable<TItem>`, such as `provider.OnChange(Handle)`, converts to both callback types, because a method that takes
`IEnumerable<TItem>` also accepts a `TCollection`. Neither member is better, and C# reports CS0121.

## Decision

Keep ADR-1032's two members and add none for this case. On a provider, pass `OnChange` a lambda, a delegate, or a method
whose parameter is `TCollection`. Wrap a method over `IEnumerable<TItem>` in a lambda,
`provider.OnChange(items => Handle(items))`. The provider member's documentation and the react-to-changes guide's
pitfalls say so.

## Options considered

- A third provider member taking `Action<IEnumerable<TItem>>`. Rejected: every lambda then binds to it and gets
  `IEnumerable<TItem>` instead of `TCollection`, the weaker type ADR-1032 rejects.
- Another name for the provider member. Rejected: the same call reads the same on both receivers.
- The rule above (chosen).

## Consequences

- The compiler reports the case at build time, never at run time.
- Lambdas keep `TCollection`.
- A consumer that has a method over `IEnumerable<TItem>` writes one lambda to call it.

## References

- [ADR-1032](1032-the-consumer-helpers-extend-the-narrowest-receiver-and-watchasync-yields-only-the-latest-collection.md):
  The consumer helpers extend the narrowest receiver, and WatchAsync yields only the latest collection
- [CollectionProviderWatchExtensions.cs](../../src/NCode.LiveCollections/CollectionProviderWatchExtensions.cs)
- [CollectionDataSourceWatchExtensions.cs](../../src/NCode.LiveCollections/CollectionDataSourceWatchExtensions.cs)
- [#99](https://github.com/NCodeGroup/LiveCollections/issues/99)
