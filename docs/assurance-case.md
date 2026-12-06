# Assurance Case

This page states NCode.LiveCollections's security requirements, the threats it considers, and why
the design and the way it is built meet them. [architecture.md](architecture.md) describes the components;
[README.md](../README.md) is the user-facing summary.

## Security Requirements

- **R1.** The packages hold, combine and watch in-memory collections, and do nothing else: they have no file, network
  or process access, no serialization, no reflection or dynamic code loading, no `unsafe` code or native interop, and
  they hold no secret. What reaches outside the process, such as a polling refresh that calls an API, a database or a
  file, is a delegate the application passes in, and it runs with the application's own permissions.
- **R2.** Each stateful data source and provider, `BaseCollectionProvider`, `CompositeCollectionDataSource`,
  `ObservableCollectionDataSource` and `PeriodicPollingCollectionDataSource`, guards its state with a lock: concurrent
  reads of `Collection` and `GetChangeToken()` build each once, and a change replaces the change token, and the
  collection where the type builds one, under the lock before it signals the old token, so a reader gets the previous
  collection or the new one, never a half-built one, and every consumer holding the old token is signaled.
- **R3.** Disposing a data source or a provider releases what it holds, its change-token registrations and
  cancellation sources, and for polling its timer, then signals the change token it handed out once, so a consumer
  waiting on it learns the source is gone, and stops its change notifications. A second dispose does nothing. After
  disposal `Collection` throws `ObjectDisposedException` on every source, `StaticCollectionDataSource` included, and
  `GetChangeToken()` throws on every source except `StaticCollectionDataSource`, whose token never signals. A provider
  or a composite source disposes the sources it was given unless `owns` is `false`, for one source and for several
  alike, and a static or observable source disposes its items only when `disposeItems` is `true`; it never disposes
  the collection it was given.
- **R4.** Polling stops with its owner and never overlaps itself: the next refresh starts one interval after the last
  one finished, and `DisposeAsync` cancels the token the refresh delegate gets, waits for the polling loop to end and
  only then releases the timer, so no refresh runs and no change is signaled once it returns; `Dispose` cancels the
  token and releases the timer without waiting, so a refresh already running finishes on its own and signals nothing.
  A refresh that throws leaves the collection as it was and passes the exception to `handleExceptionAsync`; polling goes
  on when the handler returns. With `MaxBackoffDelay` set, each failed timer refresh in a row waits a randomized delay
  that doubles up to that cap and is never shorter than the interval, so a remote that is down sees at most one call per
  wait, and disposal ends the wait. No exception escapes to the thread pool.
- **R5.** A package can be traced to its source: CI builds the packages deterministically, and its `reproducible-build`
  job builds them twice and compares them
  ([ADR-0154](decisions/project-template/0154-a-library-build-takes-nothing-from-the-clock-and-ci-builds-it-twice.md));
  each package carries Source Link and a symbol package
  ([ADR-0130](decisions/project-template/0130-source-link-and-symbol-packages.md)). `publish.yml` packs only a release
  tag's commit that the default branch or a protected release line holds, a branch whose rulesets require a pull request
  and refuse force pushes and deletion
  ([ADR-0074](decisions/project-template/0074-images-publish-from-protected-release-lines-and-only-where-releases-publish-and-their-check-caches-layers.md)),
  refuses a package whose version isn't the tag's, and pushes to nuget.org through trusted publishing from the `nuget`
  environment, which takes `v*` tags only
  ([ADR-1001](decisions/1001-packages-are-published-through-the-templates-publish-workflow-and-trusted-publishing.md));
  each release carries signed build provenance and an SBOM
  ([ADR-0139](decisions/project-template/0139-releases-carry-build-provenance.md)). The `Protect release tags` ruleset
  refuses deleting or moving a `v*` tag, and nuget.org signs every package it accepts.
- **R6.** Dependencies come from nuget.org alone, since `nuget.config` clears every other source, each at the one exact
  version `Directory.Packages.props` pins
  ([ADR-0101](decisions/project-template/0101-central-package-management.md)), and a NuGet advisory of any severity
  against one fails CI's build (NU1901 to NU1904 are errors in CI). The packages' runtime dependencies are
  `Microsoft.Extensions.Primitives`, `Microsoft.Extensions.DependencyInjection.Abstractions` and `NCode.Disposables`.
