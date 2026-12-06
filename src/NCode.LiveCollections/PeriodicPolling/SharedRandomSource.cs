// Copyright © NCode Group
// SPDX-License-Identifier: Apache-2.0

namespace NCode.LiveCollections.PeriodicPolling;

/// <summary>
/// Supplies numbers from <see cref="Random.Shared"/>, the thread-safe random source that the process shares.
/// </summary>
internal sealed class SharedRandomSource : IRandomSource
{
    /// <summary>
    /// Gets the one instance, which holds no state because <see cref="Random.Shared"/> does.
    /// </summary>
    public static SharedRandomSource Instance { get; } = new();

    /// <inheritdoc />
    public double NextDouble() => Random.Shared.NextDouble();
}
