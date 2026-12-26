// Copyright © NCode Group
// SPDX-License-Identifier: Apache-2.0

using JetBrains.Annotations;
using NCode.LiveCollections.DataSources;

namespace NCode.LiveCollections;

/// <summary>
/// Provides extension members that derive a live data source from a data source or a collection provider.
/// </summary>
/// <remarks>
/// <para>
/// Each member returns a data source that rebuilds an immutable snapshot once per signal of its source, signals its own
/// change token after it, and is disposed by the caller. Every collection provider is a data source, so the members
/// reach a provider as well.
/// </para>
/// <para>
/// A derived data source owns its source by default: disposing it disposes the source, so disposing the last link of
/// a chain such as <c>source.WhereItems(...).SelectItems(...)</c> disposes the whole chain. Pass <c>owns: false</c>
/// for a source that the dependency injection container or the caller still uses.
/// </para>
/// <para>
/// A delegate that throws on the first read throws to the reader, and nothing is cached. A delegate that throws on a
/// rebuild keeps the last items and the last change token, and the exception is dropped, so a delegate that can fail
/// should handle its own errors.
/// </para>
/// </remarks>
/// <seealso cref="ICollectionDataSource{T}"/>
/// <seealso href="/guides/derive-a-data-source/"/>
[PublicAPI]
public static class CollectionDataSourceTransformExtensions
{
    /// <typeparam name="T">The type of items in the data source.</typeparam>
    /// <param name="source">The data source to derive from.</param>
    extension<T>(ICollectionDataSource<T> source)
    {
        /// <summary>
        /// Derives a data source whose collection is computed from the whole collection of this data source.
        /// </summary>
        /// <typeparam name="TResult">The type of items in the derived collection.</typeparam>
        /// <param name="transform">The function that derives the collection from this data source's collection.</param>
        /// <returns>A data source that disposes this data source when it is disposed.</returns>
        /// <remarks>
        /// <para>
        /// The derived data source owns this data source and disposes it when it is disposed. This overload passes
        /// <c>true</c> for <c>owns</c>; use the overload with <c>owns</c> to pass <c>false</c> for a data source that
        /// something else still uses.
        /// </para>
        /// <para>
        /// The function runs on each rebuild, under the derived data source's lock and on the thread that signalled,
        /// and its result is enumerated once into an immutable snapshot.
        /// </para>
        /// </remarks>
        /// <exception cref="ArgumentNullException">
        /// <paramref name="source"/> or <paramref name="transform"/> is <c>null</c>.
        /// </exception>
        public IDisposableCollectionDataSource<TResult> Transform<TResult>(
            Func<IEnumerable<T>, IEnumerable<TResult>> transform
        ) => source.Transform(transform, true);

        /// <summary>
        /// Derives a data source whose collection is computed from the whole collection of this data source.
        /// </summary>
        /// <typeparam name="TResult">The type of items in the derived collection.</typeparam>
        /// <param name="transform">The function that derives the collection from this data source's collection.</param>
        /// <param name="owns">
        /// <c>true</c> to dispose this data source when the derived data source is disposed; <c>false</c> to leave it
        /// to the caller.
        /// </param>
        /// <returns>A data source whose collection is derived from this data source's collection.</returns>
        /// <remarks>
        /// <para>
        /// With <paramref name="owns"/> <c>true</c> the derived data source disposes this data source when it is
        /// disposed. Pass <c>false</c> for a data source that something else still uses.
        /// </para>
        /// <para>
        /// The function runs on each rebuild, under the derived data source's lock and on the thread that signalled,
        /// and its result is enumerated once into an immutable snapshot.
        /// </para>
        /// </remarks>
        /// <exception cref="ArgumentNullException">
        /// <paramref name="source"/> or <paramref name="transform"/> is <c>null</c>.
        /// </exception>
        public IDisposableCollectionDataSource<TResult> Transform<TResult>(
            Func<IEnumerable<T>, IEnumerable<TResult>> transform,
            bool owns
        )
        {
            ArgumentNullException.ThrowIfNull(source);
            ArgumentNullException.ThrowIfNull(transform);

            return new TransformCollectionDataSource<T, TResult>(source, transform, owns);
        }

        /// <summary>
        /// Derives a data source whose collection maps each item of this data source's collection.
        /// </summary>
        /// <typeparam name="TResult">The type of items the selector returns.</typeparam>
        /// <param name="selector">The function that maps each item.</param>
        /// <returns>A data source that disposes this data source when it is disposed.</returns>
        /// <remarks>
        /// The derived data source owns this data source and disposes it when it is disposed. This overload passes
        /// <c>true</c> for <c>owns</c>; use the overload with <c>owns</c> to pass <c>false</c> for a data source that
        /// something else still uses.
        /// </remarks>
        /// <exception cref="ArgumentNullException">
        /// <paramref name="source"/> or <paramref name="selector"/> is <c>null</c>.
        /// </exception>
        public IDisposableCollectionDataSource<TResult> SelectItems<TResult>(
            Func<T, TResult> selector
        ) => source.SelectItems(selector, true);

