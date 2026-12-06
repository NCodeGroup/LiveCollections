// Copyright © NCode Group
// SPDX-License-Identifier: Apache-2.0

using NCode.LiveCollections.PeriodicPolling;

namespace NCode.LiveCollections.Tests;

/// <summary>
/// A random source that always returns the same number, so that a test can fix the jitter of a polling backoff.
/// </summary>
/// <param name="value">The number that every call returns.</param>
internal sealed class FixedRandomSource(double value) : IRandomSource
{
    /// <summary>
    /// Gets the fixed number.
    /// </summary>
    /// <returns>The number that the source was created with.</returns>
    public double NextDouble() => value;
}
