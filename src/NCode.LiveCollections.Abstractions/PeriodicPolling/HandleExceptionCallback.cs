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

using System.Runtime.ExceptionServices;
using JetBrains.Annotations;

namespace NCode.LiveCollections.PeriodicPolling;

/// <summary>
/// Represents an asynchronous method that handles exceptions thrown during periodic collection refresh operations.
/// </summary>
/// <param name="exception">
/// An <see cref="ExceptionDispatchInfo"/> containing the captured exception. This preserves the original
/// stack trace and allows the handler to re-throw the exception if desired using
/// <see cref="ExceptionDispatchInfo.Throw()"/>.
/// </param>
/// <param name="cancellationToken">
/// A cancellation token that is triggered when the data source is being disposed.
/// Implementations should honor this token to allow graceful shutdown during exception handling.
/// </param>
/// <returns>
/// A <see cref="ValueTask"/> representing the asynchronous exception handling operation.
/// </returns>
/// <remarks>
/// <para>
/// This delegate is invoked when <see cref="RefreshCollectionCallback{TItem,TState}"/> throws
/// an exception during a timer refresh. It provides an opportunity to log errors, send alerts,
/// implement retry logic, or perform other error handling operations.
/// </para>
/// <para>
/// An exception from a refresh that <see cref="IRefreshableCollectionDataSource{T}.RefreshAsync"/> runs goes to
/// the caller of <c>RefreshAsync</c> instead, never to this handler, and polling goes on.
/// </para>
/// <para>
/// If this delegate is not provided when creating a periodic polling data source, the default
/// handler re-throws the exception, so the first refresh failure ends polling and the existing
/// collection is retained.
/// </para>
/// <para>
/// A handler that returns normally keeps the existing collection and polling continues with the
/// next tick of the timer. A handler that throws also ends polling.
/// </para>
/// <para>
/// The handler receives only what a timer refresh throws. An exception thrown by a consumer's change callback,
/// which runs when the data source signals a change, is dropped and never reaches the handler or ends polling.
/// </para>
/// </remarks>
/// <example>
/// <para>Example implementation with logging:</para>
/// <code>
/// async ValueTask HandleRefreshExceptionAsync(
///     ExceptionDispatchInfo exceptionInfo,
///     CancellationToken cancellationToken)
/// {
///     var exception = exceptionInfo.SourceException;
///     logger.LogError(exception, "Failed to refresh collection");
///
///     // Optionally send an alert for persistent failures
///     await alertService.SendAlertAsync(
///         $"Collection refresh failed: {exception.Message}",
///         cancellationToken);
/// }
/// </code>
/// </example>
/// <seealso cref="RefreshCollectionCallback{TItem,TState}"/>
/// <seealso cref="ICollectionDataSourceFactory.CreatePeriodicPolling{TItem,TState}(TState,IReadOnlyCollection{TItem},TimeSpan,NCode.LiveCollections.PeriodicPolling.RefreshCollectionCallback{TItem,TState},NCode.LiveCollections.PeriodicPolling.HandleExceptionCallback)"/>
/// <seealso cref="ExceptionDispatchInfo"/>
/// <seealso href="/concepts/periodic-polling/"/>
[PublicAPI]
public delegate ValueTask HandleExceptionCallback(
    ExceptionDispatchInfo exception,
    CancellationToken cancellationToken
);
