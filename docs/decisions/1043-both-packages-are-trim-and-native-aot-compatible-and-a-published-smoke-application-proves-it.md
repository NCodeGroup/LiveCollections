# 1043. Both packages are trim and native AOT compatible, and a published smoke application proves it

- **Status:** Accepted
- **Date:** 2026-12-13
- **Deciders:** @polewskm (maintainer)

## Context

An application that publishes with trimming or native AOT gets a warning for each assembly it references that the
compiler cannot prove safe, and an assembly that sets neither `IsTrimmable` nor `IsAotCompatible` gives its consumer
no promise that it is safe. `NCode.LiveCollections.Abstractions` and `NCode.LiveCollections` use no reflection, no
dynamic code and no runtime generic instantiation: the data sources, the provider, the operators, the diffs, the
polling source and the metrics are plain generic classes over delegates, change tokens and
`System.Diagnostics.Metrics`, and `AddLiveCollections` registers concrete types. Nothing in the code needs a trim or
AOT annotation, so the packages can claim compatibility, and a claim that nothing checks drifts the first time a
change adds a `Type.GetType`, an `Activator.CreateInstance` or a `MakeGenericType`.

## Decision

Both packages set `IsTrimmable` and `IsAotCompatible`, a smoke application published with `PublishAot` proves them,
and CI runs that proof.

- `IsAotCompatible` turns on the trim, single-file and AOT analyzers for the package's own code, and the build
  treats warnings as errors, so a finding fails the build. A finding is fixed in the code, never suppressed. A
  finding that cannot be fixed is annotated with `RequiresUnreferencedCode` or `RequiresDynamicCode` and its
  reason, which changes the API and is recorded in a decision record.
- `tests/NCode.LiveCollections.AotSmoke` is a console application, not a package and not a test project. It
  references `NCode.LiveCollections`, composes static, observable and mutable sources into a provider, derives
  sources with `SelectItems` and `WhereItems`, computes a `CollectionDiff`, refreshes a periodic polling source and
  records metrics to a `MeterListener`, and exits 1 when one result is wrong. It sets `PublishAot`, so ILC compiles
  the packages and every warning it reports is an error.
- `build/Test-Aot.ps1` publishes the application into `artifacts/aot` and runs the executable, and exits 1 when
  either fails. CI's `aot` job runs it on `ubuntu-latest`, whose clang and zlib1g-dev link the native executable.
- `build/Test-TestAot.ps1` proves `build/Test-Aot.ps1` on a fixture, as `build/Test-AssertMarkdown.ps1` and
  `build/Test-AssertApiMap.ps1` prove their checks: a fake `dotnet` and fake executables drive each of its exits.
  It needs no native toolchain, so `build/gate.ps1` runs it.
- `NCode.LiveCollections.Tests` asserts that each package's assembly metadata declares `IsTrimmable` and
  `IsAotCompatible`, so removing either property fails a test.

## Options considered

- Set only `IsTrimmable`. Rejected: it leaves the AOT analyzer off, so a dynamic-code finding goes unseen.
- Claim compatibility without a published application. Rejected: the analyzers see only a package's own code, ILC
  also reports what its dependencies bring, and only a run shows a failure at run time under AOT.
- Run the publish in `./build/gate.ps1`. Rejected: it needs the platform's native toolchain, which the local gate
  would then require of every contributor; CI has it.
- Publish the application from a test in `NCode.LiveCollections.Tests`. Rejected: a test that starts
  `dotnet publish` is slow and depends on the machine's toolchain, and a failing test would hide ILC's output.
- Properties, smoke application and CI script (chosen).

## Consequences

- A change that adds reflection or dynamic code to either package fails its build with the analyzer's `IL2026`,
  `IL3050` or a neighbour, and a change that breaks the application under AOT fails CI's `aot` job.
- A new data source, operator or other public member with a run-time path of its own gets a line in the smoke
  application, since the analyzers cannot see a path the application never takes.
- Running `./build/Test-Aot.ps1` locally needs the C++ build tools on Windows, or clang and zlib1g-dev on Linux.
- The packages' dependencies, `Microsoft.Extensions.Primitives`,
  `Microsoft.Extensions.DependencyInjection.Abstractions` and `NCode.Disposables`, publish with no warning; a
  release of one that starts to warn fails the application's publish.

## References

- `src/NCode.LiveCollections/NCode.LiveCollections.csproj`,
  `src/NCode.LiveCollections.Abstractions/NCode.LiveCollections.Abstractions.csproj`
- `tests/NCode.LiveCollections.AotSmoke/`, `build/Test-Aot.ps1`, `build/Test-TestAot.ps1`, `build/gate.ps1`,
  `.github/workflows/ci.yml`
- [Prepare .NET libraries for trimming](https://learn.microsoft.com/dotnet/core/deploying/trimming/prepare-libraries-for-trimming)
- [Native AOT deployment](https://learn.microsoft.com/dotnet/core/deploying/native-aot/)
