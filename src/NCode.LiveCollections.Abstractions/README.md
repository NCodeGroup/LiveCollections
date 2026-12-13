<!-- template:package-header -->
# NCode.LiveCollections.Abstractions

[![CI](https://github.com/NCodeGroup/LiveCollections/actions/workflows/ci.yml/badge.svg?branch=main)](https://github.com/NCodeGroup/LiveCollections/actions/workflows/ci.yml?query=branch%3Amain) [![Target framework](https://img.shields.io/badge/dynamic/xml?url=https%3A%2F%2Fraw.githubusercontent.com%2FNCodeGroup%2FLiveCollections%2Fmain%2Fsrc%2FNCode.LiveCollections.Abstractions%2FNCode.LiveCollections.Abstractions.csproj&query=%2F%2FTargetFramework%20%7C%20%2F%2FTargetFrameworks&label=target&logo=dotnet&color=512BD4)](https://www.nuget.org/packages/NCode.LiveCollections.Abstractions#supportedframeworks-body-tab) [![License](https://img.shields.io/github/license/NCodeGroup/LiveCollections)](https://github.com/NCodeGroup/LiveCollections/blob/main/LICENSE.txt)
<!-- /template:package-header -->

Combines several data sources into one collection and rebuilds it whenever their `IChangeToken`s signal. This package carries the contracts: interfaces for collection data sources with change token support, mutable and refreshable data sources, collection providers that aggregate several data sources, and the factory contracts that create static, observable, mutable, change-token, composite and periodic polling data sources, with their options, which include the meter factory that a provider or a polling source records metrics and traces to.

Reference this package from a library that consumes or implements collection providers; an application adds [NCode.LiveCollections](https://www.nuget.org/packages/NCode.LiveCollections/), which carries the implementations.

## Installation

```shell
dotnet add package NCode.LiveCollections.Abstractions
```

## Quick start

Implement a data source of your own; its change token signals when its collection changes, and once more when the source is disposed:

<!-- snippet: ImplementDataSource -->
```cs
public sealed class MyDataSource : ICollectionDataSource<string>, IDisposable
{
    private CancellationTokenSource Changed { get; } = new();

    public IEnumerable<string> Collection { get; } = ["item1", "item2"];

    public IChangeToken GetChangeToken() => new CancellationChangeToken(Changed.Token);

    public void Dispose()
    {
        if (Changed.IsCancellationRequested) return;

        // Signal once more, so a consumer waiting on the token learns that the source is gone.
        try
        {
            Changed.Cancel();
        }
        finally
        {
            Changed.Dispose();
        }
    }
}
```
<!-- endSnippet -->

## The Abstractions

- `ICollectionDataSource<T>`: a source of items with change token support.
- `ICollectionProvider<TItem, TCollection>`: aggregates several data sources into one collection, and is itself a disposable data source that can feed another provider.
- `ISupportChangeToken`: an object that signals changes through `IChangeToken`.
- `ICollectionDataSourceFactory` and `ICollectionProviderFactory`: create data sources and providers.

## More

- [Repository and documentation](https://github.com/NCodeGroup/LiveCollections): usage of every data source, with examples.
- [Trimming and native AOT](https://github.com/NCodeGroup/LiveCollections#trimming-and-native-aot): the package is trimmable and AOT compatible, and a smoke application published with `PublishAot` proves it.
- [Changelog](https://github.com/NCodeGroup/LiveCollections/blob/main/CHANGELOG.md): what changed in each release.
- [License](https://github.com/NCodeGroup/LiveCollections/blob/main/LICENSE.txt): Apache-2.0.
