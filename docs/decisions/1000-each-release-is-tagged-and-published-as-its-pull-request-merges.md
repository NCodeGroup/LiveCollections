# 1000. Each release is tagged and published as its pull request merges

- **Status:** Accepted
- **Date:** 2026-12-04
- **Deciders:** @polewskm (maintainer)

## Context

The packages `NCode.Collections.Providers` and `NCode.Collections.Providers.Abstractions` ship on the 1.x line. Under
`release: none` a merge releases nothing: a maintainer tags, writes the notes and publishes each release by hand.
NCode.Disposables and NCode.Buffers release through `release: tag+release`, the template's line for a NuGet library
([ADR-0016](project-template/0016-releases-are-tagged-and-published-when-their-pull-request-merges.md),
[ADR-0137](project-template/0137-the-release-workflow-starts-package-publishing.md)).

## Decision

`AGENTS.md`'s Landing section says `release: tag+release`.

- A merged pull request whose description has a `Release: <version>` line is tagged and released by
  `.github/workflows/tag-release.yml`, with the entries its merge added in `changelog.d/` as the notes. That workflow
  starts package publishing
  ([ADR-1001](1001-packages-are-published-through-the-templates-publish-workflow-and-trusted-publishing.md)).
- A pull request without the line, one that changes only records, CI, tests or repository docs, releases nothing
  ([ADR-0032](project-template/0032-a-plan-is-released-only-when-it-changes-what-a-release-ships.md)).
- The pull request that releases sets `version.json`'s `version` to its version
  ([ADR-0138](project-template/0138-package-versions-come-from-version-json-through-nerdbank-gitversioning.md)).

## Options considered

- `release: none`. Rejected: it leaves a manual step per release, notes written by hand, and a line unlike the sister
  libraries'.
- `release: tag`. Rejected: a tag with no GitHub release starts no publishing and carries no notes.
- `release: tag+release` (chosen). A merge with a `Release:` line is the whole release.

## Consequences

- A merge with a `Release:` line publishes with no further action, and a failed publication stops the line
  ([ADR-0067](project-template/0067-a-failed-run-on-a-merge-commit-stops-the-line.md)).
- [#48](https://github.com/NCodeGroup/Collections.Providers/issues/48) changes the Landing section and the
  `## Conventions` bullet on `version.json`.
- The first release on this line is 2.0.0 ([#49](https://github.com/NCodeGroup/Collections.Providers/issues/49)).

## References

- [#47](https://github.com/NCodeGroup/Collections.Providers/issues/47),
  [#48](https://github.com/NCodeGroup/Collections.Providers/issues/48),
  [#24](https://github.com/NCodeGroup/Collections.Providers/issues/24)
- [ADR-0016](project-template/0016-releases-are-tagged-and-published-when-their-pull-request-merges.md),
  [ADR-0032](project-template/0032-a-plan-is-released-only-when-it-changes-what-a-release-ships.md),
  [ADR-0067](project-template/0067-a-failed-run-on-a-merge-commit-stops-the-line.md),
  [ADR-0137](project-template/0137-the-release-workflow-starts-package-publishing.md),
  [ADR-0138](project-template/0138-package-versions-come-from-version-json-through-nerdbank-gitversioning.md)
- [ADR-1001](1001-packages-are-published-through-the-templates-publish-workflow-and-trusted-publishing.md): Packages are
  published through the template's publish workflow and trusted publishing