        /// <summary>
        /// Derives a data source whose collection maps each item of this data source's collection.
        /// </summary>
        /// <typeparam name="TResult">The type of items the selector returns.</typeparam>
        /// <param name="selector">The function that maps each item.</param>
        /// <param name="owns">
        /// <c>true</c> to dispose this data source when the derived data source is disposed; <c>false</c> to leave it
        /// to the caller.
        /// </param>
        /// <returns>A data source whose collection holds the mapped items.</returns>
        /// <remarks>
        /// With <paramref name="owns"/> <c>true</c> the derived data source disposes this data source when it is
        /// disposed. Pass <c>false</c> for a data source that something else still uses.
        /// </remarks>
        /// <exception cref="ArgumentNullException">
        /// <paramref name="source"/> or <paramref name="selector"/> is <c>null</c>.
        /// </exception>
        public IDisposableCollectionDataSource<TResult> SelectItems<TResult>(
            Func<T, TResult> selector,
            bool owns
        )
        {
            ArgumentNullException.ThrowIfNull(source);
            ArgumentNullException.ThrowIfNull(selector);

            return new TransformCollectionDataSource<T, TResult>(source, items => items.Select(selector), owns);
        }

        /// <summary>
        /// Derives a data source whose collection keeps the items of this data source's collection that match a
        /// predicate.
        /// </summary>
        /// <param name="predicate">The function that decides whether an item is kept.</param>
        /// <returns>A data source that disposes this data source when it is disposed.</returns>
        /// <remarks>
        /// The derived data source owns this data source and disposes it when it is disposed. This overload passes
        /// <c>true</c> for <c>owns</c>; use the overload with <c>owns</c> to pass <c>false</c> for a data source that
        /// something else still uses.
        /// </remarks>
        /// <exception cref="ArgumentNullException">
        /// <paramref name="source"/> or <paramref name="predicate"/> is <c>null</c>.
        /// </exception>
        public IDisposableCollectionDataSource<T> WhereItems(
            Func<T, bool> predicate
        ) => source.WhereItems(predicate, true);

        /// <summary>
        /// Derives a data source whose collection keeps the items of this data source's collection that match a
        /// predicate.
        /// </summary>
        /// <param name="predicate">The function that decides whether an item is kept.</param>
        /// <param name="owns">
        /// <c>true</c> to dispose this data source when the derived data source is disposed; <c>false</c> to leave it
        /// to the caller.
        /// </param>
        /// <returns>A data source whose collection holds the items that match.</returns>
        /// <remarks>
        /// With <paramref name="owns"/> <c>true</c> the derived data source disposes this data source when it is
        /// disposed. Pass <c>false</c> for a data source that something else still uses.
        /// </remarks>
        /// <exception cref="ArgumentNullException">
        /// <paramref name="source"/> or <paramref name="predicate"/> is <c>null</c>.
        /// </exception>
        public IDisposableCollectionDataSource<T> WhereItems(
            Func<T, bool> predicate,
            bool owns
        )
        {
            ArgumentNullException.ThrowIfNull(source);
            ArgumentNullException.ThrowIfNull(predicate);

            return new TransformCollectionDataSource<T, T>(source, items => items.Where(predicate), owns);
        }

        /// <summary>
        /// Derives a data source that concatenates this data source and others, in that order.
        /// </summary>
        /// <param name="others">The data sources whose items follow this data source's items, in order.</param>
        /// <returns>A data source that disposes this data source and each of the others when it is disposed.</returns>
        /// <remarks>
        /// The derived data source owns every data source it concatenates and disposes them when it is disposed. This
        /// overload passes <c>true</c> for <c>owns</c>; use the overload with <c>owns</c> to pass <c>false</c> for
        /// data sources that something else still uses. It signals when any of them signals.
        /// </remarks>
        /// <exception cref="ArgumentNullException">
        /// <paramref name="source"/> or <paramref name="others"/> is <c>null</c>.
        /// </exception>
        public IDisposableCollectionDataSource<T> ConcatSources(
            IEnumerable<ICollectionDataSource<T>> others
        ) => source.ConcatSources(others, true);

        /// <summary>
        /// Derives a data source that concatenates this data source and others, in that order.
        /// </summary>
        /// <param name="others">The data sources whose items follow this data source's items, in order.</param>
        /// <param name="owns">
        /// <c>true</c> to dispose this data source and every one of the others when the derived data source is
        /// disposed; <c>false</c> to leave them to the caller.
        /// </param>
        /// <returns>A data source whose collection concatenates the snapshots of every data source, in order.</returns>
        /// <remarks>
        /// With <paramref name="owns"/> <c>true</c> the derived data source disposes every data source it
        /// concatenates when it is disposed. Pass <c>false</c> for data sources that something else still uses. It
        /// signals when any of them signals.
        /// </remarks>
        /// <exception cref="ArgumentNullException">
        /// <paramref name="source"/> or <paramref name="others"/> is <c>null</c>.
        /// </exception>
        public IDisposableCollectionDataSource<T> ConcatSources(
            IEnumerable<ICollectionDataSource<T>> others,
            bool owns
        )
        {
            ArgumentNullException.ThrowIfNull(source);
            ArgumentNullException.ThrowIfNull(others);

            List<ICollectionDataSource<T>> dataSources = [source, ..others];
            return new CompositeCollectionDataSource<T>(dataSources) { Owns = owns };
        }
    }
}
