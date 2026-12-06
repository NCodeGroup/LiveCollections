# Copyright (c) 2026 NCode Group
# SPDX-License-Identifier: Apache-2.0

<#
.SYNOPSIS
    The project's gate: the Markdown sample checks, the API map checks, the site version checks and the gate's own
    check, then the Definition of Done.

.DESCRIPTION
    Runs build/Assert-Markdown.ps1, which fails when a C# sample in the Markdown differs from the test it is copied
    from, and build/Test-AssertMarkdown.ps1, which proves that check, then build/Assert-ApiMap.ps1, which fails when
    the site's API map differs from the public API, and build/Test-AssertApiMap.ps1, which proves that check, then
    build/Assert-SiteVersion.ps1, which fails when the site's version label isn't the major version of version.json,
    and build/Test-AssertSiteVersion.ps1, which proves that check, then build/Test-Gate.ps1, which proves the gate
    itself, then build/dod.ps1 with -Fast and -Filter passed on, whose Markdown stage runs the check CI's Markdown
    checks job runs, node .template/check-markdown.mjs, when Node.js is on PATH (ADR-1006, ADR-1012, and the
    template's ADR-0117, which has a project wrap dod.ps1 for a stage of its own). Stops at the first that fails,
    naming it; ends with dod.ps1's own last line, "Definition of Done: PASSED", and its exit code. CI runs it, and
    AGENTS.md's Landing section names it as the gate.

.PARAMETER Fast
    Passed to build/dod.ps1: build in Debug and skip the pack stage.

.PARAMETER Filter
    Passed to build/dod.ps1: a dotnet test filter expression.

.EXAMPLE
    ./build/gate.ps1 -Fast
#>
[CmdletBinding()]
param(
    [switch]$Fast,
    [string]$Filter
)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
Push-Location $root
try {
    foreach ($stage in @(
            @{ Name = 'Markdown samples'; Script = 'build/Assert-Markdown.ps1' },
            @{ Name = 'Markdown sample check'; Script = 'build/Test-AssertMarkdown.ps1' },
            @{ Name = 'API map'; Script = 'build/Assert-ApiMap.ps1' },
            @{ Name = 'API map check'; Script = 'build/Test-AssertApiMap.ps1' },
            @{ Name = 'Site version'; Script = 'build/Assert-SiteVersion.ps1' },
            @{ Name = 'Site version check'; Script = 'build/Test-AssertSiteVersion.ps1' },
            @{ Name = 'Gate check'; Script = 'build/Test-Gate.ps1' })) {
        "== $($stage.Name)"
        pwsh -NoProfile -File $stage.Script
        if ($LASTEXITCODE) {
            ''
            "Gate: FAILED at $($stage.Name)"
            exit 1
        }
    }
    $dodArgs = @()
    if ($Fast) { $dodArgs += '-Fast' }
    if ($Filter) { $dodArgs += '-Filter', $Filter }
    pwsh -NoProfile -File build/dod.ps1 @dodArgs
    exit $LASTEXITCODE
}
finally { Pop-Location }
