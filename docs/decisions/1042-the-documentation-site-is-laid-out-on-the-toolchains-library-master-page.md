# 1042. The documentation site is laid out on the toolchain's library master page

- **Status:** Accepted
- **Date:** 2026-12-07
- **Deciders:** @polewskm (maintainer)
- **Amends:** 1041

## Context

The site at `https://livecollections.ncode.io/` is built from `docs/site/` by the NCodeGroup/docs toolchain, which
`.github/workflows/docs.yml` pins by commit. From release v0.23.0 the toolchain lays every NCode library site out on
one master page: it draws the site bar, the navigation, the landing page's hero, the package's badges, "Find your
situation" and the API map, and its build stops on a site that replaces one of these parts
([ADR-1024](https://github.com/NCodeGroup/docs/blob/v0.23.0/docs/decisions/1024-a-site-is-laid-out-on-one-of-two-master-pages.md),
[ADR-1025](https://github.com/NCodeGroup/docs/blob/v0.23.0/docs/decisions/1025-the-landing-page-is-the-toolchains-and-a-site-supplies-its-words.md),
[ADR-1026](https://github.com/NCodeGroup/docs/blob/v0.23.0/docs/decisions/1026-a-sites-navigation-has-one-shape-and-a-site-cannot-replace-a-part-the-toolchain-ships.md)).
This site draws its own landing hero, badge row and "Find your situation" list, and
[ADR-1041](1041-the-api-map-is-a-json-file-whose-entries-cover-each-public-api-line-once.md) draws the API map with a
copy of the component in `docs/site/_components/ApiMap.astro`.

## Decision

The site is laid out on the toolchain's library master page, and holds only its pages, its samples, its settings and
the drawings only it has.

- `.github/workflows/docs.yml` pins the toolchain at v0.23.0, by the commit its tag points to, and `build/site.mjs` is
  the toolchain's `fixture/build/site.mjs`, byte for byte.
- `docs/site/site.config.json` names the package, `NCode.LiveCollections`, with its OpenSSF Best Practices project,
  for the landing page's install command and badges, and keeps every top-level sidebar group open, in the order Start,
  Guides, Concepts, Reference.
- `docs/site/index.mdx` supplies the hero's words in its frontmatter, a headline, one paragraph and two keys, and the
  sections the toolchain's contract lists, in its order: "Start here", "At a glance", "What it does, and what it does
  not", "Find your situation", with `<Situations>`, and "In the package", with `<Badges />`.
- Pages import `ApiMap`, `Badges`, `Pitfalls` and `Situations`, and the site's own components import `inline` and
  `sitePath`, from `@ncodegroup/docs/components`. The API map stays the data in `docs/site/_components/data/api-map.json`,
  drawn by the toolchain's `ApiMap`, and `build/Assert-ApiMap.ps1` still checks it against the public API.
- `docs/site/_components/` holds only the site's own drawings, `BehaviorMatrix.astro`, `DataSourceCard.astro` and
  `WhichDataSource.astro`, and their data, `data/data-sources.json` and `data/api-map.json`.

## Options considered

- Keep the site's own landing parts and stay on an earlier toolchain release. Rejected: the site would miss every later
  toolchain fix and read unlike its sibling sites.
- Take the release and keep the parts under other names. Rejected: the toolchain's contract keeps these parts its own,
  so each site shows the same hero, badges and navigation.
- Take the release and its master page (chosen).

## Consequences

- A change to the hero, the badges, the navigation's look or the API map's cards is made once, in the toolchain, and
  reaches this site when its pin moves.
- The landing page's words stay here, and its build fails when they break the contract's shape, such as a second
  paragraph in the tagline or a section the contract does not list.
- A toolchain release that changes the launcher is taken by copying its `fixture/build/site.mjs` again.

## References

- [#196](https://github.com/NCodeGroup/LiveCollections/issues/196)
- `.github/workflows/docs.yml`, `docs/site/site.config.json`, `docs/site/index.mdx`, `docs/site/reference/api-map.mdx`,
  `build/site.mjs`
- [ADR-1041](1041-the-api-map-is-a-json-file-whose-entries-cover-each-public-api-line-once.md): The API map is a JSON
  file whose entries cover each public API line once
- [CONTRACT.md at v0.23.0](https://github.com/NCodeGroup/docs/blob/v0.23.0/CONTRACT.md)
