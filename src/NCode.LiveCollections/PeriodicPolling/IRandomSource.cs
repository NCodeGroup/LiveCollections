// Copyright © NCode Group
// SPDX-License-Identifier: Apache-2.0

namespace NCode.LiveCollections.PeriodicPolling;

/// <summary>
/// Supplies uniformly distributed numbers, so that a test can fix the jitter that a polling backoff adds.
/// </summary>
internal interface IRandomSource
{
    /// <summary>
    /// Gets the next uniformly distributed number.
    /// </summary>
    /// <returns>A number that is greater than or equal to 0 and less than 1.</returns>
    double NextDouble();
}
