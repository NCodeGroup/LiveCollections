# Copyright (c) 2026 NCode Group
# SPDX-License-Identifier: Apache-2.0

<#
.SYNOPSIS
    Publish the smoke application with native AOT and run it, so a trim or AOT warning in either package, or a
    failure at run time under AOT, fails the check.

.DESCRIPTION
    Publishes tests/NCode.LiveCollections.AotSmoke with PublishAot into artifacts/aot, in Release. The build treats
    warnings as errors, so each trim, AOT or single-file warning the compiler reports for the application or for
    NCode.LiveCollections.Abstractions and NCode.LiveCollections fails the publish. It then runs the published
    executable, which exercises the static, observable, mutable, composite, change token and periodic polling data
    sources, the provider and its registration with AddCollectionProvider, the SelectItems, WhereItems, Transform,
    ConcatSources and Debounce operators, WatchAsync, WatchDiffsAsync, CollectionDiff and the rebuild and refresh
    metrics, and exits 1 when one behaves wrongly. Needs the platform's native toolchain: the C++ build tools on
    Windows, clang and zlib1g-dev on Linux. CI runs it in its aot job; ADR-1043 records why.

    Prints "Test-Aot: PASSED" and exits 0 when the publish and the run succeed, else names the failed stage and
    exits 1.

.EXAMPLE
    ./build/Test-Aot.ps1
#>
[CmdletBinding()]
param()
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$project = Join-Path $root 'tests/NCode.LiveCollections.AotSmoke/NCode.LiveCollections.AotSmoke.csproj'
$output = Join-Path $root 'artifacts/aot'
$executable = Join-Path $output $(if ($IsWindows) { 'NCode.LiveCollections.AotSmoke.exe' } else { 'NCode.LiveCollections.AotSmoke' })

if (Test-Path -LiteralPath $output) { Remove-Item -LiteralPath $output -Recurse -Force }

dotnet publish $project --configuration Release --output $output --nologo
if ($LASTEXITCODE) {
    'Test-Aot: FAILED: publishing the smoke application with PublishAot failed.'
    exit 1
}

if (-not (Test-Path -LiteralPath $executable)) {
    "Test-Aot: FAILED: the publish wrote no $executable."
    exit 1
}

& $executable
if ($LASTEXITCODE) {
    "Test-Aot: FAILED: the published smoke application exited with $LASTEXITCODE."
    exit 1
}

'Test-Aot: PASSED'
exit 0
