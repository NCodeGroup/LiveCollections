#region Copyright Preamble

// Copyright @ 2024 NCode Group
//
//    Licensed under the Apache License, Version 2.0 (the "License");
//    you may not use this file except in compliance with the License.
//    You may obtain a copy of the License at
//
//        http://www.apache.org/licenses/LICENSE-2.0
//
//    Unless required by applicable law or agreed to in writing, software
//    distributed under the License is distributed on an "AS IS" BASIS,
//    WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
//    See the License for the specific language governing permissions and
//    limitations under the License.

#endregion

using JetBrains.Annotations;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace NCode.LiveCollections;

/// <summary>
/// Provides extension methods for <see cref="IServiceCollection"/> that register the library's services and collection
/// providers.
/// </summary>
/// <remarks>
/// Use <see cref="AddLiveCollections"/> to register the data source and provider factories, and
/// <see cref="AddCollectionProvider{TItem, TCollection}"/> or
/// <see cref="AddKeyedCollectionProvider{TItem, TCollection}"/> to register a collection provider that the container
/// builds and disposes.
/// </remarks>
/// <seealso cref="ICollectionDataSourceFactory"/>
/// <seealso cref="ICollectionProviderFactory"/>
/// <seealso href="/start/quick-start/"/>
[PublicAPI]
public static class DefaultRegistration
{
    /// <param name="serviceCollection">The <see cref="IServiceCollection"/> to add services to.</param>
    extension(IServiceCollection serviceCollection)
    {
        /// <summary>
        /// Registers the required services for collection providers into the provided <see cref="IServiceCollection"/> instance.
        /// </summary>
        /// <returns>The <see cref="IServiceCollection"/> instance for method chaining.</returns>
        /// <remarks>
        /// <para>
        /// This method registers the following services as singletons:
        /// </para>
        /// <list type="bullet">
        ///   <item><description><see cref="TimeProvider"/> - <see cref="TimeProvider.System"/>, unless a <see cref="TimeProvider"/> is already registered</description></item>
        ///   <item><description><see cref="ICollectionDataSourceFactory"/> - <see cref="DefaultCollectionDataSourceFactory"/></description></item>
        ///   <item><description><see cref="ICollectionProviderFactory"/> - <see cref="DefaultCollectionProviderFactory"/></description></item>
        /// </list>
        /// <para>
        /// This method uses <see cref="ServiceCollectionDescriptorExtensions.TryAddSingleton{TService}(IServiceCollection)"/>
        /// so existing registrations will not be overwritten.
        /// </para>
        /// <para>
        /// When the container has an <see cref="System.Diagnostics.Metrics.IMeterFactory"/>, as
        /// <c>Host.CreateApplicationBuilder</c> registers, both factories record metrics and traces to it. This method
        /// registers none, so without one nothing is recorded.
        /// </para>
        /// </remarks>
        /// <example>
        /// <code>
        /// services.AddLiveCollections();
        /// </code>
        /// </example>
        [PublicAPI]
        public IServiceCollection AddLiveCollections()
        {
            serviceCollection.TryAddSingleton(TimeProvider.System);

            serviceCollection.TryAddSingleton<
                ICollectionDataSourceFactory,
                DefaultCollectionDataSourceFactory
            >();

            serviceCollection.TryAddSingleton<
                ICollectionProviderFactory,
                DefaultCollectionProviderFactory
            >();

            return serviceCollection;
        }

