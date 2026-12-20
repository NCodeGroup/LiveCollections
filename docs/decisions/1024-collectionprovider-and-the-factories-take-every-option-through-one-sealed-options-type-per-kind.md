# 1024. `CollectionProvider` and the factories take every option through one sealed options type per kind

- **Status:** Accepted (amends 1007; amended by 1027)
- **Date:** 2026-12-05
- **Deciders:** @polewskm (maintainer)

## Context

Two kinds of option sit on constructors that a caller of the factories doesn't reach:

- `BaseCollectionProvider<TItem, TCollection>`'s constructors take `additionalChangeTokenProducers`, which make a
  provider rebuild on a signal other than its data sources', such as a configuration reload (ADR-1007). Without a way
  through `CollectionProvider<TItem, TCollection>` and `ICollectionProviderFactory.Create`, a caller derives from
  `BaseCollectionProvider` to use them.
- `CompositeCollectionDataSource<T>` takes `CombineFunc` and `additionalChangeTokenProducers`. Without a way through
  `ICollectionDataSourceFactory.CreateComposite`, a caller using dependency injection who wants to remove duplicates or
  sort constructs the composite with `new`.

[#117](https://github.com/NCodeGroup/LiveCollections/issues/117) asks for every option to be reachable through
`CollectionProvider` and both factories, in a shape later options follow: the polling options of
[#102](https://github.com/NCodeGroup/LiveCollections/issues/102) and the factory members of the sources
[#96](https://github.com/NCodeGroup/LiveCollections/issues/96) adds.

In 3.x, both `Create` overloads, `CreateComposite` and both `CollectionProvider` constructors take `owns` as an optional
parameter. The build enforces the public API analyzers' RS0026, which allows at most one overload of a name with
optional parameters, and RS0027, which requires the overload with optional parameters to have the most parameters. The
C# conventions ask the same: an optional tail is explicit overloads, and a growing set of optional inputs is a type with
`init` properties.

## Decision

- Each kind that has optional settings gets one options type in `NCode.LiveCollections.Abstractions`, in the
  `NCode.LiveCollections` namespace, named after the type it configures with an `Options` suffix. It is a `sealed`
  class whose settings are `init` properties, each with a default, so a later setting is an added property, never a
  changed signature:
  - `CollectionProviderOptions` holds `AdditionalChangeTokenProducers`.
  - `CompositeCollectionDataSourceOptions<T>` holds `CombineFunc` and `AdditionalChangeTokenProducers`.
  - A later options type, such as the polling options of
    [#102](https://github.com/NCodeGroup/LiveCollections/issues/102), follows the same shape.
- `AdditionalChangeTokenProducers` is an `ImmutableArray<ISupportChangeToken>`, empty by default. A default
  `ImmutableArray<T>` counts as empty: it means the setting was never given. `CombineFunc` is `null` by default, which
  concatenates the sources' items in source order, as the composite does by default.
- Where a method or constructor of the factories or of `CollectionProvider` has an options overload, none of its
  overloads has an optional parameter. Each one that had an optional `owns` becomes three overloads:
  - one without `owns`, which passes the value the optional parameter defaulted to: `true` for a provider of one source,
    `false` for a provider of several sources and for a composite;
  - one with `bool owns`, the shipped signature without its default value;
  - one with `bool owns` and the options type, which isn't nullable: `null` throws an `ArgumentNullException`, as
    ADR-1017 says.

  `ICollectionProviderFactory.Create` has six overloads, `ICollectionDataSourceFactory.CreateComposite` three, and
  `CollectionProvider`'s constructors and the default factories match them one to one. A later option needs no further
  overload: it is a property of the options type. A factory method with one overload, such as `CreateStatic` or
  `CreatePeriodicPolling`, keeps its optional parameters until it gains an options type, as polling does under
  [#102](https://github.com/NCodeGroup/LiveCollections/issues/102), and then splits the same way.
- `owns` stays a parameter, outside the options type, because
  [#121](https://github.com/NCodeGroup/LiveCollections/issues/121) decides its meaning and its default.
- `BaseCollectionProvider` and `CompositeCollectionDataSource<T>` keep their constructors and `init` properties. They
  already reach every option, and a class derived from `BaseCollectionProvider` keeps compiling.
- A provider or composite never owns an extra producer: no `owns` value disposes one, as ADR-1009 says for
  `additionalChangeTokenProducers`.
- This amends ADR-1007: a provider's extra producers come from `BaseCollectionProvider`'s constructors or from
  `CollectionProviderOptions`, and a composite's from its constructor or from `CompositeCollectionDataSourceOptions<T>`.
- A class that implements `ICollectionProviderFactory` or `ICollectionDataSourceFactory` must add the overloads without
  `owns` and with options, so the change is breaking and ships in 4.0.0 with the other breaking stories, as ADR-1023
  decides. A caller's code compiles and binds as before, and its compiled calls keep working, since a parameter's
  default value is metadata that only the caller's compiler reads. Package validation's reports of the added interface
  members are recorded in the Abstractions package's `CompatibilitySuppressions.xml`.

## Options considered

- An optional `options = null` parameter added to the existing methods. Rejected: RS0026 and RS0027 fail the build, and
  the conventions allow optional parameters on one overload of a name at most.
- An optional parameter per setting, such as `combineFunc` and `additionalChangeTokenProducers`. Rejected: each later
  setting changes the interfaces' signatures again, and the analyzers reject it for the same reason.
- An overload per setting. Rejected: the overloads multiply with each setting.
- `owns` inside the options types. Rejected for now: [#121](https://github.com/NCodeGroup/LiveCollections/issues/121)
  decides what `owns` means and what it defaults to, and a
  setting that defaults differently by overload doesn't belong in one options type until it does.
- A `readonly record struct` for the options. Rejected: the conventions make options types `sealed` classes, and a
  struct's default value bypasses its property initializers.
- An `Action<TOptions>` callback. Rejected: an instance is simpler to build, pass and reuse, and the factories have no
  defaults of their own for a callback to adjust.
- Moving `BaseCollectionProvider`'s and the composite's constructors to the options types. Rejected: it breaks derived
  classes and callers of `new` and reaches no option they don't already reach.

## Consequences

- A caller using dependency injection sets a composite's `CombineFunc` and a provider's or composite's extra producers
  through the factories, with no derived class and no `new`.
- `CollectionProvider` and the default factories reach the same options with the same arguments.
- A later setting is one property on an options type: no interface member, overload or package validation suppression.
- The tests in `CollectionProviderTests`, `DefaultCollectionProviderFactoryTests` and
  `DefaultCollectionDataSourceFactoryTests` prove that an extra producer's signal rebuilds a provider made through
  `CollectionProvider` or the factory, and that a `CombineFunc` set through `CreateComposite` combines the sources. The
  guides [combine data sources](../site/guides/combine-data-sources.mdx) and
  [react to changes](../site/guides/react-to-changes.mdx) show both through the factories.
- Each factory interface has more members to implement.

## References

- [CollectionProviderOptions.cs](../../src/NCode.LiveCollections.Abstractions/CollectionProviderOptions.cs)
- [CompositeCollectionDataSourceOptions.cs](../../src/NCode.LiveCollections.Abstractions/CompositeCollectionDataSourceOptions.cs)
- [ICollectionProviderFactory.cs](../../src/NCode.LiveCollections.Abstractions/ICollectionProviderFactory.cs)
- [ICollectionDataSourceFactory.cs](../../src/NCode.LiveCollections.Abstractions/ICollectionDataSourceFactory.cs)
- [CollectionProvider.cs](../../src/NCode.LiveCollections/CollectionProvider.cs)
- [CollectionProviderTests.cs](../../tests/NCode.LiveCollections.Tests/CollectionProviderTests.cs)
- [DefaultCollectionProviderFactoryTests.cs](../../tests/NCode.LiveCollections.Tests/DefaultCollectionProviderFactoryTests.cs)
- [DefaultCollectionDataSourceFactoryTests.cs](../../tests/NCode.LiveCollections.Tests/DefaultCollectionDataSourceFactoryTests.cs)
- [Combine data sources](../site/guides/combine-data-sources.mdx)
- [React to changes](../site/guides/react-to-changes.mdx)
- [ADR-1007](1007-a-provider-rebuilds-its-collection-when-any-change-token-it-aggregates-signals.md): A provider
  rebuilds its collection when any change token it aggregates signals
- [ADR-1009](1009-owns-decides-who-disposes-a-data-source-or-its-items.md): owns decides who disposes a data source or
  its items
- [ADR-1017](1017-a-public-constructor-or-factory-method-rejects-a-null-argument-it-cannot-use.md): A public constructor
  or factory method rejects a null argument it cannot use
- [ADR-1023](1023-every-collection-provider-is-a-data-source-asdatasource-is-removed-and-the-breaking-stories-ship-together-as-4-0-0.md):
  Every collection provider is a data source, `AsDataSource()` is removed, and the breaking stories ship together as
  4.0.0
- [#117](https://github.com/NCodeGroup/LiveCollections/issues/117)
