// Copyright © NCode Group
// SPDX-License-Identifier: Apache-2.0

using System.Collections.ObjectModel;
using Microsoft.Extensions.DependencyInjection;

namespace NCode.LiveCollections.Site.Tests;

public sealed class QuickStartSamples
{
    [Fact]
    public async Task LiveQuickStart_WhenTheSourceChanges_RebuildsTheCollection()
    {
        var services = new ServiceCollection();

        // begin-snippet: LiveQuickStart
        services.AddLiveCollections();
        await using var serviceProvider = services.BuildServiceProvider();

        var dataSourceFactory = serviceProvider.GetRequiredService<ICollectionDataSourceFactory>();
        var providerFactory = serviceProvider.GetRequiredService<ICollectionProviderFactory>();

        var observable = new ObservableCollection<string> { "alpha" };
        using var dataSource = dataSourceFactory.CreateObservable(observable);

        await using var provider = providerFactory.Create(
            collectionFactory: items => items.ToList(),
            dataSource: dataSource,
            owns: false
        );

        var current = provider.Collection;

        IReadOnlyList<string>? rebuilt = null;
        using var subscription = provider.OnChange(collection => rebuilt = collection);

        observable.Add("beta");
        // end-snippet

        Assert.Equal(["alpha"], current);
        Assert.Equal(["alpha", "beta"], provider.Collection);
        Assert.Equal(["alpha", "beta"], rebuilt);
    }

    [Fact]
    public async Task RegisterProvider_WhenResolved_ReadsTheCollection()
    {
        var services = new ServiceCollection();

        // begin-snippet: RegisterProvider
        services.AddCollectionProvider(serviceProvider =>
        {
            var dataSourceFactory = serviceProvider.GetRequiredService<ICollectionDataSourceFactory>();
            var providerFactory = serviceProvider.GetRequiredService<ICollectionProviderFactory>();
            var dataSource = dataSourceFactory.CreateStatic(["alpha", "beta"]);

            return providerFactory.Create<string, IReadOnlyList<string>>(
                collectionFactory: items => items.ToList(),
                dataSource: dataSource
            );
        });
        await using var serviceProvider = services.BuildServiceProvider();

        var provider = serviceProvider.GetRequiredService<ICollectionProvider<string, IReadOnlyList<string>>>();
        var items = provider.Collection;
        // end-snippet

        Assert.Equal(["alpha", "beta"], items);
    }
}
