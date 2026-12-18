# Architecture Decision Records

How NCode.Collections.Providers records its decisions: one short Markdown file per decision, kept in this folder and changed in
the same pull request as the code it explains.

## When to Write One

Write a record for a non-obvious choice that someone would otherwise question again: a design with real alternatives,
a trade-off that looks wrong without its reasons, or a departure from the project template. The conventions themselves
go in `AGENTS.md` or the instruction files it lists; a record explains why a convention is what it is.
`/analyze-decision` compares the options and writes one, in a worktree of its own, where it lands with the plan that
builds it. Work bigger than one plan starts as a design document in `docs/designs/`, from
[its template](../designs/_template.md), and each of its decisions becomes a record here when its phase lands.

## How to Write One

- Copy [0000-template.md](0000-template.md) to `NNNN-kebab-case-title.md`, starting from `1000`. Numbers below 1000
  are the project template's, in [project-template/](project-template/README.md), so an ADR number names one record
  across both folders. `.template/Test-AdrIndex.ps1` fails a new record numbered below 1000; records the project
  already had keep their numbers.
- Take a number no one else holds. Fetch first, then take the next number above both the highest record numbered 1000
  or more on `origin/<default branch>` and any record an open branch, pull request or worktree is writing. Check again
  after rebasing or merging the default branch, and when the number was taken meanwhile, renumber the file, its title,
  its index row and every link to it. Two records never share a number; `.template/Test-AdrIndex.ps1` fails when they
  do.
- Add the record to the index below, in the same change.

## Statuses

- `Proposed`: the decision is open.
- `Accepted`: the decision holds.
- `Deprecated`: the decision no longer applies, and nothing replaces it.
- `Superseded by NNNN`: a later record replaces it whole.

Never rewrite the decision of an accepted record; fixing a typo or a broken link is fine. A changed decision is a new
record, and the old record's status and index row say so. When the new record changes only part of the old one, the old
one stays `Accepted` with a note, "Accepted (amended by NNNN)", and the new one's index row says "(amends NNNN)". A
record amended again keeps each number in its note, in ascending order, such as "Accepted (amended by 0012 and 0015)",
and an index row whose record both amends one and is amended holds both notes, the amends first. The old record's text
is not edited beyond its status line. A record that one record replaces while another changes the rules it held, in the
same change, names both on its status line and index row, "Superseded by NNNN and MMMM", and drops its "(amended by
NNNN)" note: an earlier amendment stays recorded in the amending record's `Amends:` line and its index row.

## What a Record Is

A record is a decision the project made, not an authority. Where an external standard or current security practice
governs, it wins: a record that conflicts with one is superseded to align with it, never cited to justify the
deviation.

## Writing Rules

- Write every section in the present tense, so it reads the same a year later: what is, and why. Avoid words that
  date it, such as "now", "new", "currently", "previously", "originally", "we decided to change" or "the first
  version"; the history belongs in the commit log and in the records a record supersedes.
- Give a volatile fact (a price, a quota, a limit, a supported version) its source and the date it was read, and mark
  an estimate as an estimate.
- Name a pinned tool, package, action or template version by the file that pins it, such as a workflow or
  `.copier-answers.yml`, never by its version number, so a routine pin bump leaves the record true.
- Keep a record short, and link to the code, issues and records it depends on rather than restating them.
- Cite every entry under References in the Context, Decision or Consequences, and drop an entry the body doesn't
  cite.

## The Template's Decisions

The project template's own decisions are in [project-template/](project-template/README.md). Template updates replace
that folder. To decide otherwise, write a record here that says "Supersedes: project-template ADR-NNNN" and list the
override in `AGENTS.md`.

## Index

One row per record of NCode.LiveCollections's own, numbered from 1000; an empty table means it has none. The template's
records are indexed in [project-template/](project-template/README.md).