        /// <summary>
        /// Registers a collection provider as a singleton that <paramref name="factory"/> builds the first time it is
        /// resolved.
        /// </summary>
        /// <typeparam name="TItem">The type of items in the provider's collection.</typeparam>
        /// <typeparam name="TCollection">
        /// The type of collection the provider hands out, an <see cref="IEnumerable{T}"/> of
        /// <typeparamref name="TItem"/>.
        /// </typeparam>
        /// <param name="factory">
        /// The function that builds the provider from the container's services, such as
        /// <see cref="ICollectionProviderFactory"/>.
        /// </param>
        /// <returns>The <see cref="IServiceCollection"/> instance for method chaining.</returns>
        /// <remarks>
        /// <para>
        /// The provider is registered as <see cref="ICollectionProvider{TItem, TCollection}"/> and as no other service
        /// type, so it isn't resolved as an <see cref="ICollectionDataSource{T}"/>. The container builds it once, on
        /// the first resolution, and every scope and reader gets that instance, so it builds its collection and
        /// subscribes to its data sources once.
        /// </para>
        /// <para>
        /// Every call adds a registration and none replaces another: a single resolution returns the provider of the
        /// last call, and resolving every <see cref="ICollectionProvider{TItem, TCollection}"/> returns each, in the
        /// order of the calls.
        /// </para>
        /// <para>
        /// This method also calls <see cref="AddLiveCollections"/>, which adds only the services that are missing, so
        /// <paramref name="factory"/> can resolve <see cref="ICollectionDataSourceFactory"/> and
        /// <see cref="ICollectionProviderFactory"/> whether or not the host called it.
        /// </para>
        /// <para>
        /// The container disposes the provider when it is disposed: with <see cref="IDisposable.Dispose"/> when it is
        /// disposed synchronously and with <see cref="IAsyncDisposable.DisposeAsync"/> when it is disposed
        /// asynchronously. Pass a data source that <paramref name="factory"/> resolves from the container to the
        /// provider with <c>owns: false</c>, because the container disposes that data source itself.
        /// </para>
        /// </remarks>
        /// <exception cref="ArgumentNullException">
        /// <paramref name="serviceCollection"/> or <paramref name="factory"/> is <c>null</c>.
        /// </exception>
        [PublicAPI]
        public IServiceCollection AddCollectionProvider<TItem, TCollection>(
            Func<IServiceProvider, ICollectionProvider<TItem, TCollection>> factory
        )
            where TCollection : IEnumerable<TItem>
        {
            ArgumentNullException.ThrowIfNull(serviceCollection);
            ArgumentNullException.ThrowIfNull(factory);

            serviceCollection.AddLiveCollections();
            serviceCollection.AddSingleton<ICollectionProvider<TItem, TCollection>>(factory);

            return serviceCollection;
        }

        /// <summary>
        /// Registers a collection provider as a singleton under <paramref name="serviceKey"/>, built by
        /// <paramref name="factory"/> with that key the first time it is resolved by it.
        /// </summary>
        /// <typeparam name="TItem">The type of items in the provider's collection.</typeparam>
        /// <typeparam name="TCollection">
        /// The type of collection the provider hands out, an <see cref="IEnumerable{T}"/> of
        /// <typeparamref name="TItem"/>.
        /// </typeparam>
        /// <param name="serviceKey">
        /// The key the provider is resolved by, or <c>null</c> to register it without a key.
        /// </param>
        /// <param name="factory">
        /// The function that builds the provider from the container's services and the key it is registered under.
        /// </param>
        /// <returns>The <see cref="IServiceCollection"/> instance for method chaining.</returns>
        /// <remarks>
        /// <para>
        /// Resolve the provider with the same key, such as with
        /// <see cref="ServiceProviderKeyedServiceExtensions.GetRequiredKeyedService{T}(IServiceProvider, object?)"/>.
        /// A resolution without a key or with another key doesn't find it. A <c>null</c>
        /// <paramref name="serviceKey"/> registers the provider without a key, resolved as the provider of
        /// <see cref="AddCollectionProvider{TItem, TCollection}"/> is, and <paramref name="factory"/> gets <c>null</c>.
        /// </para>
        /// <para>
        /// Every other rule of <see cref="AddCollectionProvider{TItem, TCollection}"/> holds for each key: the
        /// container builds one instance on the first resolution, the provider is registered as no other service type,
        /// every call adds a registration and the last one under a key wins a single resolution by that key, the
        /// missing library services are added, and the container disposes the provider with
        /// <see cref="IDisposable.Dispose"/> or <see cref="IAsyncDisposable.DisposeAsync"/> as it is itself disposed.
        /// </para>
        /// </remarks>
        /// <exception cref="ArgumentNullException">
        /// <paramref name="serviceCollection"/> or <paramref name="factory"/> is <c>null</c>.
        /// </exception>
        [PublicAPI]
        public IServiceCollection AddKeyedCollectionProvider<TItem, TCollection>(
            object? serviceKey,
            Func<IServiceProvider, object?, ICollectionProvider<TItem, TCollection>> factory
        )
            where TCollection : IEnumerable<TItem>
        {
            ArgumentNullException.ThrowIfNull(serviceCollection);
            ArgumentNullException.ThrowIfNull(factory);

            serviceCollection.AddLiveCollections();
            serviceCollection.AddKeyedSingleton<ICollectionProvider<TItem, TCollection>>(serviceKey, factory);

            return serviceCollection;
        }
    }
}
