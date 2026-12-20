# 1013. The documentation site is served at livecollections.ncode.io

- **Status:** Accepted
- **Date:** 2026-12-04
- **Deciders:** @polewskm (maintainer)
- **Supersedes:** 1003
- **Amends:** 1012

## Context

[ADR-1003](1003-narrative-guides-are-served-at-collections-providers-ncode-io.md) serves the narrative guides at
`collections-providers.ncode.io`, from the package ID `NCode.Collections.Providers`, by a host rule.
[ADR-1005](1005-the-library-is-named-ncode-livecollections.md) names the packages `NCode.LiveCollections` and the
repository `NCodeGroup/LiveCollections`, and its decision 8 gives the site's address as
`https://livecollections.ncode.io/`. A record whose title and decision name an address the site doesn't use misleads
its reader.

## Decision

The site, built by the NCodeGroup/docs toolchain from `docs/site/`, is served from GitHub Pages at
`https://livecollections.ncode.io/`. `.github/workflows/docs.yml` builds it on each pull request and deploys it from the
default branch.

- The host rule: the package ID without `NCode.`, lowercased, each `.` written `-`, one DNS label under `ncode.io`,
  applied to `NCode.LiveCollections`.
- `site.url` in `docs/site/site.config.json` is `https://livecollections.ncode.io`, which makes the site each package's
  project page
  ([ADR-0152](project-template/0152-a-packages-project-page-is-its-documentation-site.md)).
- `repository.url` in `docs/site/site.config.json` is `https://github.com/NCodeGroup/LiveCollections`, the repository's
  name under [ADR-1005](1005-the-library-is-named-ncode-livecollections.md). This amends
  [ADR-1012](1012-the-documentation-sites-samples-are-tests-and-its-api-map-is-checked-against-the-public-api.md),
  whose decision gives the repository as `NCodeGroup/Collections.Providers`.

## Options considered

- `collections-providers.ncode.io`. Rejected: the host rule gives it from no package ID this repository ships.
- Keep ADR-1003 as amended by ADR-1005. Rejected: its title and decision name another address, and the decisions README
  makes a changed decision a new record.
- `livecollections.ncode.io` (chosen).

## Consequences

- The DNS record `livecollections.ncode.io CNAME ncodegroup.github.io` and the Pages custom domain, with HTTPS
  enforced, are a maintainer's one-time setup.
- `README.md` links the site by its absolute URL.
- Records and workflows cite this record for the site's address, such as `.github/workflows/docs.yml` and
  [ADR-1012](1012-the-documentation-sites-samples-are-tests-and-its-api-map-is-checked-against-the-public-api.md),
  whose site checks run on the pages served there.

## References

- [#78](https://github.com/NCodeGroup/LiveCollections/issues/78)
- [ADR-1003](1003-narrative-guides-are-served-at-collections-providers-ncode-io.md): Narrative guides are served at
  collections-providers.ncode.io
- [ADR-1005](1005-the-library-is-named-ncode-livecollections.md): The library is named NCode.LiveCollections
- [ADR-1012](1012-the-documentation-sites-samples-are-tests-and-its-api-map-is-checked-against-the-public-api.md): The
  documentation site's samples are tests, and its API map is checked against the public API
- [ADR-0152](project-template/0152-a-packages-project-page-is-its-documentation-site.md): A package's project page is
  its documentation site, else its repository
