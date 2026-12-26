### Changed

- The documentation site at <https://livecollections.ncode.io/> has a generated API reference at `/reference/api/`, read from the XML documentation of both packages, in place of the API map. Each public type's documentation comment ends with a `<seealso href>` to the guide that explains it, and the terms moved to `/reference/behavior/#terms`.

### Removed

- The site's API map, `docs/site/_components/data/api-map.json` and `/reference/api-map/`, and the gate's `build/Assert-ApiMap.ps1` and `build/Test-AssertApiMap.ps1` stages, which the generated reference replaces ([ADR-1044 of the toolchain](https://github.com/NCodeGroup/docs/blob/main/docs/decisions/1044-a-site-shows-its-api-reference-or-its-api-map-never-both-and-site-new-writes-the-reference-into-a-librarys-site.md)).
