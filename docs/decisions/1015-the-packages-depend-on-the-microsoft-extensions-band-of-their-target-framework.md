# 1015. The packages depend on the Microsoft.Extensions band of their target framework

- **Status:** Accepted
- **Date:** 2026-12-05
- **Deciders:** @polewskm (maintainer)

## Context

The packages' runtime dependencies on `Microsoft.Extensions.DependencyInjection.Abstractions` and
`Microsoft.Extensions.Primitives` set a floor that every consuming project resolves to at least. A floor in a band
above the packages' target framework raises an app on that framework's shared framework to assemblies its runtime
doesn't ship, which run app-local beside the runtime's own, a combination neither release tests, and a consumer that
pins the target framework's band fails to restore with NU1109. The 2.0.0 packages depend on the 11.0.0 packages, a band
above their target framework, as [#122](https://github.com/NCodeGroup/LiveCollections/issues/122) reports.
Dependabot's grouped `nuget` update ([.github/dependabot.yml](../../.github/dependabot.yml)) proposes a new major of
these packages along with every other update, and [Directory.Packages.props](../../Directory.Packages.props) pins the
versions every project builds and packs with.

## Decision

Every `Microsoft.Extensions.*` package in [Directory.Packages.props](../../Directory.Packages.props) is on the major
version of the packages' target framework, at the newest release of that band past the cooldown of the template's
[ADR-0009](project-template/0009-new-dependency-versions-wait-a-cooldown.md). The nuget.org registration index lists
10.0.15 (published 2026-11-10) and 10.11.1 (published 2026-11-20) as those releases on 2026-12-05.

- Dependabot ignores the semver-major updates of these packages
  ([.github/dependabot.yml](../../.github/dependabot.yml)) and still proposes their patches and minors.
- The band moves only with the target framework, in the LTS migration that the template's
  [ADR-0155](project-template/0155-dotnet-code-targets-only-lts-releases-and-prose-names-no-dotnet-version.md) plans.
- `GetReferencedAssemblies_WhenMicrosoftExtensions_MatchTargetFrameworkMajorVersion` in
  [PackageDependencyTests.cs](../../tests/NCode.LiveCollections.Tests/PackageDependencyTests.cs) fails when a library
  assembly references a Microsoft.Extensions assembly of another major version.

## Options considered

- Follow the newest band. Rejected: it raises every consumer above its framework.
- A version range with an upper bound, such as `[10.0.15, 11.0.0)`. Rejected: NuGet's guidance avoids upper bounds,
  which warn NU1608 for a consumer on a later band.
- The band's lowest version, 10.0.0. Rejected: it leaves out the band's servicing fixes.
- The newest release of the target framework's band (chosen).

## Consequences

- A consumer on the target framework's shared framework resolves the band it ships with, and may move to a later one
  itself.
- The LTS migration that adds a target framework also moves the band, with its test.
- A package that versions by minor within a band, such as `Microsoft.Extensions.TimeProvider.Testing` 10.11.1, still
  takes minor updates.

## References

- [Directory.Packages.props](../../Directory.Packages.props)
- [.github/dependabot.yml](../../.github/dependabot.yml)
- [PackageDependencyTests.cs](../../tests/NCode.LiveCollections.Tests/PackageDependencyTests.cs)
- [ADR-0009](project-template/0009-new-dependency-versions-wait-a-cooldown.md): A new dependency version waits three
  days before it is adopted
- [ADR-0155](project-template/0155-dotnet-code-targets-only-lts-releases-and-prose-names-no-dotnet-version.md): .NET
  code targets only LTS releases, and prose names no .NET version
- [NuGet package versioning: version ranges](https://learn.microsoft.com/nuget/concepts/package-versioning#version-ranges) (read 2026-12-05)
- nuget.org registration index, the source of 10.0.15 (published 2026-11-10) and 10.11.1 (published 2026-11-20) (read 2026-12-05)