- **R7.** CI runs with the least privilege it needs: every workflow's default token permissions are `contents: read`
  or none, every checkout keeps no credentials except `tag-release.yml`'s `release` job, which pushes the tag, and every
  action is pinned to a full commit SHA
  ([ADR-0008](decisions/project-template/0008-external-inputs-are-pinned-and-kept-current.md)). The jobs that build
  and test a pull request hold `contents: read` alone. A job holds a write permission only for what it writes:
  `publish.yml`'s `publish` job, in the `nuget` environment, holds `id-token: write` alone, to exchange its OIDC token
  for a short-lived nuget.org key, so no secret holds a nuget.org key; `release-provenance.yml` holds
  `attestations: write`, `contents: write` and `id-token: write` to attest the packages and attach them, the provenance
  and an SBOM to the release; `raise-baseline.yml` holds `contents: write` and `issues: write` to push the branch that
  raises the package validation baseline and open its issue; `code-review-auto-merge.yml`'s job holds
  `contents: write` and `pull-requests: write` to turn on auto-merge for a Dependabot pull request that only moves the
  NCode Review pin, and checks out and runs nothing from it; `codeql.yml` and `scorecard.yml` hold
  `security-events: write` to upload their findings, and Scorecard `id-token: write` to publish its score;
  `code-review.yml` holds `id-token: write` in the `code-review` environment; `template-update.yml` holds
  `issues: write`; and `tag-release.yml`'s `release` job holds `contents: write`, `actions: write` and
  `id-token: write` to push the signed tag, publish the release and start `publish.yml`.

Users must not rely on what these requirements don't say. The packages don't make the collections they are given
thread-safe: `ObservableCollectionDataSource` and `PeriodicPollingCollectionDataSource` hand out the collection they
hold, not a copy, and a composite source's collection enumerates its sources' collections when it is enumerated; only
`StaticCollectionDataSource` copies its items. The packages run the application's delegates as given: a refresh
delegate on a thread-pool thread, and a provider's collection factory under the provider's lock; they can't make a
delegate safe, and nothing limits how hard a refresh calls the external system beyond the interval the application
chooses. Without a `handleExceptionAsync`, the first refresh that throws ends polling, as the type's documentation
says, and the collection keeps its last value. A release publishes nothing to nuget.org until the maintainer has set
up the trusted publishing policy, the `nuget` environment and the `NUGET_USER` variable
that `publish.yml`'s header names
([ADR-1001](decisions/1001-packages-are-published-through-the-templates-publish-workflow-and-trusted-publishing.md)).

## Threat Model

The packages run inside the application that references them, with its permissions, and take no input from outside
that process: what crosses into them is the application's own data and delegates, which they trust as the application
does. The project's trust boundary is the release. Inside it are this repository's sources, build and workflows,
changed only through reviewed pull requests; what crosses it outward is the packages on nuget.org, and what crosses it
inward is the dependencies from nuget.org and the actions the workflows use, each pinned and moved by a reviewed pull
request. Out of scope: a compromised GitHub, nuget.org or maintainer account, a maintainer with write access acting
against the project, and a vulnerability in .NET, a dependency or a GitHub Action itself
([SECURITY.md](../SECURITY.md)).

| Threat | In scope | Countered by |
| --- | --- | --- |
| Untrusted input reaches a file, network, process, deserializer or reflection API through the packages | Yes | R1: the packages have no such code |
| A consumer reads a half-built collection, or misses a change, while another thread refreshes it | Yes | R2 |
| A disposed data source or provider keeps signaling, keeps a timer or a registration alive, or disposes what it doesn't own | Yes | R3 |
| A refresh keeps running, or signals a change, after its data source is disposed | Yes | R4 |
| A failing refresh crashes the process through an unobserved exception, or loses the last collection | Yes | R4 |
| A published package doesn't match its source, or a release tag is moved afterwards | Yes | R5 |
| A dependency with a known vulnerability, or from another package source, ships in a package | Yes | R6, and Dependabot's security updates |
| A pull request runs code with a token that can write, or an action changes under its tag | Yes | R7 |
| An unreviewed change reaches `main` | Yes | The `Protect main` ruleset, which has no bypass: a pull request with one approval of its last push, every thread resolved, the `build-and-test`, `reproducible-build`, `Markdown checks` and `Dependency review` checks passing, no new CodeQL alert, and no force push or deletion |
| A secret is committed | Yes | Secret scanning with push protection, which is on |
| The application passes a delegate or a collection that is itself unsafe | No | Out of scope: it runs with the application's permissions (R1) |
| A maintainer merges a harmful change | No | Out of scope: the review, the ruleset and CodeQL reduce the chance, and [GOVERNANCE.md](../GOVERNANCE.md) says who merges |

