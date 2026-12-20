# 1026. The public leaf types are sealed, and `INullChangeToken` is removed

- **Status:** Accepted
- **Date:** 2026-12-05
- **Deciders:** @polewskm (maintainer)

## Context

`.github/instructions/csharp.instructions.md` sets two rules for the public API that the 2.x and 3.x types miss. They
stayed because fixing them breaks callers:

- "A public leaf type is `sealed`; a public type designed for consumers to derive from is not."
  `CollectionProvider<TItem, TCollection>`, `DefaultCollectionDataSourceFactory` and `DefaultCollectionProviderFactory`
  are public and unsealed, and have no virtual members of their own, so deriving from them adds nothing.
  `BaseCollectionProvider<TItem, TCollection>` is the type designed for derivation.
- "Interfaces exist for replaceable DI seams or read-only slices, not for data." `INullChangeToken` is a marker
  interface over `IChangeToken` that nothing in the library consumes. `AddLiveCollections()` registers
  `NullChangeToken.Singleton` under it, and the `CreateStatic` docs name it. A token that never signals isn't a seam
  anyone replaces.

`NullChangeToken`, the class that implements it, has a public constructor although its docs ask callers to use
`Singleton` instead, and `Singleton` is typed as the class, which adds nothing to `IChangeToken`.

## Decision

- `CollectionProvider<TItem, TCollection>`, `DefaultCollectionDataSourceFactory` and `DefaultCollectionProviderFactory`
  are `sealed`. `BaseCollectionProvider<TItem, TCollection>` stays open: a provider that builds its collection another
  way derives from it and overrides `CreateCollection`. `CollectionProvider`'s override of `CreateCollection` stays, but
  as a protected member of a sealed type it is no longer public API.
- The default factories stay public, since callers construct them without a container, such as
  `new DefaultCollectionDataSourceFactory(time)` in the polling guide.
- `INullChangeToken` is removed, and `AddLiveCollections()` no longer registers a token. It registers no `IChangeToken`
  in its place: it registers `TimeProvider.System`, unless a `TimeProvider` is registered, and the two factories.
- `NullChangeToken` implements `IChangeToken`. Its constructor is private, and `Singleton`, typed as `IChangeToken`, is
  its one instance: the token every source that never changes returns, the static source included.
- The change breaks callers in four ways: a class derived from one of the three sealed types, a reference to
  `INullChangeToken` or a resolution of it from the container, a `NullChangeToken` variable assigned from `Singleton`,
  and `new NullChangeToken()`. It ships in 4.0.0 with the other breaking stories of
  [#105](https://github.com/NCodeGroup/LiveCollections/issues/105), with no `[Obsolete]` 3.x release first, as
  [ADR-1023](1023-every-collection-provider-is-a-data-source-asdatasource-is-removed-and-the-breaking-stories-ship-together-as-4-0-0.md)
  decides, and so departs from the template's
  [ADR-0136](project-template/0136-packages-follow-semantic-versioning-and-the-assembly-version-moves-only-with-the-major.md)
  deprecate-then-remove rule, as ADR-1002, ADR-1022 and ADR-1023 did.
- The intended breaks against the 2.0.0 package validation baseline are recorded in each package's
  `CompatibilitySuppressions.xml`: the removed interface, the sealed types, `NullChangeToken`'s removed constructor,
  changed `Singleton` getter and dropped interface.
- `AddLiveCollections_RegistersOnlyTheTimeProviderAndTheFactories` lists the service types `AddLiveCollections()`
  registers, so a token registration that returns fails it. Sealing gets no test: a test that reads `Type.IsSealed`
  restates the declaration, which the build, `PublicAPI.Unshipped.txt` and the suppressions already record.

## Options considered

- Marking `INullChangeToken` and the unsealed types `[Obsolete]` in a 3.x release first. Rejected: ADR-1023 ships no 3.x
  release while 4.0.0's stories wait, and sealing a type can't be deprecated.
- Keeping `INullChangeToken`. Rejected: no code consumes it, and an interface that marks data breaks the conventions'
  rule on interfaces.
- Registering `NullChangeToken.Singleton` as `IChangeToken`. Rejected: a container that hands out one token for every
  `IChangeToken` dependency would hide a missing registration behind a token that never signals.
- Keeping `Singleton` typed as `NullChangeToken`, with a public constructor. Rejected: the class has no members beyond
  `IChangeToken`'s, and a second instance only breaks a reference comparison with `Singleton`.
- Making the default factories internal. Rejected: callers construct them without a container.

## Consequences

- A class derived from `CollectionProvider<TItem, TCollection>` derives from `BaseCollectionProvider<TItem, TCollection>`
  instead, and one derived from a default factory implements its interface.
- Code that names `INullChangeToken` names `IChangeToken`, and code that resolves it from the container uses
  `NullChangeToken.Singleton`.
- Every token that never signals in the library is the one `NullChangeToken.Singleton`.

## References

- [CollectionProvider.cs](../../src/NCode.LiveCollections/CollectionProvider.cs)
- [DefaultCollectionDataSourceFactory.cs](../../src/NCode.LiveCollections/DefaultCollectionDataSourceFactory.cs)
- [DefaultCollectionProviderFactory.cs](../../src/NCode.LiveCollections/DefaultCollectionProviderFactory.cs)
- [NullChangeToken.cs](../../src/NCode.LiveCollections/NullChangeToken.cs)
- [DefaultRegistration.cs](../../src/NCode.LiveCollections/DefaultRegistration.cs)
- [DefaultRegistrationTests.cs](../../tests/NCode.LiveCollections.Tests/DefaultRegistrationTests.cs)
- [ADR-1023](1023-every-collection-provider-is-a-data-source-asdatasource-is-removed-and-the-breaking-stories-ship-together-as-4-0-0.md):
  Every collection provider is a data source, `AsDataSource()` is removed, and the breaking stories ship together as
  4.0.0
- [#120](https://github.com/NCodeGroup/LiveCollections/issues/120)
