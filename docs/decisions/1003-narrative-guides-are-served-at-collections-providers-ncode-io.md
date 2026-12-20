# 1003. Narrative guides are served at collections-providers.ncode.io

- **Status:** Superseded by 1013
- **Date:** 2026-12-04
- **Deciders:** @polewskm (maintainer)

## Context

The library's only documentation is `README.md` and the package readmes. NCode.Disposables (its ADR-1009, ADR-1012 and
ADR-1013, in [NCodeGroup/Disposables](https://github.com/NCodeGroup/Disposables)) and NCode.Buffers
(<https://buffers.ncode.io/>) serve narrative guides built by the shared toolchain in
<https://github.com/NCodeGroup/docs>.

## Decision

The library has a site of narrative guides, built by that toolchain from `docs/site/`. `.github/workflows/docs.yml`
builds it on each pull request and deploys it to GitHub Pages from the default branch, at
`https://collections-providers.ncode.io/`.

- The host rule: the package ID without `NCode.`, lowercased, each `.` written `-`, one DNS label under `ncode.io`.
- `site.url` in `docs/site/site.config.json` is `https://collections-providers.ncode.io`, which makes the site each
  package's project page
  ([ADR-0152](project-template/0152-a-packages-project-page-is-its-documentation-site.md)).

## Options considered

- `collections.ncode.io`. Rejected: it claims a name broader than the package, and any later `NCode.Collections.*`
  library could want it.
- `providers.collections.ncode.io`. Rejected: two labels for one library.
- `README.md` only. Rejected: it leaves no room for guides and pitfalls.
- `collections-providers.ncode.io` (chosen).

## Consequences

- A maintainer adds the DNS record `collections-providers.ncode.io CNAME ncodegroup.github.io` and sets the custom
  domain, with HTTPS enforced, in the repository's Pages settings.
- `README.md` links the site by its absolute URL.
- [#51](https://github.com/NCodeGroup/Collections.Providers/issues/51) builds the site.

## References

- [#47](https://github.com/NCodeGroup/Collections.Providers/issues/47),
  [#51](https://github.com/NCodeGroup/Collections.Providers/issues/51)
- [ADR-0152](project-template/0152-a-packages-project-page-is-its-documentation-site.md): A package's project page is
  its documentation site, else its repository
