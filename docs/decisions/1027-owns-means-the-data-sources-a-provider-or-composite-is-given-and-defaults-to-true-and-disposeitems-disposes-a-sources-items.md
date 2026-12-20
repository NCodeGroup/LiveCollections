# 1027. `owns` means the data sources a provider or composite is given and defaults to `true`, and `disposeItems` disposes a source's items

- **Status:** Accepted (supersedes 1009, amends 1018, 1024)
- **Date:** 2026-12-05
- **Deciders:** @polewskm (maintainer)

## Context

[ADR-1009](1009-owns-decides-who-disposes-a-data-source-or-its-items.md) gave `owns` three meanings and two defaults:

| Where | `owns` meant | Default |
| --- | --- | --- |
| `ICollectionProviderFactory.Create` with one data source, and the matching constructors | dispose the data source | `true` |
| `Create` with several data sources, `CreateComposite`, `CompositeCollectionDataSource<T>.Owns` and the matching constructors | dispose each data source | `false` |
| `CreateStatic`, `CreateObservable` and their constructors | dispose the *items*, which the caller may still hold in its own `ObservableCollection<T>` | `true` |

So moving from one source to two silently changed who disposed it, and wrapping a caller's `ObservableCollection<T>`
disposed items the caller hadn't given away. The site's page on owning and disposing spent its pitfalls on these
differences. [#121](https://github.com/NCodeGroup/LiveCollections/issues/121) asks for one meaning and one default
across every factory method and constructor, with a separate, explicitly named option for a source's items.

[ADR-1018](1018-an-owning-static-or-observable-source-disposes-each-item-that-implements-idisposable-at-run-time.md)
decided which items an owning static or observable source disposes.
[ADR-1024](1024-collectionprovider-and-the-factories-take-every-option-through-one-sealed-options-type-per-kind.md)
split each method with an optional `owns` into overloads whose overload without `owns` passed the old default, and left
`owns`'s meaning and default to this record.

## Decision

- `owns` means one thing: whether a provider or a composite disposes the data sources it is given. Every overload or
  constructor without it passes `true`, for one data source and for several alike:
  - `ICollectionProviderFactory.Create`, `CollectionProvider<TItem, TCollection>`'s constructors and
    `DefaultCollectionProviderFactory`, with one source or several
    (`Create_SingleDataSource_DefaultOwnsIsTrue`, `Create_MultipleDataSources_DefaultOwnsIsTrue`,
    `DisposeAsync_WithSingleDataSourceAndNoOwns_DisposesDataSource`,
    `DisposeAsync_WithMultipleDataSourcesAndNoOwns_DisposesDataSources`);
  - `ICollectionDataSourceFactory.CreateComposite` and `CompositeCollectionDataSource<T>.Owns`, which defaults to
    `true` (`CreateComposite_DefaultOwnsTrue_DisposesDataSources`, `Owns_DefaultsToTrue`,
    `Dispose_WithDefaultOwns_DisposesDataSources`);
  - `BaseCollectionProvider<TItem, TCollection>`'s constructors
    (`Constructor_WithSingleDataSourceAndNoOwns_DisposesItOnDisposeAsync`,
    `Constructor_WithMultipleDataSourcesAndNoOwns_DisposesThemOnDisposeAsync`,
    `Constructor_WithMultipleDataSourcesAndNoOwns_DisposesThemOnDispose`).

  This follows .NET's own wrappers, such as `StreamReader`, `GZipStream` and `HttpClient`, which own what they are
  given unless told to leave it open, and it means a source made for a provider, such as a polling source, never
  outlives it. A caller passes `owns: false` for a source that the dependency injection container or the caller still
  uses (`DisposeAsync_DoesNotDisposeUnownedDataSource`, `Dispose_DoesNotDisposeUnownedDataSources`).
- `BaseCollectionProvider<TItem, TCollection>`'s four constructors with an optional `owns` become eight with none, as
  ADR-1024 did for `Create`: one source, one source with extra producers, several sources, and several with extra
  producers each have an overload without `owns`, which passes `true`, and one with `bool owns`. The public API
  analyzers' RS0026 rejects changing a default on overloads with optional parameters, and the explicit overloads keep
  `base(dataSource)` and `base(dataSources, owns: false)` compiling.
- A static or observable source is given a collection, which it never disposes, so it has no `owns`. An explicitly
  named `bool disposeItems = false` takes its place on `StaticCollectionDataSource<T>`'s and
  `ObservableCollectionDataSource<T>`'s constructors and on `CreateStatic` and `CreateObservable`, each a method with
  one overload, which keeps its optional parameter as ADR-1024 allows. With `true`, disposing the source disposes each
  item that implements `IDisposable` at run time, whatever `T` is declared as, as ADR-1018 decided
  (`Constructor_WithDisposeItemsTrue_DisposesItems`, `Dispose_WithDisposeItems_DisposesItems_WhenDeclaredTypeIsObject`
  in both source test files). By default it disposes none, so wrapping a caller's `ObservableCollection<T>` never
  disposes the caller's items (`Constructor_DisposeItemsDefaultsToFalse`, `CreateStatic_DefaultDisposeItemsIsFalse`,
  `CreateObservable_DefaultDisposeItemsIsFalse`). This amends ADR-1018, whose "owning" source is one constructed with
  `disposeItems: true`.