## Secure Design Principles Applied

- **Economy of mechanism:** two small packages with no I/O of their own (R1), three runtime dependencies (R6), and one
  pattern for state in every stateful type: a lock, and a `CancellationChangeToken` created on first read and replaced
  on each change, with the collection where the type builds one (R2).
- **Fail-safe defaults:** a disposed stateful data source or provider throws `ObjectDisposedException` instead of
  handing out stale data (R3); a static or observable source disposes none of the items in the collection it was given
  unless told to with `disposeItems`, and a provider or composite disposes the sources it was given, so a source made
  for it, such as a polling source, never outlives it (R3); without an error handler, the first failing refresh stops
  polling instead of calling a failing source again (R4). The build fails on any warning, a banned API, the
  null-forgiving operator outside tests or, in CI, a NuGet advisory (R6).
- **Complete mediation:** disposing a stateful type clears its collection and change token, so every later read of
  `Collection` and `GetChangeToken()` reaches its disposal check, and every change goes through that type's one change
  handler under its lock (R2, R3).
- **Least privilege:** the packages need no permission beyond the application's own (R1); each workflow job holds only
  the permissions it uses, and no job holds a stored nuget.org key: `publish.yml`'s `publish` job exchanges its OIDC
  token for a short-lived one (R7); the `nuget` environment takes `v*` tags alone, and the `code-review` environment,
  which holds the approver's key, deploys from the default branch alone.
- **Open design:** the sources, the build, the workflows, the tests and the decision records are public, every package
  is source-linked and rebuilds to the same bytes (R5), and nothing depends on a secret staying hidden.

## Common Weaknesses Countered

- CWE-362 and CWE-667, race condition and improper locking: R2.
- CWE-672, operation on a resource after expiration or release: R3's `ObjectDisposedException`.
- CWE-404 and CWE-772, improper resource shutdown and missing release of a resource after its lifetime: R3 and R4.
- CWE-248, uncaught exception: R4; no refresh or handler exception escapes the polling loop.
- CWE-22, CWE-78 and CWE-502, path traversal, OS command injection and deserialization of untrusted data: R1; the
  packages have no file, process or deserialization code.
- CWE-1357 and CWE-1395, reliance on insufficiently trustworthy components and dependency on a vulnerable third-party
  component: R6.
- CWE-494 and CWE-829, download of code without an integrity check and inclusion of functionality from an untrusted
  control sphere: R5, R6, and R7's actions pinned by full commit SHA.
- CWE-250, execution with unnecessary privileges: R7.
- CWE-798, use of hard-coded credentials: secret scanning with push protection, and no secret in the code (R1).

## Evidence

- **As of:** the repository settings, rulesets, secrets and alerts this page names were read from GitHub's API on
  2026-11-29; check them again when this page is reviewed.
- **Gate:** `./build/dod.ps1` builds in Release with warnings as errors
  ([ADR-0100](decisions/project-template/0100-warnings-are-errors-in-every-project.md)), runs the analyzers and the
  banned-API list in `build/BannedSymbols.txt`
  ([ADR-0102](decisions/project-template/0102-disallowed-apis-are-banned-at-build-time.md)), runs the tests and packs;
  CI runs it on every pull request (`.github/workflows/ci.yml`), with its `reproducible-build` job (R5).
- **Requirements under test:** `NCode.LiveCollections.Tests` checks R2 with
  `Collection_IsThreadSafe_ForConcurrentAccess` and `GetChangeToken_IsThreadSafe_ForConcurrentAccess` for each data
  source and the provider; R3 with the `*_ThrowsObjectDisposedException_WhenDisposed`, `Dispose_IsIdempotent`,
  `DisposeAsync_IsIdempotent` and `DisposeAsync_DisposesChangeTokenRegistrations` tests and those that dispose owned and
  unowned sources, by default and with `owns`, and items with and without `disposeItems`; and R4 with
  `DisposeAsync_StopsPeriodicPolling`, `DisposeAsync_CancelsRefreshDelegate`,
  `ChangeNotification_DoesNotFire_WhenDisposedDuringRefresh`, `RefreshException_IsPassedToExceptionHandler`,
  `RefreshException_ContinuesPolling_WhenHandlerDoesNotRethrow`,
  `RefreshException_PreservesCollection_WhenExceptionOccurs`,
  `TimerRefresh_WhenFailuresRepeatWithMaxBackoffDelay_GrowsTheDelayToTheCap` and
  `Dispose_WhenTheTimerIsInBackoff_EndsThePollingLoop`.
  Coverage isn't gated: `.copier-answers.yml` answers `coverage_gate: false`, so `./build/dod.ps1` measures none.
