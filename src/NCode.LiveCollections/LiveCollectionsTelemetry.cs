// Copyright © NCode Group
// SPDX-License-Identifier: Apache-2.0

using JetBrains.Annotations;

namespace NCode.LiveCollections;

/// <summary>
/// Holds the names under which the library publishes its metrics and traces, so that a host subscribes to them, such
/// as with OpenTelemetry's <c>AddMeter</c> and <c>AddSource</c>.
/// </summary>
/// <remarks>
/// Nothing is recorded until the host registers an <see cref="System.Diagnostics.Metrics.IMeterFactory"/> that the
/// default factories receive, or an options type names one. An object that has no meter factory records no
/// measurement and starts no span.
/// </remarks>
/// <seealso href="/guides/collect-metrics-and-traces/"/>
[PublicAPI]
public static class LiveCollectionsTelemetry
{
    /// <summary>
    /// The name of the meter that holds the histograms for the duration of each provider rebuild and each polling
    /// refresh.
    /// </summary>
    public const string MeterName = "NCode.LiveCollections";

    /// <summary>
    /// The name of the activity source whose spans mirror the provider rebuilds and the polling refreshes that the
    /// histograms measure.
    /// </summary>
    public const string ActivitySourceName = MeterName;
}
