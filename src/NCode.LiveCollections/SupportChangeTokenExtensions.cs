// Copyright © NCode Group
// SPDX-License-Identifier: Apache-2.0

using JetBrains.Annotations;

namespace NCode.LiveCollections;

/// <summary>
/// Provides extension members that wait for the change signal of anything that hands out a change token.
/// </summary>
/// <remarks>
/// Every data source and every collection provider hands out a change token, so the members reach them as well.
/// </remarks>
/// <seealso cref="ISupportChangeToken"/>
/// <seealso href="/guides/react-to-changes/"/>
[PublicAPI]
public static class SupportChangeTokenExtensions
{
    /// <param name="source">The source whose next change signal is awaited.</param>
    extension(ISupportChangeToken source)
    {
        /// <summary>
        /// Waits for the next change signal of this source.
        /// </summary>
        /// <param name="cancellationToken">The token that cancels the wait.</param>
        /// <returns>A task that completes when this source signals a change.</returns>
        /// <remarks>
        /// <para>
        /// This member reads the change token of this source once, when it is called, and the task completes when that
        /// token signals. The task completes at once when that token has already changed. The code after the
        /// <c>await</c> never runs inside the code that signalled the change.
        /// </para>
        /// <para>
        /// A cancelled <paramref name="cancellationToken"/> throws <see cref="OperationCanceledException"/>, also when
        /// the token has already changed. A source that is disposed while the task waits completes the task. A token
        /// that never changes, such as the one of a static data source, completes the task only through cancellation,
        /// so pass a <paramref name="cancellationToken"/> for it.
        /// </para>
        /// </remarks>
        /// <exception cref="ArgumentNullException"><paramref name="source"/> is <c>null</c>.</exception>
        /// <exception cref="ObjectDisposedException">This source is disposed.</exception>
        /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> is cancelled.</exception>
        public ValueTask WaitForChangeAsync(CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(source);

            var token = source.GetChangeToken();
            return ChangeWatch.WaitAsync(token, cancellationToken);
        }
    }
}
