# 1041. The API map is a JSON file whose entries cover each public API line once

- **Status:** Accepted (amended by 1042)
- **Date:** 2026-12-06
- **Deciders:** @polewskm (maintainer)
- **Amends:** 1012

## Context

[ADR-1012](1012-the-documentation-sites-samples-are-tests-and-its-api-map-is-checked-against-the-public-api.md) makes
the API map hand-written nested lists in `docs/site/reference/api-map.mdx`, checked by name: each public API line is
reduced to a type and a member, without parameters, so the map names every member but shows no signature, and an
overload can change without the map noticing. It rejects a table because a wide table fails the toolchain's layout
check.

[#193](https://github.com/NCodeGroup/LiveCollections/issues/193) aligns the site with the other NCode library sites,
whose API maps show each member's signature, what it does and the page that explains it. NCode.PropertyBag and
NCode.Disposables keep their maps as data, `docs/site/_components/data/api-map.json`, drawn by `ApiMap.astro` as a
table whose rows are cards, which the toolchain's contract names as the layout to copy for data with many fields, and
check it line by line against `PublicAPI.Shipped.txt`. Those sites set `samples` to `tests/**/*.cs`, the toolchain's
default.

## Decision

The API map is `docs/site/_components/data/api-map.json`, drawn by `docs/site/_components/ApiMap.astro` on
`/reference/api-map/`, one `<ApiMap group="…" />` per group, and `build/Assert-ApiMap.ps1` checks that its entries
cover every public API line exactly once.

- The file holds `groups`, each an `id` and a `title`, and `entries`, each with:
  - `id`, unique, the row's anchor;
  - `group`, the `id` of one of the groups;
  - `type` and `member`, the member's name or `null` for the type itself;
  - `signatures`, the C# declarations, one per overload, without namespaces;
  - `summary`, what it does, in a sentence that may hold `code` and `[links](/x/)`;
  - `page`, the site page that explains it;
  - `api`, the exact lines of the PublicAPI files the entry covers.
- The public API is ADR-1012's: each `src/*/PublicAPI.Shipped.txt` plus its `PublicAPI.Unshipped.txt`, minus each line
  the Unshipped file marks with `*REMOVED*`, leaving out empty lines and lines that start with `#`.
- `build/Assert-ApiMap.ps1` fails on a public API line no entry lists, a listed line that is not in the public API, a
  line two entries list, an entry whose `group` is not a group, an `id` two entries share, a missing map, PublicAPI
  files that hold no line, and an entry without one of its fields or with an empty one. `build/Test-AssertApiMap.ps1`
  proves each on a fixture, and `build/gate.ps1` runs both.
- The table is drawn as one card per row, its head hidden from sight and read by a screen reader, so it fits the
  content column at every width and passes the layout check.
- `samples` in `docs/site/site.config.json` is `tests/**/*.cs`. The site's samples still live in
  `tests/NCode.LiveCollections.Site.Tests`, which compiles against the public API alone, and `SitePagesTests` still
  fails a page that names a key no region there defines.
- The picker on `/start/which-data-source/` and the matrix on `/reference/behavior/` are drawn from one data file,
  `docs/site/_components/data/data-sources.json`, so the two cannot disagree.

## Options considered

- Keep the nested lists, checked by name. Rejected: they show no signature and miss a changed overload.
- A Markdown table. Rejected: it fails the layout check, as ADR-1012 says.
- A JSON file drawn as cards and checked line by line, as the sibling sites do (chosen).

## Consequences

- A public API change fails the gate until an entry lists its exact line, so a changed overload changes the map.
- The map's signatures are written by hand from the PublicAPI lines, and the check compares the `api` lines, not the
  signatures: a review reads a changed signature beside its line.
- The site reads like its siblings, and their components can be copied without changes.

## References

- [#193](https://github.com/NCodeGroup/LiveCollections/issues/193)
- `docs/site/_components/data/api-map.json`, `docs/site/_components/ApiMap.astro`, `build/Assert-ApiMap.ps1`,
  `build/Test-AssertApiMap.ps1`, `docs/site/site.config.json`
- [ADR-1012](1012-the-documentation-sites-samples-are-tests-and-its-api-map-is-checked-against-the-public-api.md): The
  documentation site's samples are tests, and its API map is checked against the public API
- [CONTRACT.md at v0.19.0](https://github.com/NCodeGroup/docs/blob/v0.19.0/CONTRACT.md)