| ADR | Decision | Status |
| --- | --- | --- |
| [ADR-1000](1000-each-release-is-tagged-and-published-as-its-pull-request-merges.md) | Each release is tagged and published through `release: tag+release` as its pull request merges | Accepted |
| [ADR-1001](1001-packages-are-published-through-the-templates-publish-workflow-and-trusted-publishing.md) | Packages reach nuget.org through the template's `publish.yml` and trusted publishing; `main.yml` and its API key go | Accepted (amended by 1005) |
| [ADR-1002](1002-version-2-targets-only-supported-lts-and-renames-the-polling-delegates.md) | 2.0.0 drops the older LTS's target framework, renames the polling delegates to `HandleExceptionCallback` and `RefreshCollectionCallback`, and carries assembly version 2.0.0.0 | Accepted (amended by 1005) |
| [ADR-1003](1003-narrative-guides-are-served-at-collections-providers-ncode-io.md) | Narrative guides built by the NCodeGroup/docs toolchain are served from GitHub Pages at collections-providers.ncode.io | Superseded by 1013 |
| [ADR-1004](1004-the-ncode-review-pin-bump-keeps-its-auto-merge-exception.md) | Dependabot's NCode Review pin bump keeps its auto-merge exception to "a person merges every pull request" | Accepted |
| [ADR-1005](1005-the-library-is-named-ncode-livecollections.md) | The library, its packages, namespaces and repository are named NCode.LiveCollections from 2.0.0, and `AddCollectionProviders()` is `AddLiveCollections()` | Accepted (amends 1001, 1002, 1003) |
| [ADR-1006](1006-readme-samples-are-tests-copied-into-the-readmes.md) | The readme samples are tests in ReadmeSamplesTests.cs that MarkdownSnippets copies into the readmes, and build/gate.ps1 fails when they differ | Accepted |
| [ADR-1007](1007-a-provider-rebuilds-its-collection-when-any-change-token-it-aggregates-signals.md) | A provider subscribes on first use to each data source's and extra producer's change token, rebuilds its whole collection on any signal, and signals its own token after the rebuild | Accepted (amended by 1021, 1024, 1039) |
| [ADR-1008](1008-data-comes-from-static-observable-composite-and-periodic-polling-sources.md) | Data comes from four kinds of source, static, observable collection, composite and periodic polling, and a provider is itself a data source | Accepted (amended by 1023, 1025, 1028, 1029, 1030, 1031) |
| [ADR-1009](1009-owns-decides-who-disposes-a-data-source-or-its-items.md) | `owns` makes a provider or composite dispose its data sources and a static or observable source dispose its items; a polling source, the AsDataSource adapter and extra change-token producers own nothing | Superseded by 1027 (amended by 1018, 1021, 1022, 1023) |
| [ADR-1010](1010-a-polling-refresh-reports-changed-or-unchanged-and-a-failure-goes-to-the-exception-handler.md) | A polling refresh gets the state, the current collection and the disposal token and returns Changed or Unchanged; a failure goes to the exception handler, and a handler that throws, as the default does, ends polling | Accepted (amended by 1016, 1034, 1036) |
| [ADR-1011](1011-reads-take-no-lock-and-rebuilds-run-one-at-a-time-under-the-providers-lock.md) | Reads of a built collection take no lock; initialization and rebuilds run one at a time under the provider's lock, and the change token signals after the rebuild, outside the lock | Accepted (amended by 1016, 1020, 1021, 1025) |
| [ADR-1012](1012-the-documentation-sites-samples-are-tests-and-its-api-map-is-checked-against-the-public-api.md) | The site's samples are tests in NCode.LiveCollections.Site.Tests, and build/Assert-ApiMap.ps1 checks its API map against the public API in the gate | Accepted (amended by 1013, 1041) |
| [ADR-1013](1013-the-documentation-site-is-served-at-livecollections-ncode-io.md) | The documentation site is served from GitHub Pages at livecollections.ncode.io, by ADR-1003's host rule applied to NCode.LiveCollections | Accepted (supersedes 1003, amends 1012) |
| [ADR-1014](1014-a-polling-sources-timer-ticks-on-an-injected-timeprovider.md) | A polling source's timer ticks on a `TimeProvider`: an optional source constructor parameter, a `DefaultCollectionDataSourceFactory` constructor, and `TimeProvider.System` registered by `AddLiveCollections()` unless one is | Accepted |
| [ADR-1015](1015-the-packages-depend-on-the-microsoft-extensions-band-of-their-target-framework.md) | Every Microsoft.Extensions package is on the major version of the packages' target framework, Dependabot offers none of their majors, and a test checks the library assemblies' references | Accepted |
| [ADR-1016](1016-an-exception-from-a-consumers-change-callback-never-reaches-the-source-that-signalled.md) | An exception a consumer's change callback throws is dropped by the source that signals: it never reaches the source's exception handler, ends polling or stops another consumer's callback | Accepted (amends 1010, 1011; amended by 1019) |
| [ADR-1017](1017-a-public-constructor-or-factory-method-rejects-a-null-argument-it-cannot-use.md) | Each public or protected constructor, factory method and `AsDataSource` throws an `ArgumentNullException` naming the parameter for a `null` argument it cannot use, at the call that passed it; parameters that may be `null` stay as they are | Accepted (amended by 1023) |
| [ADR-1018](1018-an-owning-static-or-observable-source-disposes-each-item-that-implements-idisposable-at-run-time.md) | An owning static or observable source disposes each item that implements IDisposable at run time, whatever T is declared as, and a disposed static source's Collection throws ObjectDisposedException | Accepted (amends 1009; amended by 1027) |
| [ADR-1019](1019-the-observable-source-the-composite-and-the-provider-drop-a-consumers-callback-exception.md) | The observable source, the composite and the provider drop an exception a consumer's change callback throws, so an edit of the observable collection never throws it; the fix is not a breaking change and ships as a patch | Accepted (amends 1016) |
| [ADR-1020](1020-a-build-that-disposes-its-own-source-caches-nothing-and-collection-throws-objectdisposedexception.md) | A build that disposes its own source caches nothing, and each Collection getter reads its cached state once and throws ObjectDisposedException after disposal, never null; the fix is not a breaking change and ships as a patch | Accepted (amends 1011) |
| [ADR-1021](1021-one-internal-change-signal-and-one-internal-cached-rebuild-serve-every-provider-and-data-source.md) | One internal change signal and one internal cached rebuild serve every provider and data source, and a provider over several sources subscribes to them directly instead of through an internal composite; the refactor is not a breaking change and ships as a patch | Accepted (amends 1007, 1009, 1011) |
| [ADR-1022](1022-providers-and-built-in-data-sources-are-both-idisposable-and-iasyncdisposable-and-dispose-never-waits.md) | Providers and the built-in data sources are both `IDisposable` and `IAsyncDisposable`, every factory method returns `IDisposableCollectionDataSource<T>`, and a synchronous `Dispose` never waits: the polling source cancels its loop, and an owned async-only source makes `Dispose` throw after the rest is disposed; the change is breaking and ships in 3.0.0 | Accepted (amends 1009; amended by 1038) |
| [ADR-1023](1023-every-collection-provider-is-a-data-source-asdatasource-is-removed-and-the-breaking-stories-ship-together-as-4-0-0.md) | `ICollectionProvider<TItem, TCollection>` is an `IDisposableCollectionDataSource<TItem>`, so every provider feeds another through the interface, `AsDataSource()` is removed, and an owning provider disposes an inner provider like any source; #116, #117, #118, #120 and #121 ship together as 4.0.0 | Accepted (amends 1008, 1009, 1017) |
| [ADR-1024](1024-collectionprovider-and-the-factories-take-every-option-through-one-sealed-options-type-per-kind.md) | `CollectionProvider` and both factories take every option through one sealed options type per kind, `CollectionProviderOptions` and `CompositeCollectionDataSourceOptions<T>`, as the last parameter of an overload; a method with an options overload has no optional parameter, and a later option is a new property; the change is breaking for implementers of the factory interfaces and ships in 4.0.0 | Accepted (amends 1007; amended by 1027) |
| [ADR-1025](1025-every-built-in-source-and-provider-hands-out-a-snapshot-that-is-safe-to-read-from-any-thread.md) | Every built-in source hands out a snapshot that is safe to read from any thread: the observable source copies its items on each change, the composite materializes `CombineFunc`'s result, and a provider over several sources hands its collection factory an immutable concatenation, so `items => items` is safe; the change is breaking and ships in 4.0.0 | Accepted (amends 1008, 1011) |
| [ADR-1026](1026-the-public-leaf-types-are-sealed-and-inullchangetoken-is-removed.md) | `CollectionProvider<TItem, TCollection>`, `DefaultCollectionDataSourceFactory` and `DefaultCollectionProviderFactory` are sealed, `INullChangeToken` and its registration by `AddLiveCollections()` are removed, and `NullChangeToken.Singleton`, typed as `IChangeToken`, is the one token that never signals; the change is breaking and ships in 4.0.0 | Accepted |
| [ADR-1027](1027-owns-means-the-data-sources-a-provider-or-composite-is-given-and-defaults-to-true-and-disposeitems-disposes-a-sources-items.md) | `owns` has one meaning and one default: whether a provider or a composite disposes the data sources it is given, `true` unless `owns: false` is passed, for one source and for several alike, and a static or observable source disposes its items only with `disposeItems: true`; the change is breaking and ships in 4.0.0 | Accepted (supersedes 1009, amends 1018, 1024) |
| [ADR-1028](1028-a-mutable-data-source-swaps-an-immutable-snapshot-under-its-lock-and-signals-once-per-call.md) | `MutableCollectionDataSource<T>` holds an `ImmutableArray<T>` snapshot that `Replace`, `Update`, `Add`, `AddRange`, `Remove` and `Clear` swap under its lock, signalling once per call that changes it; `IMutableCollectionDataSource<T>` and `CreateMutable` reach it through the factory, and it never disposes its items | Accepted (amends 1008) |
| [ADR-1029](1029-a-change-token-data-source-loads-on-first-read-and-a-failed-reload-keeps-its-last-snapshot.md) | `ChangeTokenCollectionDataSource<T>` loads on first read and reloads on each signal of its producer's token; a failed reload keeps the last snapshot and goes to an optional handler, and without one, or when it throws, reloading ends; `CreateChangeToken` reaches it through the factory | Accepted (amends 1008; amended by 1039) |
| [ADR-1030](1030-derived-data-sources-are-transform-selectitems-whereitems-and-concatsources-and-own-their-source.md) | `Transform`, `SelectItems`, `WhereItems` and `ConcatSources` extend `ICollectionDataSource<T>`, return an `IDisposableCollectionDataSource<TResult>` that caches an `ImmutableArray<TResult>` snapshot rebuilt once per signal, own their source unless given `owns: false`, and have no factory members | Accepted (amends 1008) |
| [ADR-1031](1031-debounce-signals-once-after-a-quiet-period-with-its-sources-latest-snapshot.md) | `Debounce(quietPeriod, timeProvider)` signals on the trailing edge only, once its source has been quiet for a period of 1 ms to 4,294,967,294 ms, and hands out the snapshot it reads then; it owns its source unless given `owns: false` | Accepted (amends 1008; amended by 1038) |
| [ADR-1032](1032-the-consumer-helpers-extend-the-narrowest-receiver-and-watchasync-yields-only-the-latest-collection.md) | `WaitForChangeAsync` extends `ISupportChangeToken`; `OnChange` and `WatchAsync` extend `ICollectionDataSource<T>` and `ICollectionProvider<TItem, TCollection>`, whose members win on a provider; `OnChange` runs on the signalling thread, and `WatchAsync` yields the current collection, then only the latest after each burst | Accepted (amended by 1038, 1039, 1040) |
| [ADR-1033](1033-a-collection-diff-counts-duplicates-ignores-order-and-holds-the-added-and-removed-items.md) | `CollectionDiff.Compute` diffs two collections as multisets under an `IEqualityComparer<T>`, ignoring order, into a sealed `CollectionDiff<T>` with `ImmutableArray<T>` `Added` and `Removed`; `WatchDiffsAsync` yields the current items as added, then each non-empty diff between the collections `WatchAsync` yields | Accepted |
| [ADR-1034](1034-a-polling-source-refreshes-on-demand-and-changedifdifferent-reports-an-unchanged-poll.md) | `IRefreshableCollectionDataSource<T>.RefreshAsync` refreshes a polling source on demand, never overlapping a timer refresh, and throws its failure to the caller; `CreatePeriodicPolling` returns it; `RefreshCollectionResults.ChangedIfDifferent` returns `Unchanged` for equal items in the same order | Accepted (amends 1010) |
| [ADR-1035](1035-meters-come-from-imeterfactory-and-spans-from-one-static-activitysource.md) | Meters come from `IMeterFactory`, through the default factories' constructors and a `MeterFactory` option, and spans from one static `ActivitySource`, both named `NCode.LiveCollections`; one duration histogram in seconds each for provider rebuilds and polling refreshes, with `error.type` on failure | Accepted |
| [ADR-1036](1036-a-failed-polling-refresh-backs-off-exponentially-with-equal-jitter-up-to-a-cap.md) | `PeriodicPollingCollectionDataSourceOptions.MaxBackoffDelay` makes each consecutive failed timer refresh wait an exponentially growing, equally jittered delay of at least one interval, capped, before the next; ticks restart after a success; an internal `IRandomSource` keeps tests deterministic | Accepted (amends 1010) |
| [ADR-1037](1037-addcollectionprovider-registers-a-singleton-provider-that-the-container-disposes.md) | `AddCollectionProvider` and `AddKeyedCollectionProvider` add `ICollectionProvider<TItem, TCollection>` as a singleton built by the caller's factory, with `AddSingleton` semantics rather than `TryAdd`, call `AddLiveCollections()`, and leave disposal to the container, synchronous or asynchronous | Accepted |
| [ADR-1038](1038-a-disposed-source-signals-the-change-token-it-handed-out-once-after-releasing-everything-else.md) | Disposing a provider or a built-in data source signals the change token it handed out once, last, after it has released everything else and its lock; `Collection` and `GetChangeToken()` still throw `ObjectDisposedException`, a pending wait completes and a `ChangeToken.OnChange` subscription ends; the change is breaking and ships in 5.0.0 | Accepted (amends 1022, 1031, 1032) |
| [ADR-1039](1039-the-library-follows-a-change-token-producer-through-one-internal-subscription.md) | Every subscription the library makes to a change token producer goes through one internal subscription, never `ChangeToken.OnChange`, which can stop following when its tokens signal from several threads at once; each token's signal advances it exactly once, `Dispose` never waits, and a consumer's or a producer's exception is dropped | Accepted (amends 1007, 1029, 1032) |
| [ADR-1040](1040-on-a-provider-an-onchange-method-group-over-ienumerable-is-ambiguous-and-no-member-is-added-for-it.md) | On a provider, a method group over `IEnumerable<TItem>` passed to `OnChange` is CS0121, so a consumer passes a lambda or a method over `TCollection`; no third `OnChange` is added, because lambdas would bind to it and lose `TCollection` | Accepted (amends 1032) |
| [ADR-1041](1041-the-api-map-is-a-json-file-whose-entries-cover-each-public-api-line-once.md) | The site's API map is `docs/site/_components/data/api-map.json`, drawn as cards by `ApiMap.astro`, with each entry's signatures, summary, page and the exact public API lines it covers; `build/Assert-ApiMap.ps1` fails unless every line is in exactly one entry, and `samples` is `tests/**/*.cs` | Accepted (amends 1012; amended by 1042) |
| [ADR-1042](1042-the-documentation-site-is-laid-out-on-the-toolchains-library-master-page.md) | The site is laid out on the NCodeGroup/docs toolchain's library master page, pinned at v0.23.0: the toolchain draws the hero, the badges, "Find your situation" and the API map from `site.config.json`, the landing page's frontmatter and `data/api-map.json`, and `_components/` holds only the site's own drawings | Accepted (amends 1041) |
| [ADR-1043](1043-both-packages-are-trim-and-native-aot-compatible-and-a-published-smoke-application-proves-it.md) | Both packages set `IsTrimmable` and `IsAotCompatible` and build with no trim or AOT warning; `tests/NCode.LiveCollections.AotSmoke`, published with `PublishAot`, exercises the static, observable, mutable, composite, change token and periodic polling data sources, the provider and its registration with `AddCollectionProvider`, the `SelectItems`, `WhereItems`, `Transform`, `ConcatSources` and `Debounce` operators, `WatchAsync`, `WatchDiffsAsync`, `CollectionDiff` and the rebuild and refresh metrics, `build/Test-Aot.ps1` publishes and runs it, and CI's `aot` job runs that script | Accepted |
