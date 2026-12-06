# Copyright (c) 2026 NCode Group
# SPDX-License-Identifier: Apache-2.0

<#
.SYNOPSIS
    Prove that build/Assert-ApiMap.ps1 fails when the API map and the public API differ.

.DESCRIPTION
    Builds a fixture in a temporary folder, a PublicAPI.Shipped.txt and a PublicAPI.Unshipped.txt that adds a line and
    removes one, and an api-map.json, and runs build/Assert-ApiMap.ps1 against it: the matching map passes, and a map
    without a line, a map that lists the removed line, a map that lists a line in two entries, a map with an entry in a
    group it doesn't list, a map with two entries of one id, a map with no groups and an entry with an empty group and
    an entry without member and with an empty summary each fail and name the problem. A root with no src/ folder, a
    root with no map and PublicAPI files with no public API line each fail with their message. Prints
    "Test-AssertApiMap: PASSED" and exits 0 when every case holds, else names each failed case and exits 1. Deletes the
    fixture either way.

.EXAMPLE
    ./build/Test-AssertApiMap.ps1
#>
[CmdletBinding()]
param()
$ErrorActionPreference = 'Stop'
$assert = Join-Path $PSScriptRoot 'Assert-ApiMap.ps1'
$fixture = Join-Path ([IO.Path]::GetTempPath()) "assert-apimap-$([guid]::NewGuid().ToString('N'))"
$source = Join-Path $fixture 'src/Lib'
$shipped = Join-Path $source 'PublicAPI.Shipped.txt'
$unshipped = Join-Path $source 'PublicAPI.Unshipped.txt'
$map = Join-Path $fixture 'docs/site/_components/data/api-map.json'
$failures = @()

function Invoke-Assert([string]$Root = $fixture) {
    $output = pwsh -NoProfile -File $assert -Root $Root 2>&1
    [pscustomobject]@{ ExitCode = $LASTEXITCODE; Output = ($output -join "`n") }
}

function New-Entry([string]$Id, [string]$Group, [string[]]$Api) {
    [ordered]@{ id = $Id; group = $Group; type = 'Widget'; member = $null; signatures = @('public sealed class Widget'); summary = 'A widget.'; page = '/guides/widgets/'; api = @($Api) }
}

function Set-Map([object[]]$Entries) {
    $data = [ordered]@{ groups = @([ordered]@{ id = 'widgets'; title = 'Widgets' }); entries = @($Entries) }
    Set-Content -LiteralPath $map -Value ($data | ConvertTo-Json -Depth 5)
}

$widget = 'NCode.LiveCollections.Widget'
$ctor = 'NCode.LiveCollections.Widget.Widget() -> void'
$size = 'NCode.LiveCollections.Widget.Size.get -> int'
$newName = 'NCode.LiveCollections.Widget.NewName() -> void'
$oldName = 'NCode.LiveCollections.Widget.OldName() -> void'
$matching = @(
    (New-Entry 'widget' 'widgets' @($widget, $ctor)),
    (New-Entry 'widget-size' 'widgets' @($size)),
    (New-Entry 'widget-newname' 'widgets' @($newName))
)

