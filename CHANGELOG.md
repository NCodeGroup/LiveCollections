# Changelog

All notable changes to this project are documented in this file.

The format is based on [Keep a Changelog 1.1.0](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

### Changed

- Package validation compares each package with the published 5.0.0 package.

## [3.0.1] - 2026-12-05

### Fixed

- Disposing a provider or a data source from a UI or other context-bound thread no longer resumes its continuations on that thread: every `await` in the libraries uses `ConfigureAwait(false)`, and the build enforces it with CA2007 ([#119](https://github.com/NCodeGroup/LiveCollections/issues/119)).

## [3.0.0] - 2026-12-05

### Changed

- **Breaking:** Providers and the built-in data sources are both `IDisposable` and `IAsyncDisposable`, so a provider in a DI container that is disposed synchronously, such as with `using var serviceProvider = services.BuildServiceProvider();`, no longer throws. `ICollectionProvider<TItem, TCollection>` gains `IDisposable`, so a class that implements it must add `Dispose()`; `BaseCollectionProvider` gains `Dispose()` and a virtual `DisposeCore()`, so a subclass that overrides `DisposeAsyncCore()` must also override `DisposeCore()`, or its own resources are released by `DisposeAsync()` only. `IAsyncDisposableCollectionDataSource<T>` is removed, and `IDisposableCollectionDataSource<T>` is both `IDisposable` and `IAsyncDisposable`: `CreateStatic`, `CreateComposite` and `CreatePeriodicPolling` return it, as `CreateObservable` does, so register a created source with `services.AddSingleton<ICollectionDataSource<T>>(dataSource)`. `Dispose()` never waits: the polling source cancels its loop and returns, and an owned source that is only `IAsyncDisposable` is disposed by `DisposeAsync()` alone, since `Dispose()` disposes everything else and then throws `InvalidOperationException` for it. `DisposeAsync()` disposes what it did before ([#115](https://github.com/NCodeGroup/LiveCollections/issues/115), [ADR-1022](docs/decisions/1022-providers-and-built-in-data-sources-are-both-idisposable-and-iasyncdisposable-and-dispose-never-waits.md)). The change departs from the template's ADR-0136 deprecate-then-remove rule, as ADR-1002 did, so the release is 3.0.0.

## [2.0.10] - 2026-12-05

### Changed

- A provider over several data sources subscribes to each of them directly instead of through an internal composite, so a signal swaps the provider's change token once, and the providers, the composite, the observable source and the polling source share one internal implementation of the change-signalling pattern ([#114](https://github.com/NCodeGroup/LiveCollections/issues/114), [ADR-1021](docs/decisions/1021-one-internal-change-signal-and-one-internal-cached-rebuild-serve-every-provider-and-data-source.md)).

## [2.0.9] - 2026-12-05

### Fixed

- The `Collection` property of a `CompositeCollectionDataSource<T>` no longer returns `null` when the composite is disposed on another thread during the read, and a provider or composite whose `CreateCollection` or `CombineFunc` disposes it during the first build no longer caches the built collection: `Collection` throws `ObjectDisposedException`, as documented ([#113](https://github.com/NCodeGroup/LiveCollections/issues/113), [ADR-1020](docs/decisions/1020-a-build-that-disposes-its-own-source-caches-nothing-and-collection-throws-objectdisposedexception.md)).

## [2.0.8] - 2026-12-05

### Fixed

- An exception thrown by a consumer's change callback, such as a provider's `CreateCollection`, a composite's `CombineFunc` or a callback registered on a change token, no longer reaches the code that edited an `ObservableCollection<T>` or the source that signalled a composite or a provider: the source drops it and every other consumer still receives the change ([#112](https://github.com/NCodeGroup/LiveCollections/issues/112), [ADR-1019](docs/decisions/1019-the-observable-source-the-composite-and-the-provider-drop-a-consumers-callback-exception.md)).

## [2.0.7] - 2026-12-05

### Fixed

- **Breaking:** An owning static or observable data source disposes each item that implements `IDisposable` at run time, whatever the item type `T` is declared as: items typed as `object`, as an interface without `IDisposable` or as a struct are disposed, and items that don't implement it are skipped. `StaticCollectionDataSource<T>` is marked disposed whether or not it owns its items, and its `Collection` throws `ObjectDisposedException` afterwards, as the other sources' do ([#111](https://github.com/NCodeGroup/LiveCollections/issues/111), [ADR-1018](docs/decisions/1018-an-owning-static-or-observable-source-disposes-each-item-that-implements-idisposable-at-run-time.md)).

## [2.0.6] - 2026-12-05

### Fixed

- Disposing a polling source no longer passes a cancellation to the exception handler when the refresh cancels through a token linked to the one it receives: any `OperationCanceledException` the refresh throws while polling is being stopped ends polling quietly, while one thrown at any other time, such as an `HttpClient` timeout, still reaches the handler ([#110](https://github.com/NCodeGroup/LiveCollections/issues/110)).

## [2.0.5] - 2026-12-05

### Fixed

- Each public constructor of the providers and data sources, each method of `DefaultCollectionDataSourceFactory` and `DefaultCollectionProviderFactory`, and `AsDataSource` throws an `ArgumentNullException` naming the parameter when it is passed `null` where a value is required, instead of failing later or ending polling with no error. `state`, `handleExceptionAsync` and `timeProvider` on the polling source may still be `null` ([#109](https://github.com/NCodeGroup/LiveCollections/issues/109), [ADR-1017](docs/decisions/1017-a-public-constructor-or-factory-method-rejects-a-null-argument-it-cannot-use.md)).

## [2.0.4] - 2026-12-05

### Fixed

- An exception thrown by a consumer's change callback no longer reaches a polling source's `HandleExceptionCallback` or ends polling: the source drops it, signals every other consumer, and refreshes on the next tick. The handler receives only what the refresh throws ([#108](https://github.com/NCodeGroup/LiveCollections/issues/108), [ADR-1016](docs/decisions/1016-an-exception-from-a-consumers-change-callback-never-reaches-the-source-that-signalled.md)).

## [2.0.3] - 2026-12-05

### Fixed

- A rebuild that throws, because `CreateCollection` or `CombineFunc` throws, leaves a collection provider or composite data source as it was: it keeps its previous collection and change token, and the next signal whose rebuild succeeds signals the token its consumers already hold ([#107](https://github.com/NCodeGroup/LiveCollections/issues/107)).

## [2.0.2] - 2026-12-05

### Changed

- Updated from project-template v0.167.1 to v0.173.0: agent workflow commands, decision records and the template's scripts. Claude Code keeps no auto memory for this repository, and a lesson no change holds goes into an issue ([ADR-0090](docs/decisions/project-template/0090-claude-codes-auto-memory-is-off-and-a-lesson-no-change-holds-is-an-issue.md)); the merge gate's landing check counts the NCode Review Approver's approval of the head where its secret can't be read ([ADR-0091](docs/decisions/project-template/0091-the-landing-check-counts-the-approvers-approval-of-the-head-where-its-secret-cant-be-read.md)); and `build/Install-Dotnet.ps1`, `build/Test-DotnetSupport.ps1`, `build/Update-Baseline.ps1` and `.template/Test-ReproducibleBuild.ps1` need PowerShell 7.6 or later, which `CONTRIBUTING.md` and `AGENTS.md` name.

### Fixed

- A provider whose collection is a value type, such as an `ImmutableArray<T>`, builds the collection on the first read of `Collection`, follows its sources when only `Collection` is read, and throws `ObjectDisposedException` from `Collection` after it is disposed ([#106](https://github.com/NCodeGroup/LiveCollections/issues/106)).

## [2.0.1] - 2026-12-05

### Added

- Property tests with FsCheck.Xunit and fixed replay seeds for `CompositeCollectionDataSource<T>`, which OpenSSF Scorecard's Fuzzing check detects.

### Changed

- Package validation compares each package with the published 2.0.0 package, and the baseline workflow raises it after each later release ([#64](https://github.com/NCodeGroup/LiveCollections/issues/64), [ADR-1005](docs/decisions/1005-the-library-is-named-ncode-livecollections.md)).
- `docs/best-practices-badge.md` says where the project stands at bestpractices.dev as project 17486: it holds the passing badge, and the page names the criteria that keep silver and gold from being earned; `ROADMAP.md` aims for silver next ([#36](https://github.com/NCodeGroup/LiveCollections/issues/36)).
- `AGENTS.md` names a `ServiceCollection` local `services`, links issues and pull requests by the repository's current name, and says a version is on nuget.org once its registration index lists it; `docs/decisions/README.md` asks a record to cite every References entry in its body ([#90](https://github.com/NCodeGroup/LiveCollections/issues/90)).
- ADR-1013 amends ADR-1012's `repository.url` decision, which names the repository as it was accepted ([#84](https://github.com/NCodeGroup/LiveCollections/issues/84)).
- Dependabot offers no new major of a `Microsoft.Extensions.*` package: their band moves with the packages' target framework, in the planned move to the next LTS ([#122](https://github.com/NCodeGroup/LiveCollections/issues/122), [ADR-1015](docs/decisions/1015-the-packages-depend-on-the-microsoft-extensions-band-of-their-target-framework.md)).

### Fixed

- `./build/Assert-Markdown.ps1` skips code fences by CommonMark's rules before it looks for a snippet marker: a shorter backtick run doesn't close a longer fence, only a bare run closes one, and a fence that never closes runs to the end of the file ([#83](https://github.com/NCodeGroup/LiveCollections/issues/83)).
- The `net10.0` target of `NCode.LiveCollections` and `NCode.LiveCollections.Abstractions` depends on `Microsoft.Extensions.DependencyInjection.Abstractions` and `Microsoft.Extensions.Primitives` 10.0.15, the band of its target framework, instead of 11.0.0, so an app on that framework runs the assemblies it ships with, and a project that pins that band restores the packages ([#122](https://github.com/NCodeGroup/LiveCollections/issues/122), [ADR-1015](docs/decisions/1015-the-packages-depend-on-the-microsoft-extensions-band-of-their-target-framework.md)).

## [2.0.0] - 2026-12-04

### Added

- Public API tracking with `PublicAPI.Shipped.txt` and `PublicAPI.Unshipped.txt`.
- `CONTRIBUTING.md`, `SECURITY.md`, `docs/decisions/` and the `build/dod.ps1` Definition of Done gate.
- A dev container, `.devcontainer/devcontainer.json` and `.devcontainer/Dockerfile`, so a GitHub Codespace or VS Code's Dev Containers opens with PowerShell 7 and the .NET SDK installed ([ADR-0062](docs/decisions/project-template/0062-a-projects-dev-container-is-set-up-as-copilots-runner-is.md)).
- CI's `Markdown checks` job fails on a relative link or heading anchor in a tracked Markdown file that points nowhere, `dependency-review.yml` fails a pull request that adds a dependency with a known vulnerability of moderate severity or above, and `merge-gate.yml` checks the default branch's merge gate every week ([ADR-0064](docs/decisions/project-template/0064-the-merge-gate-keeps-defects-off-the-default-branch-and-is-held-to-that-all-the-time.md)).
- Decision records for the release line ([ADR-1000](docs/decisions/1000-each-release-is-tagged-and-published-as-its-pull-request-merges.md)), publishing through trusted publishing ([ADR-1001](docs/decisions/1001-packages-are-published-through-the-templates-publish-workflow-and-trusted-publishing.md)), what the 2.0.0 major breaks ([ADR-1002](docs/decisions/1002-version-2-targets-only-supported-lts-and-renames-the-polling-delegates.md)), the documentation site's address ([ADR-1003](docs/decisions/1003-narrative-guides-are-served-at-collections-providers-ncode-io.md)) and the NCode Review pin bump's auto-merge exception ([ADR-1004](docs/decisions/1004-the-ncode-review-pin-bump-keeps-its-auto-merge-exception.md)) ([#47](https://github.com/NCodeGroup/Collections.Providers/issues/47)).
- Decision records describe the library's design: how a provider aggregates its data sources' change tokens and rebuilds its collection, the four kinds of data source, who disposes a data source or its items, what the periodic polling callbacks receive and return, and what a provider guarantees under concurrent reads and refreshes ([#52](https://github.com/NCodeGroup/Collections.Providers/issues/52), [ADR-1007](docs/decisions/1007-a-provider-rebuilds-its-collection-when-any-change-token-it-aggregates-signals.md), [ADR-1008](docs/decisions/1008-data-comes-from-static-observable-composite-and-periodic-polling-sources.md), [ADR-1009](docs/decisions/1009-owns-decides-who-disposes-a-data-source-or-its-items.md), [ADR-1010](docs/decisions/1010-a-polling-refresh-reports-changed-or-unchanged-and-a-failure-goes-to-the-exception-handler.md), [ADR-1011](docs/decisions/1011-reads-take-no-lock-and-rebuilds-run-one-at-a-time-under-the-providers-lock.md)).
- A documentation site of narrative guides at <https://livecollections.ncode.io/>, which is also each package's project page: a quick start, guides to combining data sources, reacting to changes, polling a remote source, owning and disposing, and implementing a data source, each with its pitfalls, concept pages on rebuilds, data sources and polling, and an API map. Every C# sample on it is a test in `tests/NCode.LiveCollections.Site.Tests`, and `./build/gate.ps1` fails when the API map and the public API differ ([#51](https://github.com/NCodeGroup/Collections.Providers/issues/51), [ADR-1012](docs/decisions/1012-the-documentation-sites-samples-are-tests-and-its-api-map-is-checked-against-the-public-api.md)).
- `PeriodicPollingCollectionDataSource` takes an optional `timeProvider`, and `DefaultCollectionDataSourceFactory` a constructor that takes a `TimeProvider`, which the polling timer ticks on; `AddLiveCollections()` registers `TimeProvider.System` unless a `TimeProvider` is registered, so a test drives polling with `FakeTimeProvider.Advance` instead of waiting ([#74](https://github.com/NCodeGroup/LiveCollections/issues/74), [ADR-1014](docs/decisions/1014-a-polling-sources-timer-ticks-on-an-injected-timeprovider.md)).

### Changed

- Updated from project-template v0.41.0 to v0.61.2: build settings, analyzers, CI, Dependabot configuration and agent workflow files. The public API is unchanged and is now tracked in `PublicAPI.Shipped.txt`.
- `AssemblyVersion` now moves only with the major version (`<major>.0.0.0`) instead of following the package version, so a 1.x release keeps the assembly identity 1.0.0.0.
- Updated from project-template v0.61.2 to v0.145.1, recording the contribution policy `curated`: issues and discussion are welcome, and code is by invitation while the design settles, as `CONTRIBUTING.md` and `README.md` say ([#25](https://github.com/NCodeGroup/Collections.Providers/issues/25)).
- Package and assembly versions come from `version.json` through Nerdbank.GitVersioning, and each pack is validated against the published 1.0.0 packages ([#25](https://github.com/NCodeGroup/Collections.Providers/issues/25)).
- Each package carries a readme of its own, so nuget.org shows the package's usage instead of the repository's README ([#25](https://github.com/NCodeGroup/Collections.Providers/issues/25)).
- `README.md` opens with the template's header and follows the .NET library layout, and the solution is `NCode.Collections.Providers.slnx` ([#25](https://github.com/NCodeGroup/Collections.Providers/issues/25)).
- `GOVERNANCE.md` names the maintainer and the owners, `ROADMAP.md` lists the plans for the next twelve months and what is ruled out, and `docs/assurance-case.md` states the security requirements, the threat model, the design principles and the weaknesses they counter ([#33](https://github.com/NCodeGroup/Collections.Providers/issues/33)).
- Updated from project-template v0.145.1 to v0.153.0: agent workflow commands, decision records and CI; `AGENTS.md`'s Landing section names `merge: person`, so a person still merges every pull request.
- Each package readme opens with the template's header block, the package id with its CI, target framework and license badges, and `README.md`'s `## Project` list opens with the template's block; CI fails on a gap in either ([ADR-0061](docs/decisions/project-template/0061-a-librarys-package-readmes-and-project-list-are-template-owned-blocks.md)).
- `.github/workflows/code-review.yml` drops its commented ADR-0009 exception for the NCode Review v1.7.0 pin, which is past the three-day cooldown, and `ROADMAP.md` no longer lists that work ([#30](https://github.com/NCodeGroup/Collections.Providers/issues/30), [ADR-0009](docs/decisions/project-template/0009-new-dependency-versions-wait-a-cooldown.md)).
- Updated from project-template v0.153.0 to v0.154.1: agent workflow commands, decision records, CI and comment lines wrapped at 120 columns; `README.md`'s `## Project` list links `CHANGELOG.md`; the template's update script ends with the command that brings the repository's GitHub settings up to the template version, which derives the required checks from the repository's answers, Landing section and workflows ([ADR-0068](docs/decisions/project-template/0068-a-repositorys-answers-are-its-manifest-and-the-baseline-needs-only-its-name.md)).
- Updated from project-template v0.154.1 to v0.154.5: agent workflow commands, the template's update, plan-state and merge-gate scripts, and `codeql.yml`'s comment on why its language detection skips scripts in folders whose names start with a dot.
- Updated from project-template v0.154.5 to v0.156.0: agent workflow commands; `/run-epic` takes an epic in this repository from open to closed, one pass at a time; merge recommendations open with `Autopilot: ready to merge at <head commit>.`; and `/plan-template-update` and `/ship-plan` judge every open follow-up issue against a template update, so its pull request closes each one the update completes.
- Updated from project-template v0.156.0 to v0.158.0: agent workflow commands, decision records and the template's release and update scripts; Stop the Line leaves Dependabot's update jobs out of the default branch's runs ([ADR-0069](docs/decisions/project-template/0069-a-dependabot-update-job-doesnt-stop-the-line.md)), `/plan-template-update` takes a project-owned hunk an open follow-up deferred once its wait has passed, and `/run-epic` runs an epic in another repository and holds a story until its blocker's release is published ([ADR-0070](docs/decisions/project-template/0070-a-story-blocked-by-a-release-starts-once-the-release-is-published.md)).
- Updated from project-template v0.158.0 to v0.162.0: agent workflow commands, decision records, the template's release, plan-state, merge-gate and update scripts, and workflows; `code-review-auto-merge.yml` turns auto-merge on for an NCode Review pin bump only where the default branch's rules require a status check, `tag-release.yml` reads whether the repository is public through the REST API, a Claude Code cloud session's clone runs `.githooks/pre-push`, and Stop the Line counts a push workflow that never ran on a merge commit within two hours as failed ([ADR-0080](docs/decisions/project-template/0080-a-push-workflow-that-doesnt-run-on-a-merge-commit-stops-the-line.md)).
- Updated from project-template v0.162.0 to v0.165.0: agent workflow commands, decision records ADR-0081 to ADR-0086, and the template's release, plan-state, merge-gate and update scripts; each plan now writes its changelog entries to a file of its own in `changelog.d/` ([ADR-0081](docs/decisions/project-template/0081-changelog-entries-are-a-file-per-plan-and-the-merge-settles-the-version.md)), `codeql.yml` skips its jobs in a merge queue ([ADR-0084](docs/decisions/project-template/0084-a-merge-queues-codeql-run-analyzes-nothing.md)), and Stop the Line also counts a push workflow with no run on a merge commit two hours after it landed ([ADR-0080](docs/decisions/project-template/0080-a-push-workflow-that-doesnt-run-on-a-merge-commit-stops-the-line.md)).
- Updated from project-template v0.165.0 to v0.166.0: agent workflow commands, decision record ADR-0087, the template's release and update scripts, and the comments on the visibility step in `scorecard.yml`, `dependency-review.yml` and `tag-release.yml`; under `release: none`, `.template/Publish-Release.ps1 -Fold` also writes the changelog entry files no release published into `CHANGELOG.md`'s `## [Unreleased]`, and `-Notes <version> -OutFile <file>` writes a release's notes for a release made by hand ([ADR-0087](docs/decisions/project-template/0087-notes-come-from-publish-release-and-release-none-folds-every-entry-file.md)).
- Updated from project-template v0.166.0 to v0.167.1: agent workflow commands and decision records ADR-0088 and ADR-0089; `/run-epic` asks once whether to run one pass or run on autopilot, which `mode:pass` or `mode:autopilot` answers up front ([ADR-0088](docs/decisions/project-template/0088-the-epic-runner-asks-once-whether-to-run-one-pass-or-run-on-autopilot.md)), and a pull request that a renumber or merge step merged the default branch into lands with a merge commit or a squash, never by rebasing ([ADR-0089](docs/decisions/project-template/0089-a-pull-request-holding-a-merge-of-the-default-branch-never-lands-by-rebasing.md)).
- **Breaking:** The library is NCode.LiveCollections, and its repository is `NCodeGroup/LiveCollections`. Change the package references `NCode.Collections.Providers` to `NCode.LiveCollections` and `NCode.Collections.Providers.Abstractions` to `NCode.LiveCollections.Abstractions`, the namespaces `NCode.Collections.Providers` to `NCode.LiveCollections`, `NCode.Collections.Providers.DataSources` to `NCode.LiveCollections.DataSources` and `NCode.Collections.Providers.PeriodicPolling` to `NCode.LiveCollections.PeriodicPolling`, and the registration call `AddCollectionProviders()` to `AddLiveCollections()`; type names are unchanged ([#55](https://github.com/NCodeGroup/LiveCollections/issues/55), [ADR-1005](docs/decisions/1005-the-library-is-named-ncode-livecollections.md)).
- The packages carry no package validation baseline until NCode.LiveCollections 2.0.0 is published, since the new package IDs have no earlier package ([#55](https://github.com/NCodeGroup/LiveCollections/issues/55), [ADR-1005](docs/decisions/1005-the-library-is-named-ncode-livecollections.md)).
- Each merged pull request whose description has a `Release:` line is tagged, released and published to nuget.org with no further step: `AGENTS.md`'s Landing section says `release: tag+release`, `tag-release.yml` also runs every hour to finish a release whose push event GitHub dropped, and `publish.yml` packs the tagged commit, pushes the packages through nuget.org trusted publishing, attaches them with signed build provenance and an SBOM to the release through `release-provenance.yml`, and starts `raise-baseline.yml`, which opens the pull request that raises the package validation baseline after each stable release ([#48](https://github.com/NCodeGroup/Collections.Providers/issues/48), [ADR-1000](docs/decisions/1000-each-release-is-tagged-and-published-as-its-pull-request-merges.md), [ADR-1001](docs/decisions/1001-packages-are-published-through-the-templates-publish-workflow-and-trusted-publishing.md)).
- **Breaking:** The packages target only `net10.0`, the LTS release of .NET that Microsoft supports; `net8.0`, past its end of support, is no longer a target. An application on .NET 8 moves to .NET 10 to take 2.0.0 ([#49](https://github.com/NCodeGroup/Collections.Providers/issues/49), [#31](https://github.com/NCodeGroup/Collections.Providers/issues/31), [ADR-1002](docs/decisions/1002-version-2-targets-only-supported-lts-and-renames-the-polling-delegates.md)).
- **Breaking:** The periodic polling delegates are `HandleExceptionCallback` and `RefreshCollectionCallback<TItem, TState>`, in `NCode.LiveCollections.PeriodicPolling`, with the same signatures and parameter names. Change `HandleExceptionAsyncDelegate` to `HandleExceptionCallback` and `RefreshCollectionAsyncDelegate<TItem, TState>` to `RefreshCollectionCallback<TItem, TState>` where your code names them ([#49](https://github.com/NCodeGroup/Collections.Providers/issues/49), [ADR-1002](docs/decisions/1002-version-2-targets-only-supported-lts-and-renames-the-polling-delegates.md)).
- Every 2.x assembly carries the assembly version `2.0.0.0`, so a 2.x minor or patch upgrade needs no binding redirect ([#49](https://github.com/NCodeGroup/Collections.Providers/issues/49), [ADR-1002](docs/decisions/1002-version-2-targets-only-supported-lts-and-renames-the-polling-delegates.md)).
- The source follows the template's .NET layout: the packages are built from `src/NCode.LiveCollections` and `src/NCode.LiveCollections.Abstractions`, and the tests are in `tests/NCode.LiveCollections.Tests` ([#49](https://github.com/NCodeGroup/Collections.Providers/issues/49)).
- The documentation site links the repository at <https://github.com/NCodeGroup/LiveCollections> ([#77](https://github.com/NCodeGroup/LiveCollections/issues/77)).
- `GOVERNANCE.md` and `docs/assurance-case.md` say a package publishes from a release tag whose commit the default branch or a protected release line holds, as `publish.yml` checks ([#69](https://github.com/NCodeGroup/LiveCollections/issues/69), [ADR-0074](docs/decisions/project-template/0074-images-publish-from-protected-release-lines-and-only-where-releases-publish-and-their-check-caches-layers.md)).
- `AGENTS.md` lists ADR-1002's departure from the template's ADR-0136 deprecate-then-remove rule for the renamed polling delegates ([#63](https://github.com/NCodeGroup/LiveCollections/issues/63), [ADR-1002](docs/decisions/1002-version-2-targets-only-supported-lts-and-renames-the-polling-delegates.md)).
- `./build/Assert-Markdown.ps1` fails, naming the root, when it finds no Markdown file or no snippet marker; its self-test covers CRLF readmes, and `./build/gate.ps1` runs `build/Test-Gate.ps1`, which proves the gate's stage order, arguments and exit codes ([#71](https://github.com/NCodeGroup/LiveCollections/issues/71)).
- ADR-1013 records that the documentation site is served at <https://livecollections.ncode.io/> and supersedes ADR-1003 ([#78](https://github.com/NCodeGroup/LiveCollections/issues/78), [ADR-1013](docs/decisions/1013-the-documentation-site-is-served-at-livecollections-ncode-io.md)).
- `README.md` points to `CHANGELOG.md` and the GitHub releases for each release's notes, in place of a hand-kept list that stopped at 1.0.0 ([#68](https://github.com/NCodeGroup/LiveCollections/issues/68)).

### Removed

- `.github/workflows/main.yml`: `ci.yml` builds, tests and packs every pull request and merge group, and `publish.yml` publishes the packages ([#48](https://github.com/NCodeGroup/Collections.Providers/issues/48), [ADR-1001](docs/decisions/1001-packages-are-published-through-the-templates-publish-workflow-and-trusted-publishing.md)).

### Fixed

- The packages carry their description and tags again: the `project.props` files that set them were imported by no project ([#25](https://github.com/NCodeGroup/Collections.Providers/issues/25)).
- The C# samples in `README.md` and each package's readme compile against the current API and run as tests: the periodic polling sample handles a `null` response and returns a completed `ValueTask` from its exception handler, and the data source sample disposes its `CancellationTokenSource` ([#50](https://github.com/NCodeGroup/Collections.Providers/issues/50), [ADR-1006](docs/decisions/1006-readme-samples-are-tests-copied-into-the-readmes.md)).
- The periodic polling documentation says what the code does: with no exception handler, or a handler that throws, the first refresh failure ends polling, and the timer ticks on a fixed period, so a refresh slower than the interval is followed at once by the next ([#52](https://github.com/NCodeGroup/Collections.Providers/issues/52), [ADR-1010](docs/decisions/1010-a-polling-refresh-reports-changed-or-unchanged-and-a-failure-goes-to-the-exception-handler.md)).

### Security

- `main.yml` pins every action it uses by full commit SHA ([#33](https://github.com/NCodeGroup/Collections.Providers/issues/33)).
- No secret holds a nuget.org API key: `publish.yml`'s `publish` job exchanges its OIDC token for a key that expires within the hour, in the `nuget` environment, which takes release tags only, and `SECURITY.md` says how to verify a package's build provenance and a release tag's gitsign signature ([#48](https://github.com/NCodeGroup/Collections.Providers/issues/48), [ADR-1001](docs/decisions/1001-packages-are-published-through-the-templates-publish-workflow-and-trusted-publishing.md)).

## [1.0.0] - 2026-01-19

Initial release.

[Unreleased]: https://github.com/NCodeGroup/LiveCollections/compare/v3.0.1...HEAD
[3.0.1]: https://github.com/NCodeGroup/LiveCollections/compare/v3.0.0...v3.0.1
[3.0.0]: https://github.com/NCodeGroup/LiveCollections/compare/v2.0.10...v3.0.0
[2.0.10]: https://github.com/NCodeGroup/LiveCollections/compare/v2.0.9...v2.0.10
[2.0.9]: https://github.com/NCodeGroup/LiveCollections/compare/v2.0.8...v2.0.9
[2.0.8]: https://github.com/NCodeGroup/LiveCollections/compare/v2.0.7...v2.0.8
[2.0.7]: https://github.com/NCodeGroup/LiveCollections/compare/v2.0.6...v2.0.7
[2.0.6]: https://github.com/NCodeGroup/LiveCollections/compare/v2.0.5...v2.0.6
[2.0.5]: https://github.com/NCodeGroup/LiveCollections/compare/v2.0.4...v2.0.5
[2.0.4]: https://github.com/NCodeGroup/LiveCollections/compare/v2.0.3...v2.0.4
[2.0.3]: https://github.com/NCodeGroup/LiveCollections/compare/v2.0.2...v2.0.3
[2.0.2]: https://github.com/NCodeGroup/LiveCollections/compare/v2.0.1...v2.0.2
[2.0.1]: https://github.com/NCodeGroup/LiveCollections/compare/v2.0.0...v2.0.1
[2.0.0]: https://github.com/NCodeGroup/LiveCollections/compare/v1.0.0...v2.0.0
[1.0.0]: https://github.com/NCodeGroup/LiveCollections/releases/tag/v1.0.0
