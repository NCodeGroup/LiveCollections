#region Copyright Preamble

//
//    Copyright @ 2023 NCode Group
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
using Microsoft.Extensions.Primitives;
using NCode.Disposables;

namespace NCode.LiveCollections;

/// <summary>
/// Provides the <see cref="IChangeToken"/> that never signals a change.
/// </summary>
/// <remarks>
/// <para>
/// This class implements the "null object" pattern for <see cref="IChangeToken"/>, providing a
/// safe, reusable token that can be returned when change notifications are not supported or
/// not applicable. Using this class avoids the need for null checks in consuming code.
/// </para>
/// <para>
/// The class has no public constructor: <see cref="Singleton"/> is its one instance.
/// </para>
/// </remarks>
/// <seealso cref="IChangeToken"/>
/// <seealso cref="ISupportChangeToken"/>
/// <seealso href="/concepts/data-sources-and-ownership/"/>
[PublicAPI]
public sealed class NullChangeToken : IChangeToken
{
    /// <summary>
    /// Initializes the one instance, which <see cref="Singleton"/> holds; the constructor is private so no other instance exists.
    /// </summary>
    private NullChangeToken()
    {
        // nothing
    }

    /// <summary>
    /// Gets the token that never signals a change.
    /// </summary>
    /// <value>
    /// The one <see cref="NullChangeToken"/> instance, typed as <see cref="IChangeToken"/>, which can be
    /// shared throughout the application.
    /// </value>
    /// <remarks>
    /// <see cref="NullChangeToken"/> has no public constructor, so every source that never changes
    /// returns this instance.
    /// </remarks>
    public static IChangeToken Singleton { get; } = new NullChangeToken();

    /// <inheritdoc />
    /// <remarks>
    /// Always returns <c>false</c> because this token never signals changes.
    /// </remarks>
    public bool HasChanged => false;

    /// <inheritdoc />
    /// <remarks>
    /// Always returns <c>false</c> because this token does not support active change callbacks.
    /// </remarks>
    public bool ActiveChangeCallbacks => false;

    /// <inheritdoc />
    /// <remarks>
    /// Returns an empty disposable that performs no action when disposed. The provided
    /// <paramref name="callback"/> will never be invoked since this token never signals changes.
    /// </remarks>
    public IDisposable RegisterChangeCallback(Action<object> callback, object? state) => Disposable.Empty;
}
