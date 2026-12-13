<!-- template:package-header -->
# NCode.LiveCollections

[![CI](https://github.com/NCodeGroup/LiveCollections/actions/workflows/ci.yml/badge.svg?branch=main)](https://github.com/NCodeGroup/LiveCollections/actions/workflows/ci.yml?query=branch%3Amain) [![Target framework](https://img.shields.io/badge/dynamic/xml?url=https%3A%2F%2Fraw.githubusercontent.com%2FNCodeGroup%2FLiveCollections%2Fmain%2Fsrc%2FNCode.LiveCollections%2FNCode.LiveCollections.csproj&query=%2F%2FTargetFramework%20%7C%20%2F%2FTargetFrameworks&label=target&logo=dotnet&color=512BD4)](https://www.nuget.org/packages/NCode.LiveCollections#supportedframeworks-body-tab) [![License](https://img.shields.io/github/license/NCodeGroup/LiveCollections)](https://github.com/NCodeGroup/LiveCollections/blob/main/LICENSE.txt)
<!-- /template:package-header -->

Combines several data sources into one collection and rebuilds it whenever their `IChangeToken`s signal. This package carries the default implementations: static, observable, mutable, change-token, composite and periodic polling data sources, the `Transform`, `SelectItems`, `WhereItems`, `ConcatSources` and `Debounce` operators that derive one data source from another, collection providers, helpers that wait for, watch and diff changes, metrics and traces, and dependency injection integration with Microsoft.Extensions.DependencyInjection.

## Installation

```shell
dotnet add package NCode.LiveCollections
```

## Quick start

Register the factories, create a data source and aggregate it in a provider:

<!-- snippet: QuickStart -->
```cs
services.AddLiveCollections();
await using var serviceProvider = services.BuildServiceProvider();

var dataSourceFactory = serviceProvider.GetRequiredService<ICollectionDataSourceFactory>();
var dataSource = dataSourceFactory.CreateStatic(["item1", "item2", "item3"]);

var providerFactory = serviceProvider.GetRequiredService<ICollectionProviderFactory>();
await using var provider = providerFactory.Create(
    collectionFactory: items => items.ToList(),
    dataSource: dataSource
);

var items = provider.Collection;

using var subscription = provider.OnChange(updatedItems =>
{
    Console.WriteLine($"The collection holds {updatedItems.Count} items.");
});
```
<!-- endSnippet -->

## More

- [Repository and documentation](https://github.com/NCodeGroup/LiveCollections): the observable, composite and periodic polling data sources, with examples.
- [Trimming and native AOT](https://github.com/NCodeGroup/LiveCollections#trimming-and-native-aot): the package is trimmable and AOT compatible, and a smoke application published with `PublishAot` proves it.
- [Changelog](https://github.com/NCodeGroup/LiveCollections/blob/main/CHANGELOG.md): what changed in each release.
- [License](https://github.com/NCodeGroup/LiveCollections/blob/main/LICENSE.txt): Apache-2.0.
