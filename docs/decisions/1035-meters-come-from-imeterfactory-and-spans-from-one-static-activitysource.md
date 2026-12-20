# 1035. Meters come from IMeterFactory, and spans from one static ActivitySource

- **Status:** Accepted
- **Date:** 2026-12-05
- **Deciders:** @polewskm (maintainer)

## Context

An operator who runs a service on the library cannot see how often a provider rebuilds its collection, how long a
rebuild takes, or whether a polling source's refreshes fail. A failed refresh reaches only the handler the consumer
wrote ([ADR-1010](1010-a-polling-refresh-reports-changed-or-unchanged-and-a-failure-goes-to-the-exception-handler.md)),
and a slow rebuild reaches nobody.
[#103](https://github.com/NCodeGroup/LiveCollections/issues/103), a story of
[#94](https://github.com/NCodeGroup/LiveCollections/issues/94), asks for rebuild and refresh counts, durations and
failures.

Sources and providers are built through the two factories and with `new`, so a decision on where a meter comes from has
to reach both. The C# conventions create a meter through `IMeterFactory`, and the template's
[ADR-0113](project-template/0113-metrics-have-one-owner-per-signal-and-bounded-dimensions.md) gives each signal one
owner and bounds its dimensions. The template's
[ADR-0114](project-template/0114-one-activity-source-named-like-its-meter.md) uses one static `ActivitySource` named
like its meter. The shape the records build on is settled: an exception from a consumer's change callback never reaches
the source that signalled
([ADR-1016](1016-an-exception-from-a-consumers-change-callback-never-reaches-the-source-that-signalled.md)), and one
internal cached rebuild serves every provider
([ADR-1021](1021-one-internal-change-signal-and-one-internal-cached-rebuild-serve-every-provider-and-data-source.md)).
Every kind takes its options through one sealed options type
([ADR-1024](1024-collectionprovider-and-the-factories-take-every-option-through-one-sealed-options-type-per-kind.md)).
On-demand refreshes are decided in
[ADR-1034](1034-a-polling-source-refreshes-on-demand-and-changedifdifferent-reports-an-unchanged-poll.md), and the
polling options type in
[ADR-1036](1036-a-failed-polling-refresh-backs-off-exponentially-with-equal-jitter-up-to-a-cap.md).

## Decision

- `public static class LiveCollectionsTelemetry` in `NCode.LiveCollections` holds
  `public const string MeterName = "NCode.LiveCollections"` and an `ActivitySourceName` of the same value. One internal
  metrics class holds the instruments and creates them from `IMeterFactory.Create(...)`.
- The meter reaches objects through the default factories. `DefaultCollectionProviderFactory` has a constructor
  `(IMeterFactory meterFactory)`, and `DefaultCollectionDataSourceFactory` one
  `(TimeProvider timeProvider, IMeterFactory meterFactory)`. The container picks them when the host registered
  `IMeterFactory`, as `Host.CreateApplicationBuilder` does, and otherwise the constructors without one: `()` for the
  provider factory and `(TimeProvider timeProvider)` for the data source factory, since `AddLiveCollections()` always
  registers a `TimeProvider`. `AddLiveCollections()` does not call `AddMetrics()`: the host opts in, as ADR-0113 says.
- For an object built with `new`, `CollectionProviderOptions` in
  [CollectionProviderOptions.cs](../../src/NCode.LiveCollections.Abstractions/CollectionProviderOptions.cs) gains
  `IMeterFactory? MeterFactory { get; init; }`, and `PeriodicPollingCollectionDataSourceOptions` (ADR-1036) gains the
  same property, as ADR-1024 shapes. A `null` value records nothing. Whichever of
  [#102](https://github.com/NCodeGroup/LiveCollections/issues/102) and #103 lands second adds the polling property. An
  object a default factory creates records to the factory's meter unless its options name one. A class derived from
  `BaseCollectionProvider<TItem, TCollection>` and a polling source built without options record nothing.
- Each instrument is a histogram in seconds (`s`) whose count is the count, so no separate counter measures the same
  signal:
  - `ncode.livecollections.provider.rebuild.duration` measures each build of a provider's collection, first or later. It
    is recorded once, in the shared `ChangeSignalingCache<TValue>` path in
    [ChangeSignalingCache.cs](../../src/NCode.LiveCollections/ChangeSignalingCache.cs), for providers only: a composite
    feeds a provider whose rebuild is measured. It carries the attribute `error.type` only when the build throws.
  - `ncode.livecollections.polling.refresh.duration` measures each refresh. It carries
    `ncode.livecollections.polling.refresh.trigger` (`timer` or `on_demand`),
    `ncode.livecollections.polling.refresh.outcome` (`changed`, `unchanged` or `failed`), and `error.type` when the
    outcome is `failed`.
  - `error.type` is the exception's full type name, as the OpenTelemetry semantic conventions define it
    ([error attributes](https://opentelemetry.io/docs/specs/semconv/attributes-registry/error/), read 2026-12-05).
  - A refresh that disposal ends records nothing.
  - The bucket advice is `[0.0001, 0.0005, 0.001, 0.005, 0.01, 0.05, 0.1, 0.5, 1]` for rebuilds and
    `[0.005, 0.01, 0.025, 0.05, 0.1, 0.25, 0.5, 1, 2.5, 5, 10, 30]` for refreshes.
- An exception from a consumer's callback is no refresh failure and is recorded nowhere: the refresh that signalled
  records `changed` (ADR-1016).
- One static `ActivitySource` is named `NCode.LiveCollections`. The spans `ncode.livecollections.provider.rebuild` and
  `ncode.livecollections.polling.refresh` mirror the histograms with the same attributes, and a failure sets the status
  `Error`, as ADR-0114 says.
- The catalog in [metrics.md](../metrics.md) lists every instrument and span, and #103 writes it.

## Options considered

- A static `Meter`. Rejected: it supersedes the template's ADR-0113, which `AGENTS.md` would have to list, it shares
  instruments across hosts and tests in one process, and the `MeterFactory` option reaches the objects built with `new`.
- A fallback static meter when no factory is given, as `HttpClient` does. Rejected for the same reasons.
- A rebuild counter beside the histogram. Rejected: a signal has one owner, and the histogram's count is the count.
- A separate refresh failure counter. Rejected: the histogram's `outcome` and `error.type` count the failures.

## Consequences

- Nothing is recorded until a host registers `IMeterFactory` or a caller sets `MeterFactory`.
- Tests use a `MetricCollector<T>` over their own meter factory, so no test sees another test's measurements.
- Each default factory gains a constructor, and the container resolves the one whose parameters it can satisfy. A
  consumer that registers its own factory is unaffected.

## References

- [CollectionProviderOptions.cs](../../src/NCode.LiveCollections.Abstractions/CollectionProviderOptions.cs)
- [ChangeSignalingCache.cs](../../src/NCode.LiveCollections/ChangeSignalingCache.cs)
- [metrics.md](../metrics.md)
- [ADR-0113](project-template/0113-metrics-have-one-owner-per-signal-and-bounded-dimensions.md): Metrics have one owner
  per signal and only bounded dimensions
- [ADR-0114](project-template/0114-one-activity-source-named-like-its-meter.md): A project traces its own mechanisms
  through one activity source named like its meter
- [ADR-1010](1010-a-polling-refresh-reports-changed-or-unchanged-and-a-failure-goes-to-the-exception-handler.md): A
  polling refresh reports Changed or Unchanged, and a failure goes to the exception handler
- [ADR-1016](1016-an-exception-from-a-consumers-change-callback-never-reaches-the-source-that-signalled.md): An
  exception from a consumer's change callback never reaches the source that signalled
- [ADR-1021](1021-one-internal-change-signal-and-one-internal-cached-rebuild-serve-every-provider-and-data-source.md):
  One internal change signal and one internal cached rebuild serve every provider and data source, and a provider
  subscribes to its sources directly
- [ADR-1024](1024-collectionprovider-and-the-factories-take-every-option-through-one-sealed-options-type-per-kind.md):
  `CollectionProvider` and the factories take every option through one sealed options type per kind
- [ADR-1034](1034-a-polling-source-refreshes-on-demand-and-changedifdifferent-reports-an-unchanged-poll.md): A polling
  source refreshes on demand, and ChangedIfDifferent reports an unchanged poll
- [ADR-1036](1036-a-failed-polling-refresh-backs-off-exponentially-with-equal-jitter-up-to-a-cap.md): A failed polling
  refresh backs off exponentially, with equal jitter, up to a cap
- [Error attributes](https://opentelemetry.io/docs/specs/semconv/attributes-registry/error/) (read 2026-12-05)
- [#102](https://github.com/NCodeGroup/LiveCollections/issues/102)
- [#103](https://github.com/NCodeGroup/LiveCollections/issues/103)
- [#94](https://github.com/NCodeGroup/LiveCollections/issues/94)
