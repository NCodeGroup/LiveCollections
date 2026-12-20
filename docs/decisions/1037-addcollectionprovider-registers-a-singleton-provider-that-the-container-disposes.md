# 1037. AddCollectionProvider registers a singleton provider that the container disposes

- **Status:** Accepted
- **Date:** 2026-12-05
- **Deciders:** @polewskm (maintainer)

## Context

A host that wants a provider in its container writes the registration by hand: it calls `AddLiveCollections()` so that
`ICollectionProviderFactory` resolves, then registers `ICollectionProvider<TItem, TCollection>` with a factory delegate
that resolves the factory and builds the provider from it. Each host repeats those two steps and chooses a lifetime for
itself, and a wrong lifetime rebuilds a collection that should be cached.
[#104](https://github.com/NCodeGroup/LiveCollections/issues/104) asks for a helper that registers a provider in one
call.

A provider is `IDisposable` and `IAsyncDisposable`, and `Dispose` never waits
([ADR-1022](1022-providers-and-built-in-data-sources-are-both-idisposable-and-iasyncdisposable-and-dispose-never-waits.md)).
So a container that created a provider can dispose it through either interface. The helper joins
`AddLiveCollections()` in the `extension(IServiceCollection serviceCollection)` block of
[DefaultRegistration.cs](../../src/NCode.LiveCollections/DefaultRegistration.cs). That method only adds a registration
when none exists, so it never overwrites a host's own services. A provider is an
`ICollectionProvider<TItem, TCollection>`, declared in
[ICollectionProvider.cs](../../src/NCode.LiveCollections.Abstractions/ICollectionProvider.cs), and a data source passed
to it is disposed only when the provider owns it
([ADR-1027](1027-owns-means-the-data-sources-a-provider-or-composite-is-given-and-defaults-to-true-and-disposeitems-disposes-a-sources-items.md)).

## Decision

- `DefaultRegistration` declares two methods beside `AddLiveCollections()`, in the same
  `extension(IServiceCollection serviceCollection)` block:
  - `IServiceCollection AddCollectionProvider<TItem, TCollection>(Func<IServiceProvider, ICollectionProvider<TItem, TCollection>> factory)`
  - `IServiceCollection AddKeyedCollectionProvider<TItem, TCollection>(object? serviceKey, Func<IServiceProvider, object?, ICollectionProvider<TItem, TCollection>> factory)`
- Each method has the type parameters and the constraints of `ICollectionProvider<TItem, TCollection>`, so `TCollection`
  is an `IEnumerable<TItem>`. A `null` factory throws `ArgumentNullException`
  ([ADR-1017](1017-a-public-constructor-or-factory-method-rejects-a-null-argument-it-cannot-use.md)).
- Each method registers `ICollectionProvider<TItem, TCollection>` as a singleton built by `factory`, with `AddSingleton`
  and `AddKeyedSingleton` semantics, not `TryAdd*`. Every call adds a registration, and the last registration wins a
  single resolution, as in Microsoft's container. The registration is the consumer's own, not a library default.
- Each method registers no other service type. In particular it does not register `ICollectionDataSource<TItem>`, so
  `IEnumerable<ICollectionDataSource<TItem>>` does not pick providers up.
- Each method also calls `AddLiveCollections()`, which only adds missing registrations, so the factory delegate can
  resolve `ICollectionProviderFactory` whether or not the host called `AddLiveCollections()`.
- The lifetime is singleton, because a provider caches its collection and subscribes to its sources, and a scoped or
  transient provider rebuilds that collection for each scope or resolution. The container creates the provider, so the
  container disposes it: with `Dispose()` when the container is disposed synchronously and with `DisposeAsync()` when
  it is disposed asynchronously, as ADR-1022 decides.
- A data source that the factory delegate resolves from the container is passed to the provider with `owns: false`,
  as ADR-1027 decides, because the container owns that source and disposes it itself.

## Options considered

- `TryAdd*` semantics, as `AddLiveCollections()` has. Rejected: a library default is something a host replaces, but this
  registration is the host's own, and a second call that is silently dropped hides a mistake.
- A scoped lifetime. Rejected: the provider caches one collection for every reader, so a scope would rebuild it and
  subscribe to the sources again.
- Also registering the provider as an `ICollectionDataSource<TItem>`. Rejected: it would join every aggregation of that
  item type that resolves `IEnumerable<ICollectionDataSource<TItem>>`.

## Consequences

- One call registers a provider, and the container disposes it, whichever way the container is disposed.
- A host that replaces a provider registers after the call, and the last registration wins a single resolution.
- A host that wants a data source registered in the container registers it itself.

## References

- [DefaultRegistration.cs](../../src/NCode.LiveCollections/DefaultRegistration.cs)
- [ICollectionProvider.cs](../../src/NCode.LiveCollections.Abstractions/ICollectionProvider.cs)
- [ADR-1017](1017-a-public-constructor-or-factory-method-rejects-a-null-argument-it-cannot-use.md): A public constructor
  or factory method rejects a null argument it cannot use
- [ADR-1022](1022-providers-and-built-in-data-sources-are-both-idisposable-and-iasyncdisposable-and-dispose-never-waits.md):
  Providers and built-in data sources are both `IDisposable` and `IAsyncDisposable`, and `Dispose` never waits
- [ADR-1027](1027-owns-means-the-data-sources-a-provider-or-composite-is-given-and-defaults-to-true-and-disposeitems-disposes-a-sources-items.md):
  `owns` means the data sources a provider or composite is given and defaults to `true`, and `disposeItems` disposes a
  source's items
- [#104](https://github.com/NCodeGroup/LiveCollections/issues/104)
