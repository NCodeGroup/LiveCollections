# Copyright (c) 2026 NCode Group
# SPDX-License-Identifier: Apache-2.0

<#
.SYNOPSIS
    Check that the documentation site's API map covers exactly the public API, each line in one entry.

.DESCRIPTION
    The API map on /reference/api-map/ is the data in docs/site/_components/data/api-map.json, which
    the toolchain's ApiMap component draws (ADR-1012, ADR-1041, ADR-1042). Each of its entries lists in `api` the public
    API lines it covers. The public API is each src/*/PublicAPI.Shipped.txt plus its PublicAPI.Unshipped.txt, minus each
    line the Unshipped file marks with *REMOVED* and the *REMOVED* lines themselves, without their trailing white space,
    leaving out empty lines and lines that start with #. Lines are compared as ordinal strings.

    Reports, in this order: no PublicAPI.Shipped.txt under src/, no public API line in them, or no map file, each of
    which stops the check; each public API line no entry lists, in file order; each line an entry lists that is not in
    the public API, in entry order; each line listed more than once, with the id of each entry that lists it; each
    entry whose group is not one of the map's groups; each id two or more entries share; each entry that lacks one of
    id, group, type, member, signatures, summary, page and api, or holds an empty id, group, type, summary or page, or
    no signature. Prints "Assert-ApiMap: the API map matches the public API." and exits 0 when none holds; otherwise
    prints "API map: FAILED." and each problem, and exits 1. build/gate.ps1 runs it, then build/Test-AssertApiMap.ps1,
    which proves it.

.PARAMETER Root
    The folder that holds src/ and docs/site/. Defaults to the repository root; build/Test-AssertApiMap.ps1 points it
    at a fixture.

.EXAMPLE
    ./build/Assert-ApiMap.ps1
#>
[CmdletBinding()]
param([string]$Root = (Split-Path -Parent $PSScriptRoot))
$ErrorActionPreference = 'Stop'
$Root = (Resolve-Path -LiteralPath $Root).Path

$sourceRoot = Join-Path $Root 'src'
$shippedFiles = @()
if (Test-Path -LiteralPath $sourceRoot -PathType Container) {
    $shippedFiles = @(Get-ChildItem -LiteralPath $sourceRoot -Recurse -File -Filter 'PublicAPI.Shipped.txt' |
        Where-Object { [IO.Path]::GetRelativePath($Root, $_.FullName) -notmatch '(^|[\\/])(bin|obj)[\\/]' } |
        Sort-Object FullName)
}
if ($shippedFiles.Count -eq 0) {
    'API map: FAILED.'
    "API map: no PublicAPI.Shipped.txt found under $sourceRoot"
    exit 1
}

$api = [Collections.Generic.List[string]]::new()
foreach ($shipped in $shippedFiles) {
    $lines = @(Get-Content -LiteralPath $shipped.FullName)
    $unshipped = Join-Path $shipped.DirectoryName 'PublicAPI.Unshipped.txt'
    if (Test-Path -LiteralPath $unshipped -PathType Leaf) { $lines += @(Get-Content -LiteralPath $unshipped) }
    $lines = @($lines | ForEach-Object { $_.TrimEnd() })
    $removed = [Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal)
    foreach ($line in $lines) {
        if ($line.StartsWith('*REMOVED*', [StringComparison]::Ordinal)) { [void]$removed.Add($line.Substring(9)) }
    }
    foreach ($line in $lines) {
        if (-not $line.Length -or $line.StartsWith('#', [StringComparison]::Ordinal)) { continue }
        if ($line.StartsWith('*REMOVED*', [StringComparison]::Ordinal) -or $removed.Contains($line)) { continue }
        $api.Add($line)
    }
}
# A misread file yields no lines, and a map checked against nothing would pass.
if ($api.Count -eq 0) {
    'API map: FAILED.'
    "API map: the PublicAPI files under $sourceRoot hold no public API line"
    exit 1
}

$mapPath = Join-Path $Root 'docs/site/_components/data/api-map.json'
if (-not (Test-Path -LiteralPath $mapPath -PathType Leaf)) {
    'API map: FAILED.'
    'API map: docs/site/_components/data/api-map.json does not exist'
    exit 1
}
$map = Get-Content -LiteralPath $mapPath -Raw | ConvertFrom-Json -AsHashtable

$groupIds = [Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal)
foreach ($group in @($map['groups'])) { if ($group -and $group['id']) { [void]$groupIds.Add([string]$group['id']) } }

# The map's lines in entry order, and the ids of the entries that list each one, in the order it is first listed.
$listings = [Collections.Generic.List[object]]::new()
$listers = [Collections.Generic.Dictionary[string, [Collections.Generic.List[string]]]]::new([StringComparer]::Ordinal)
$firstListed = [Collections.Generic.List[string]]::new()
$entryIds = [Collections.Generic.Dictionary[string, int]]::new([StringComparer]::Ordinal)
$idOrder = [Collections.Generic.List[string]]::new()
$badGroups = [Collections.Generic.List[string]]::new()
$badFields = [Collections.Generic.List[string]]::new()
foreach ($entry in @($map['entries'])) {
    $id = [string]$entry['id']
    if ($entryIds.ContainsKey($id)) { $entryIds[$id]++ } else { $entryIds[$id] = 1; $idOrder.Add($id) }
    foreach ($key in 'id', 'group', 'type', 'member', 'signatures', 'summary', 'page', 'api') {
        if (-not $entry.ContainsKey($key)) { $badFields.Add("API map: entry $id has no '$key'") }
    }
    foreach ($key in 'id', 'group', 'type', 'summary', 'page') {
        if ($entry.ContainsKey($key) -and [string]::IsNullOrWhiteSpace([string]$entry[$key])) {
            $badFields.Add("API map: entry $id has an empty '$key'")
        }
    }
    if ($entry.ContainsKey('signatures') -and @($entry['signatures'] | Where-Object { -not [string]::IsNullOrWhiteSpace([string]$_) }).Count -eq 0) {
        $badFields.Add("API map: entry $id has no signature")
    }
    if (-not $groupIds.Contains([string]$entry['group'])) {
        $badGroups.Add("API map: entry $id names the group '$($entry['group'])', which the map's groups don't list")
    }
    foreach ($line in @($entry['api'])) {
        if ($null -eq $line) { continue }
        $listings.Add([pscustomobject]@{ Line = [string]$line; Id = $id })
        if (-not $listers.ContainsKey($line)) {
            $listers[$line] = [Collections.Generic.List[string]]::new()
            $firstListed.Add($line)
        }
        $listers[$line].Add($id)
    }
}

$apiSet = [Collections.Generic.HashSet[string]]::new($api, [StringComparer]::Ordinal)
$problems = @(
    $api | Where-Object { -not $listers.ContainsKey($_) } | ForEach-Object { "API map: no entry for '$_'" }
    $listings | Where-Object { -not $apiSet.Contains($_.Line) } |
        ForEach-Object { "API map: '$($_.Line)' (entry $($_.Id)) is not in the public API" }
    $firstListed | Where-Object { $listers[$_].Count -gt 1 } |
        ForEach-Object { "API map: '$_' is listed $($listers[$_].Count) times: $($listers[$_] -join ', ')" }
    $badGroups
    $badFields
    $idOrder | Where-Object { $entryIds[$_] -gt 1 } | ForEach-Object { "API map: the id $_ names $($entryIds[$_]) entries" }
)
if ($problems) {
    'API map: FAILED.'
    $problems
    exit 1
}
'Assert-ApiMap: the API map matches the public API.'
exit 0