- `owns` stays a parameter, outside `CollectionProviderOptions` and `CompositeCollectionDataSourceOptions<T>`. With one
  default it could move there, but the options overloads already take it, and moving it would change every signature
  again for no behavior. This settles the question ADR-1024 left open, and amends its overloads without `owns`, which
  pass `true` everywhere.
- These rules of ADR-1009, as ADR-1018, ADR-1021, ADR-1022 and ADR-1023 amended it, still hold, and this record carries
  them:
  - A provider or composite never disposes an extra change token producer, whatever `owns` says
    (`DisposeAsync_WithExtraProducerThatIsADataSource_DoesNotDisposeProducer`).
  - A polling source owns neither its state nor its items. `DisposeAsync` cancels the refresh's token, waits for the
    polling loop and empties the collection, and `Dispose` cancels without waiting (`DisposeAsync_StopsPeriodicPolling`,
    `DisposeAsync_CancelsRefreshDelegate`, `DisposeAsync_ClearsCollection`), as
    [ADR-1022](1022-providers-and-built-in-data-sources-are-both-idisposable-and-iasyncdisposable-and-dispose-never-waits.md)
    says.
  - An owning provider or composite disposes an inner provider like any other source
    (`Create_WhenOuterOwnsInnerProvider_DisposesInnerProvider`), as
    [ADR-1023](1023-every-collection-provider-is-a-data-source-asdatasource-is-removed-and-the-breaking-stories-ship-together-as-4-0-0.md)
    says.
  - Disposal is idempotent (`DisposeAsync_IsIdempotent`, `Dispose_IsIdempotent`), and after it `Collection` throws
    `ObjectDisposedException` on every source, the static one included
    (`Dispose_CollectionThrowsObjectDisposedException_AfterDispose`).
