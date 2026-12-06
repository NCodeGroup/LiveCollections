# 1012. The documentation site's samples are tests, and its API map is checked against the public API

- **Status:** Accepted (amended by 1013, 1041)
- **Date:** 2026-12-04
- **Deciders:** @polewskm (maintainer)

## Context

[#51](https://github.com/NCodeGroup/Collections.Providers/issues/51) asks for the narrative guides that
[ADR-1013](1013-the-documentation-site-is-served-at-livecollections-ncode-io.md) places at
`https://livecollections.ncode.io`. A guide's code is code a reader copies, and its map of the public API is only worth
reading while it is complete.

## Decision

- The site is built from `docs/site/` by NCodeGroup/docs, pinned at v0.18.1 in `.github/workflows/docs.yml`, which
  builds it on each pull request and deploys it from `main`.
- Every C# sample on the site is a region of a passing test in `tests/NCode.LiveCollections.Site.Tests`, which
  `site.config.json`'s `samples` names. The project references `src/NCode.LiveCollections` only and has no
  `InternalsVisibleTo` access, so it compiles against the public API alone.
- `SitePagesTests` checks, offline, that every `snippet=` key on a page names a region, that every region appears on a
  page, that every guide has `## Pitfalls`, and that every internal link names an existing page.
- Every guide has a `## Pitfalls` section, which `requiredHeadings` in `site.config.json` makes the toolchain enforce.
- The API map, `docs/site/reference/api-map.mdx`, is hand-written nested lists. `build/Assert-ApiMap.ps1` checks it
  against `PublicAPI.Shipped.txt` plus `PublicAPI.Unshipped.txt`, minus each `*REMOVED*` line, and fails on an entry
  missing from either side. `build/Test-AssertApiMap.ps1` proves that check on a fixture. `build/gate.ps1` runs both
  before `build/dod.ps1`, so CI and the Landing section's `gate` run them.
- The scripts are PowerShell 7: the project answers `uses_node: false`, so
  [ADR-0021](project-template/0021-tooling-is-written-in-nodejs-then-go-then-powershell.md)'s Node.js choice is not
  open to it, and the checks sit in the gate beside those of
  [ADR-1006](1006-readme-samples-are-tests-copied-into-the-readmes.md).
- `repository.url` in `site.config.json` is `https://github.com/NCodeGroup/Collections.Providers`, the repository's
  current name, which GitHub redirects after the rename [ADR-1005](1005-the-library-is-named-ncode-livecollections.md)
  plans. `site.url` is also each package's project URL
  ([ADR-0152](project-template/0152-a-packages-project-page-is-its-documentation-site.md)).

## Options considered

- Samples in `ReadmeSamplesTests`. Rejected: it mixes the readme's keys with the site's and gives no public-only
  compile.
- A generated API reference. Rejected: the toolchain builds none.
- A table-based API map. Rejected: a table can fail the toolchain's layout check, and lists always fit the column.
- Checking the map against `PublicAPI.Shipped.txt` alone. Rejected: it still lists the names 2.0.0 removes.
- A separate samples project, a hand-written map and a gate check (chosen).

## Consequences

- A public API change fails the gate until the map lists it.
- A sample changes in its test, and the page that shows it needs no edit.
- After the repository rename, `repository.url` moves to the new name.
- The toolchain's pin moves with Dependabot's `github-actions` entry.

## References

- [#51](https://github.com/NCodeGroup/Collections.Providers/issues/51)
- `.github/workflows/docs.yml`, `docs/site/site.config.json`, `build/gate.ps1`, `build/Assert-ApiMap.ps1`,
  `build/Test-AssertApiMap.ps1`, `tests/NCode.LiveCollections.Site.Tests/SitePagesTests.cs`
- [ADR-1013](1013-the-documentation-site-is-served-at-livecollections-ncode-io.md),
  [ADR-1005](1005-the-library-is-named-ncode-livecollections.md),
  [ADR-1006](1006-readme-samples-are-tests-copied-into-the-readmes.md)
- [ADR-0021](project-template/0021-tooling-is-written-in-nodejs-then-go-then-powershell.md),
  [ADR-0152](project-template/0152-a-packages-project-page-is-its-documentation-site.md)
- [CONTRACT.md at v0.18.1](https://github.com/NCodeGroup/docs/blob/v0.18.1/CONTRACT.md)
