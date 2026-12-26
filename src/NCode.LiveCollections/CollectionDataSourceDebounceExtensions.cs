// Copyright © NCode Group
// SPDX-License-Identifier: Apache-2.0

using JetBrains.Annotations;
using NCode.LiveCollections.DataSources;

namespace NCode.LiveCollections;

/// <summary>
/// Provides extension members that debounce the change signals of a data source or a collection provider.
/// </summary>
/// <remarks>
/// <para>
/// A burst of signals from the source becomes one signal from the data source that <c>Debounce</c> returns, after the
/// source has been quiet for a period of time. Every collection provider is a data source, so the members reach a
/// provider as well.
/// </para>
/// <para>
/// The data source that <c>Debounce</c> returns owns its source by default: disposing it disposes the source. Pass
/// <c>owns: false</c> for a source that the dependency injection container or the caller still uses.
/// </para>
/// </remarks>
/// <seealso cref="ICollectionDataSource{T}"/>
/// <seealso href="/guides/react-to-changes/"/>
[PublicAPI]
public static class CollectionDataSourceDebounceExtensions
{
    /// <summary>
    /// Gets the shortest quiet period that <c>Debounce</c> accepts, which is one millisecond.
    /// </summary>
    private static TimeSpan MinQuietPeriod { get; } = TimeSpan.FromMilliseconds(1);

    /// <summary>
    /// Gets the longest quiet period that <c>Debounce</c> accepts, which is the longest due time that a timer accepts.
    /// </summary>
    private static TimeSpan MaxQuietPeriod { get; } = TimeSpan.FromMilliseconds(4_294_967_294L);

    /// <typeparam name="T">The type of items in the data source.</typeparam>
    /// <param name="source">The data source whose signals are debounced.</param>
    extension<T>(ICollectionDataSource<T> source)
    {
        /// <summary>
        /// Debounces this data source, so that a burst of its signals becomes one signal after it has been quiet for a
        /// period of time. The result owns this data source and disposes it when it is disposed.
        /// </summary>
        /// <param name="quietPeriod">
        /// The time that this data source must stay quiet before the result signals, from 1 millisecond to
        /// 4,294,967,294 milliseconds.
        /// </param>
        /// <param name="timeProvider">
        /// The clock that the quiet period is timed on, such as <c>TimeProvider.System</c>. Its <c>CreateTimer</c> and
        /// <c>GetTimestamp</c> must follow the same clock, as those of <c>TimeProvider.System</c> and
        /// <c>FakeTimeProvider</c> do.
        /// </param>
        /// <returns>A data source that disposes this data source when it is disposed.</returns>
        /// <remarks>
        /// <para>
        /// The result signals once, on the timer's thread, after this data source has been quiet for
        /// <paramref name="quietPeriod"/>. The result never signals before this data source has been quiet for the
        /// whole <paramref name="quietPeriod"/>, measured on the clock's timestamps: a timer that fires early is
        /// re-armed for the remainder. A data source that never stays quiet that long never signals through the
        /// result.
        /// </para>
        /// <para>
        /// The first read of the result's collection reads this data source, and a failure there reaches the reader.
        /// At the end of each quiet period the result reads this data source once and hands out that snapshot until
        /// the next one. A read that throws keeps the last snapshot and signals nothing, and the exception is dropped.
        /// </para>
        /// <para>
        /// The result owns this data source and disposes it when it is disposed. This overload passes <c>true</c> for
        /// <c>owns</c>; use the overload with <c>owns</c> to pass <c>false</c> for a data source that something else
        /// still uses.
        /// </para>
        /// </remarks>
        /// <exception cref="ArgumentNullException">
        /// <paramref name="source"/> or <paramref name="timeProvider"/> is <c>null</c>.
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        /// <paramref name="quietPeriod"/> is shorter than 1 millisecond or longer than 4,294,967,294 milliseconds.
        /// </exception>
        public IDisposableCollectionDataSource<T> Debounce(
            TimeSpan quietPeriod,
            TimeProvider timeProvider
        ) => source.Debounce(quietPeriod, timeProvider, true);

        /// <summary>
        /// Debounces this data source, so that a burst of its signals becomes one signal after it has been quiet for a
        /// period of time. The result disposes this data source when it is disposed only when <paramref name="owns"/>
        /// is <c>true</c>.
        /// </summary>
        /// <param name="quietPeriod">
        /// The time that this data source must stay quiet before the result signals, from 1 millisecond to
        /// 4,294,967,294 milliseconds.
        /// </param>
        /// <param name="timeProvider">
        /// The clock that the quiet period is timed on, such as <c>TimeProvider.System</c>. Its <c>CreateTimer</c> and
        /// <c>GetTimestamp</c> must follow the same clock, as those of <c>TimeProvider.System</c> and
        /// <c>FakeTimeProvider</c> do.
        /// </param>
        /// <param name="owns">
        /// <c>true</c> to dispose this data source when the result is disposed; <c>false</c> to leave it to the caller.
        /// </param>
        /// <returns>A data source that signals once after each burst of this data source's signals.</returns>
        /// <remarks>
        /// <para>
        /// The result signals once, on the timer's thread, after this data source has been quiet for
        /// <paramref name="quietPeriod"/>. The result never signals before this data source has been quiet for the
        /// whole <paramref name="quietPeriod"/>, measured on the clock's timestamps: a timer that fires early is
        /// re-armed for the remainder. A data source that never stays quiet that long never signals through the
        /// result.
        /// </para>
        /// <para>
        /// The first read of the result's collection reads this data source, and a failure there reaches the reader.
        /// At the end of each quiet period the result reads this data source once and hands out that snapshot until
        /// the next one. A read that throws keeps the last snapshot and signals nothing, and the exception is dropped.
        /// </para>
        /// <para>
        /// With <paramref name="owns"/> <c>true</c> the result disposes this data source when it is disposed. Pass
        /// <c>false</c> for a data source that something else still uses.
        /// </para>
        /// </remarks>
        /// <exception cref="ArgumentNullException">
        /// <paramref name="source"/> or <paramref name="timeProvider"/> is <c>null</c>.
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        /// <paramref name="quietPeriod"/> is shorter than 1 millisecond or longer than 4,294,967,294 milliseconds.
        /// </exception>
        public IDisposableCollectionDataSource<T> Debounce(
            TimeSpan quietPeriod,
            TimeProvider timeProvider,
            bool owns
        )
        {
            ArgumentNullException.ThrowIfNull(source);
            ArgumentNullException.ThrowIfNull(timeProvider);
            ArgumentOutOfRangeException.ThrowIfLessThan(quietPeriod, MinQuietPeriod);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(quietPeriod, MaxQuietPeriod);

            return new DebounceCollectionDataSource<T>(source, quietPeriod, timeProvider, owns);
        }
    }
}