- The change is breaking, since it changes what code written against 3.x does: a provider over several sources and a
  composite dispose their sources unless given `owns: false`, a static or observable source disposes its items only
  with `disposeItems: true`, a call that names `owns:` on a static or observable source doesn't compile, and a class
  derived from `BaseCollectionProvider` that calls `base(dataSources)` owns them. It ships in 4.0.0 with the other
  breaking stories of [#105](https://github.com/NCodeGroup/LiveCollections/issues/105), with no `[Obsolete]` 3.x
  release first, as ADR-1023 decides, and so departs from the template's
  [ADR-0136](project-template/0136-packages-follow-semantic-versioning-and-the-assembly-version-moves-only-with-the-major.md)
  deprecate-then-remove rule, as ADR-1002, ADR-1022 and ADR-1023 did. Package validation reports no break against the
  2.0.0 baseline for it, since a parameter's name and default value aren't part of the binary signature, so neither
  package's `CompatibilitySuppressions.xml` changes.

## Options considered

- One default of `false` everywhere. Rejected: a source made for a provider, such as a polling source, would outlive it
  and keep polling unless every caller remembered `owns: true`, and .NET's wrappers own what they are given. A source
  the container owns is the case that names itself, with `owns: false`.
- Keeping a default per kind of overload. Rejected: moving from one source to two silently changes who disposes it,
  which is what #121 asks to end.
- Keeping `owns` on static and observable sources for their items. Rejected: one word with two meanings is the problem,
  and the items are not what the source is given.
- Dropping item disposal. Rejected: a static source of connections made for one provider still needs a way to close
  them with it.
- Moving `owns` into the options types. Rejected: it changes every signature again and gains nothing a parameter lacks.
- Explicit overloads for `CreateStatic` and `CreateObservable`. Rejected: a method with one overload keeps its optional
  parameter until it gains an options type, as ADR-1024 decides.

## Consequences

- A provider, one source or several, and a composite dispose the sources they are given unless told `owns: false`.
  Sources resolved from a DI container are passed with `owns: false`, as the readme's sample does.
- A static or observable source never disposes its items unless constructed with `disposeItems: true`.
- The site's [own and dispose](../site/guides/own-and-dispose.mdx),
  [data sources and ownership](../site/concepts/data-sources-and-ownership.mdx) and
  [combine data sources](../site/guides/combine-data-sources.mdx) pages describe one rule.

## References

- [ICollectionProviderFactory.cs](../../src/NCode.LiveCollections.Abstractions/ICollectionProviderFactory.cs)
- [ICollectionDataSourceFactory.cs](../../src/NCode.LiveCollections.Abstractions/ICollectionDataSourceFactory.cs)
- [BaseCollectionProvider.cs](../../src/NCode.LiveCollections/BaseCollectionProvider.cs)
- [CollectionProvider.cs](../../src/NCode.LiveCollections/CollectionProvider.cs)
- [DefaultCollectionProviderFactory.cs](../../src/NCode.LiveCollections/DefaultCollectionProviderFactory.cs)
- [DefaultCollectionDataSourceFactory.cs](../../src/NCode.LiveCollections/DefaultCollectionDataSourceFactory.cs)
- [CompositeCollectionDataSource.cs](../../src/NCode.LiveCollections/DataSources/CompositeCollectionDataSource.cs)
- [StaticCollectionDataSource.cs](../../src/NCode.LiveCollections/DataSources/StaticCollectionDataSource.cs)
- [ObservableCollectionDataSource.cs](../../src/NCode.LiveCollections/DataSources/ObservableCollectionDataSource.cs)
- [BaseCollectionProviderTests.cs](../../tests/NCode.LiveCollections.Tests/BaseCollectionProviderTests.cs)
- [CollectionProviderTests.cs](../../tests/NCode.LiveCollections.Tests/CollectionProviderTests.cs)
- [DefaultCollectionProviderFactoryTests.cs](../../tests/NCode.LiveCollections.Tests/DefaultCollectionProviderFactoryTests.cs)
- [DefaultCollectionDataSourceFactoryTests.cs](../../tests/NCode.LiveCollections.Tests/DefaultCollectionDataSourceFactoryTests.cs)
- [CompositeCollectionDataSourceTests.cs](../../tests/NCode.LiveCollections.Tests/DataSources/CompositeCollectionDataSourceTests.cs)
- [StaticCollectionDataSourceTests.cs](../../tests/NCode.LiveCollections.Tests/DataSources/StaticCollectionDataSourceTests.cs)
- [ObservableCollectionDataSourceTests.cs](../../tests/NCode.LiveCollections.Tests/DataSources/ObservableCollectionDataSourceTests.cs)
- [Own and dispose](../site/guides/own-and-dispose.mdx)
- [ADR-1009](1009-owns-decides-who-disposes-a-data-source-or-its-items.md): owns decides who disposes a data source or
  its items
- [ADR-1018](1018-an-owning-static-or-observable-source-disposes-each-item-that-implements-idisposable-at-run-time.md):
  An owning static or observable source disposes each item that implements IDisposable at run time
- [ADR-1023](1023-every-collection-provider-is-a-data-source-asdatasource-is-removed-and-the-breaking-stories-ship-together-as-4-0-0.md):
  Every collection provider is a data source, `AsDataSource()` is removed, and the breaking stories ship together as
  4.0.0
- [ADR-1024](1024-collectionprovider-and-the-factories-take-every-option-through-one-sealed-options-type-per-kind.md):
  `CollectionProvider` and the factories take every option through one sealed options type per kind
- [#121](https://github.com/NCodeGroup/LiveCollections/issues/121)