New-Item -ItemType Directory -Path $source, (Split-Path -Parent $map) | Out-Null
try {
    Set-Content -LiteralPath $shipped -Value @('#nullable enable', $widget, $ctor, $size, $oldName)
    Set-Content -LiteralPath $unshipped -Value @('#nullable enable', $newName, "*REMOVED*$oldName")

    Set-Map $matching
    $result = Invoke-Assert
    if ($result.ExitCode -ne 0) { $failures += "A map that matches the API passes: exit $($result.ExitCode)`n$($result.Output)" }

    Set-Map @($matching[0], $matching[1])
    $result = Invoke-Assert
    if ($result.ExitCode -eq 0 -or -not $result.Output.Contains("API map: no entry for '$newName'")) {
        $failures += "A map without the unshipped NewName fails and names it: exit $($result.ExitCode)`n$($result.Output)"
    }

    Set-Map ($matching + @(New-Entry 'widget-oldname' 'widgets' @($oldName)))
    $result = Invoke-Assert
    if ($result.ExitCode -eq 0 -or -not $result.Output.Contains("API map: '$oldName' (entry widget-oldname) is not in the public API")) {
        $failures += "A map with the removed OldName fails and names it: exit $($result.ExitCode)`n$($result.Output)"
    }

    Set-Map ($matching + @(New-Entry 'widget-size-again' 'widgets' @($size)))
    $result = Invoke-Assert
    if ($result.ExitCode -eq 0 -or -not $result.Output.Contains("API map: '$size' is listed 2 times: widget-size, widget-size-again")) {
        $failures += "A map that lists Size twice fails and names both entries: exit $($result.ExitCode)`n$($result.Output)"
    }

    Set-Map @($matching[0], $matching[1], (New-Entry 'widget-newname' 'gadgets' @($newName)))
    $result = Invoke-Assert
    if ($result.ExitCode -eq 0 -or -not $result.Output.Contains("API map: entry widget-newname names the group 'gadgets', which the map's groups don't list")) {
        $failures += "An entry in an unlisted group fails and names it: exit $($result.ExitCode)`n$($result.Output)"
    }

    Set-Map @($matching[0], $matching[1], (New-Entry 'widget-size' 'widgets' @($newName)))
    $result = Invoke-Assert
    if ($result.ExitCode -eq 0 -or -not $result.Output.Contains('API map: the id widget-size names 2 entries')) {
        $failures += "Two entries with one id fail and name it: exit $($result.ExitCode)`n$($result.Output)"
    }

    Set-Content -LiteralPath $map -Value ([ordered]@{ entries = @((New-Entry 'widget' '' @($widget, $ctor)), (New-Entry 'widget-size' '' @($size)), (New-Entry 'widget-newname' '' @($newName))) } | ConvertTo-Json -Depth 5)
    $result = Invoke-Assert
    if ($result.ExitCode -eq 0 -or -not $result.Output.Contains("API map: entry widget names the group '', which the map's groups don't list")) {
        $failures += "A map with no groups fails an entry with an empty group: exit $($result.ExitCode)`n$($result.Output)"
    }

    $bare = New-Entry 'widget-size' 'widgets' @($size)
    $bare.Remove('member')
    $bare['summary'] = ''
    Set-Map @($matching[0], $bare, $matching[2])
    $result = Invoke-Assert
    if ($result.ExitCode -eq 0 -or -not $result.Output.Contains("API map: entry widget-size has no 'member'") -or -not $result.Output.Contains("API map: entry widget-size has an empty 'summary'")) {
        $failures += "An entry without member and with an empty summary fails and names both: exit $($result.ExitCode)`n$($result.Output)"
    }

    Remove-Item -LiteralPath $map
    $result = Invoke-Assert
    if ($result.ExitCode -eq 0 -or -not $result.Output.Contains('API map: docs/site/_components/data/api-map.json does not exist')) {
        $failures += "A root without the map fails and says so: exit $($result.ExitCode)`n$($result.Output)"
    }

    Set-Map $matching
    Set-Content -LiteralPath $shipped -Value @('#nullable enable')
    Set-Content -LiteralPath $unshipped -Value @('#nullable enable')
    $result = Invoke-Assert
    if ($result.ExitCode -eq 0 -or -not $result.Output.Contains('hold no public API line')) {
        $failures += "PublicAPI files without a public API line fail and say so: exit $($result.ExitCode)`n$($result.Output)"
    }

    $empty = Join-Path $fixture 'empty'
    New-Item -ItemType Directory -Path $empty | Out-Null
    $result = Invoke-Assert -Root $empty
    if ($result.ExitCode -eq 0 -or -not $result.Output.Contains('API map: no PublicAPI.Shipped.txt found')) {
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
