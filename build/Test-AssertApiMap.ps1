# Copyright (c) 2026 NCode Group
# SPDX-License-Identifier: Apache-2.0

<#
.SYNOPSIS
    Prove that build/Assert-ApiMap.ps1 fails when the API map and the public API differ.

.DESCRIPTION
    Builds a fixture in a temporary folder, a PublicAPI.Shipped.txt and PublicAPI.Unshipped.txt, with a removed member,
    and an API map, and runs build/Assert-ApiMap.ps1 against it: the matching map passes, and a map without a member, a
    map without a constant, a map with a removed member, a map with a member the API lacks and a map without a type
    each fail and name the entry. A member line inside a fenced block is ignored, also when the fence holds a shorter
    fence of its own. A root
    with no src/ folder, an API line the check can't reduce and a member with no type above it each fail with their
    message. Prints "Test-AssertApiMap: PASSED" and exits 0 when every case holds, else names each failed case and
    exits 1. Deletes the fixture either way.

.EXAMPLE
    ./build/Test-AssertApiMap.ps1
#>
[CmdletBinding()]
param()
$ErrorActionPreference = 'Stop'
$assert = Join-Path $PSScriptRoot 'Assert-ApiMap.ps1'
$fixture = Join-Path ([IO.Path]::GetTempPath()) "assert-apimap-$([guid]::NewGuid().ToString('N'))"
$source = Join-Path $fixture 'src/Lib'
$map = Join-Path $fixture 'docs/site/reference/api-map.mdx'
$failures = @()

function Invoke-Assert([string]$Root = $fixture) {
    $output = pwsh -NoProfile -File $assert -Root $Root 2>&1
    [pscustomobject]@{ ExitCode = $LASTEXITCODE; Output = ($output -join "`n") }
}

function Set-Map([string[]]$Lines) {
    Set-Content -LiteralPath $map -Value (($Lines -join "`n") + "`n") -NoNewline
}

$head = @('---', 'title: API map', '---', '', 'Intro.', '')
$widget = @('- `Widget`: a widget.', '  - `Widget`: constructor', '  - `Size`: size', '  - `Limit`: limit', '  - `NewName`: renamed')
$gadget = @('- `Gadget<T>`: a gadget.')

$empty = Join-Path $fixture 'empty'
$unshipped = Join-Path $source 'PublicAPI.Unshipped.txt'
$unshippedLines = @(
    '#nullable enable',
    'NCode.LiveCollections.Widget.NewName() -> void',
    '*REMOVED*NCode.LiveCollections.Widget.OldName() -> void'
)

New-Item -ItemType Directory -Path $source, (Split-Path -Parent $map), (Join-Path $empty 'docs/site/reference') | Out-Null
try {
    Set-Content -LiteralPath (Join-Path $source 'PublicAPI.Shipped.txt') -Value @(
        '#nullable enable',
        'NCode.LiveCollections.Widget',
        'NCode.LiveCollections.Widget.Widget() -> void',
        'NCode.LiveCollections.Widget.Size.get -> int',
        'const NCode.LiveCollections.Widget.Limit = 5 -> int',
        'NCode.LiveCollections.Widget.OldName() -> void',
        'NCode.LiveCollections.DataSources.Gadget<T>'
    )
    Set-Content -LiteralPath $unshipped -Value $unshippedLines

    Set-Map ($head + $widget + $gadget + @('', '```text', '  - `Fenced`', '```'))
    $result = Invoke-Assert
    if ($result.ExitCode -ne 0) { $failures += "A map that matches the API passes: exit $($result.ExitCode)`n$($result.Output)" }

    Set-Map ($head + @($widget | Where-Object { $_ -notmatch 'NewName' }) + $gadget)
    $result = Invoke-Assert
    if ($result.ExitCode -eq 0 -or -not $result.Output.Contains('Missing from the API map: Widget.NewName')) {
        $failures += "A map without NewName fails and names it: exit $($result.ExitCode)`n$($result.Output)"
    }

    Set-Map ($head + @($widget | Where-Object { $_ -notmatch 'Limit' }) + $gadget)
    $result = Invoke-Assert
    if ($result.ExitCode -eq 0 -or -not $result.Output.Contains('Missing from the API map: Widget.Limit')) {
        $failures += "A map without the constant Limit fails and names it without its value: exit $($result.ExitCode)`n$($result.Output)"
    }

    Set-Map ($head + $widget + @('  - `OldName`: removed') + $gadget)
    $result = Invoke-Assert
    if ($result.ExitCode -eq 0 -or -not $result.Output.Contains('Not in the public API: Widget.OldName')) {
        $failures += "A map with the removed OldName fails and names it: exit $($result.ExitCode)`n$($result.Output)"
    }

    Set-Map ($head + $widget + $gadget + @('- `Ghost`: not in the API.'))
    $result = Invoke-Assert
    if ($result.ExitCode -eq 0 -or -not $result.Output.Contains('Not in the public API: Ghost')) {
        $failures += "A map with Ghost fails and names it: exit $($result.ExitCode)`n$($result.Output)"
    }

    Set-Map ($head + $widget)
    $result = Invoke-Assert
    if ($result.ExitCode -eq 0 -or -not $result.Output.Contains('Missing from the API map: Gadget<T>')) {
        $failures += "A map without Gadget<T> fails and names it: exit $($result.ExitCode)`n$($result.Output)"
    }

    Set-Map ($head + $widget + $gadget + @('', '````md', '```text', '  - `Fenced`', '```', '  - `AlsoFenced`', '````', '', '~~~', '```', '  - `Tilde`', '~~~'))
    $result = Invoke-Assert
    if ($result.ExitCode -ne 0) { $failures += "Member lines inside nested and mixed fences are ignored: exit $($result.ExitCode)`n$($result.Output)" }

    Set-Map ($head + @('  - `Size`: size') + $widget + $gadget)
    $result = Invoke-Assert
    if ($result.ExitCode -eq 0 -or -not $result.Output.Contains('a member has no type above it')) {
        $failures += "A member before any type fails and says so: exit $($result.ExitCode)`n$($result.Output)"
    }

    Set-Map ($head + $widget + $gadget)
    Set-Content -LiteralPath $unshipped -Value ($unshippedLines + 'NCode.LiveCollections.Widget.this[int index].get -> int')
    $result = Invoke-Assert
    Set-Content -LiteralPath $unshipped -Value $unshippedLines
    if ($result.ExitCode -eq 0 -or -not $result.Output.Contains('Unrecognized public API line: NCode.LiveCollections.Widget.this[int index].get -> int')) {
        $failures += "An API line the check can't reduce fails and names it: exit $($result.ExitCode)`n$($result.Output)"
    }

    Set-Content -LiteralPath (Join-Path $empty 'docs/site/reference/api-map.mdx') -Value ($head -join "`n")
    $result = Invoke-Assert -Root $empty
    if ($result.ExitCode -eq 0 -or -not $result.Output.Contains('No PublicAPI.Shipped.txt found')) {
        $failures += "A root without src/ fails and says so: exit $($result.ExitCode)`n$($result.Output)"
    }
}
finally { Remove-Item -LiteralPath $fixture -Recurse -Force }

if ($failures) {
    foreach ($failure in $failures) { "FAILED: $failure" }
    exit 1
}
'Test-AssertApiMap: PASSED'
exit 0
