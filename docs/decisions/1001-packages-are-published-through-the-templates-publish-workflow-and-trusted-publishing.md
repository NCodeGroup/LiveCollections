# 1001. Packages are published through the template's publish workflow and trusted publishing

- **Status:** Accepted (amended by 1005)
- **Date:** 2026-12-04
- **Deciders:** @polewskm (maintainer)

## Context

`.github/workflows/main.yml` builds and tests on each push and pull request, which overlaps `ci.yml`. On a published
release it pushes the packages with the long-lived `NUGET_APIKEY` secret, from the job that also builds them.
[#24](https://github.com/NCodeGroup/Collections.Providers/issues/24) lists what hardening it needs: the tag and the key
passed through `env:`, `--skip-duplicate` and the test reporter.

## Decision

The packages reach nuget.org only through the template's `.github/workflows/publish.yml`, as
[ADR-0135](project-template/0135-packages-are-published-from-a-github-release-through-trusted-publishing.md) describes:
a `pack` job without credentials, and a `publish` job in the `nuget` environment that exchanges the job's OIDC token for
a short-lived key. The release [ADR-1000](1000-each-release-is-tagged-and-published-as-its-pull-request-merges.md)
makes starts it
([ADR-0137](project-template/0137-the-release-workflow-starts-package-publishing.md)).

- `main.yml` is deleted whole, its CI covered by `ci.yml`, and the `NUGET_APIKEY` secret is removed.
- A workflow raises the package validation baseline after each release
  ([ADR-0150](project-template/0150-a-workflow-raises-the-package-validation-baseline-after-each-release.md)).

The maintainer sets up, once:

- a nuget.org trusted publishing policy for `NCodeGroup/Collections.Providers` and `publish.yml`, owned by the account
  that owns both package IDs;
- the `nuget` environment, with deployment tags `v*` only and no required reviewers;
- the repository variable `NUGET_USER`;
- the deletion of `NUGET_APIKEY`.

## Options considered

- `main.yml` hardened as #24 lists. Rejected: the key still lives for months and the build runs beside it.
- The template's `publish.yml` (chosen).

## Consequences

- No secret holds a nuget.org key.
- [#48](https://github.com/NCodeGroup/Collections.Providers/issues/48) builds it, and also changes `SECURITY.md`'s
  publishing paragraph, `GOVERNANCE.md`'s continuity line and `AGENTS.md`'s `## Conventions` bullet, which name
  `main.yml`.

## References

- [#24](https://github.com/NCodeGroup/Collections.Providers/issues/24),
  [#47](https://github.com/NCodeGroup/Collections.Providers/issues/47),
  [#48](https://github.com/NCodeGroup/Collections.Providers/issues/48)
- [ADR-0135](project-template/0135-packages-are-published-from-a-github-release-through-trusted-publishing.md),
  [ADR-0137](project-template/0137-the-release-workflow-starts-package-publishing.md),
  [ADR-0147](project-template/0147-packages-are-validated-against-the-last-published-package.md),
  [ADR-0150](project-template/0150-a-workflow-raises-the-package-validation-baseline-after-each-release.md)
- [ADR-1000](1000-each-release-is-tagged-and-published-as-its-pull-request-merges.md): Each release is tagged and
  published as its pull request merges