- **Static analysis:** `.github/workflows/codeql.yml` runs CodeQL's `security-extended` queries on the workflows and
  the C# code on every pull request, and the repository ruleset blocks a pull request that adds a CodeQL alert at
  warning level or above, or a security alert of any severity
  ([ADR-0005](decisions/project-template/0005-the-default-branch-accepts-changes-only-through-pull-requests.md),
  [ADR-0030](decisions/project-template/0030-the-code-scanning-rule-is-added-only-where-codeql-analyzes-a-language.md),
  [ADR-0044](decisions/project-template/0044-a-fork-pull-request-merges-without-a-bypass.md)). OpenSSF Scorecard runs
  on every push to `main` and once a week (`.github/workflows/scorecard.yml`), and uploads its findings to code
  scanning.
- **Review:** every change reaches the default branch through a pull request with every conversation resolved and the
  `build-and-test`, `reproducible-build`, `Markdown checks` and `Dependency review` checks passing, and the ruleset,
  which nobody can bypass, refuses force pushes and deletion
  ([ADR-0005](decisions/project-template/0005-the-default-branch-accepts-changes-only-through-pull-requests.md),
  [ADR-0014](decisions/project-template/0014-every-pull-request-discussion-is-remediated-and-replied-to-before-it-merges.md)).
  NCode Review reviews each pull request, and its approver's approval of the last push meets the ruleset's one required
  approval ([ADR-0036](decisions/project-template/0036-a-required-approval-is-met-by-ncode-reviews-approver-app.md)).
- **Secrets:** secret scanning and its push protection are on.
- **Dependencies:** pinned, and moved by reviewed updates
  ([ADR-0008](decisions/project-template/0008-external-inputs-are-pinned-and-kept-current.md)) that wait three days for
  a new version ([ADR-0009](decisions/project-template/0009-new-dependency-versions-wait-a-cooldown.md)). Dependabot
  proposes the updates, and its security updates are on. Central package management keeps one version of each package
  ([ADR-0101](decisions/project-template/0101-central-package-management.md)). No `packages.lock.json` is committed,
  so the packages are pinned by exact version, not by hash.
- **Release integrity:** packages are deterministic and source-linked
  ([ADR-0130](decisions/project-template/0130-source-link-and-symbol-packages.md)). `publish.yml` builds them from a
  tagged commit the default branch or a protected release line holds
  ([ADR-0074](decisions/project-template/0074-images-publish-from-protected-release-lines-and-only-where-releases-publish-and-their-check-caches-layers.md))
  and pushes them through nuget.org trusted publishing with no stored key, from the `nuget` environment, which takes
  release tags only
  ([ADR-0135](decisions/project-template/0135-packages-are-published-from-a-github-release-through-trusted-publishing.md),
  [ADR-0137](decisions/project-template/0137-the-release-workflow-starts-package-publishing.md),
  [ADR-1001](decisions/1001-packages-are-published-through-the-templates-publish-workflow-and-trusted-publishing.md)),
  and each release carries signed provenance and an SBOM
  ([ADR-0139](decisions/project-template/0139-releases-carry-build-provenance.md),
  [ADR-0151](decisions/project-template/0151-release-follow-ups-are-jobs-publish-calls.md)).
  [SECURITY.md](../SECURITY.md#verify-a-package) says how to verify a package, and
  [SECURITY.md](../SECURITY.md#verify-a-release) how to verify a release tag.
- **Response:** [SECURITY.md](../SECURITY.md) defines private reporting, which is on, coordinated disclosure and
  credit.

## Security Reviews

[//]: # "Maintainers: record each security review, newest first: its date, who did it, what it covered (the security
requirements and the trust boundary above) and what it found. The OpenSSF Best Practices gold level asks for one in
the last five years."

None recorded yet: no one has reviewed the security requirements and the trust boundary above as a whole. NCode
Review, CodeQL and Scorecard, under Evidence, check each change and the repository's settings, not the design.
