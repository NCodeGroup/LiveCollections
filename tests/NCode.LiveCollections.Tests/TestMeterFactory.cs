// Copyright © NCode Group
// SPDX-License-Identifier: Apache-2.0

using System.Diagnostics.Metrics;

namespace NCode.LiveCollections.Tests;

/// <summary>
/// A meter factory that scopes its meters to itself, so a metric collector over it sees only the measurements of the
/// test that made it. Like the real factory, it returns the meter it already made for a name.
/// </summary>
internal sealed class TestMeterFactory : IMeterFactory
{
    /// <summary>
    /// Gets the lock that guards the meters, which the code under test and the test read and write on different
    /// threads.
    /// </summary>
    private Lock SyncObj { get; } = new();

    /// <summary>
    /// Gets the meters made so far by name; read and written only under the lock.
    /// </summary>
    private Dictionary<string, Meter> Meters { get; } = [];

    /// <summary>
    /// Returns the meter already made for the name of the options, or makes one scoped to this factory.
    /// </summary>
    /// <param name="options">The options that name the meter.</param>
    /// <returns>The meter for the name of <paramref name="options"/>.</returns>
    public Meter Create(MeterOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        lock (SyncObj)
        {
            if (Meters.TryGetValue(options.Name, out var existing))
            {
                return existing;
            }

            options.Scope = this;
            var meter = new Meter(options);
            Meters.Add(options.Name, meter);
            return meter;
        }
    }

    /// <summary>
    /// Disposes every meter that the factory made and forgets them.
    /// </summary>
    public void Dispose()
    {
        lock (SyncObj)
        {
            foreach (var meter in Meters.Values)
            {
                meter.Dispose();
            }

            Meters.Clear();
        }
    }
}
