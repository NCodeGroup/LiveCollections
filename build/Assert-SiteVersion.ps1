# Copyright (c) 2026 NCode Group
# SPDX-License-Identifier: Apache-2.0

<#
.SYNOPSIS
    Check that the documentation site's version label is the major version of version.json.

.DESCRIPTION
    The documentation site's header shows `version` from docs/site/site.config.json. It must be `v` and the major
    version of version.json's `version`, case-sensitively: 5.1.0, 5.1 and 5.1.0-alpha all give v5.

    This script prints one line and exits 1 when the config or version.json isn't a file under -Root, when
    version.json's version doesn't start with a major and minor version, when the config sets no version, or when the
    config's version isn't the expected label. It prints one line and exits 0 when the label matches. build/gate.ps1
    runs it.

.PARAMETER Root
    The folder that holds the config and version.json. Defaults to the repository root.

.PARAMETER Config
    The site config, relative to -Root. Defaults to docs/site/site.config.json.

.PARAMETER VersionFile
    The file that holds the project's version, relative to -Root. Defaults to version.json.

.EXAMPLE
    ./build/Assert-SiteVersion.ps1
#>
[CmdletBinding()]
param(
    [string]$Root = (Split-Path -Parent $PSScriptRoot),
    [string]$Config = 'docs/site/site.config.json',
    [string]$VersionFile = 'version.json'
)
$ErrorActionPreference = 'Stop'
$Root = (Resolve-Path -LiteralPath $Root).Path

$configPath = Join-Path $Root $Config
$versionPath = Join-Path $Root $VersionFile
foreach ($name in @($Config, $VersionFile)) {
    if (-not (Test-Path -LiteralPath (Join-Path $Root $name) -PathType Leaf)) {
        "Assert-SiteVersion: $name not found under $Root."
        exit 1
    }
}

$version = (Get-Content -Raw -LiteralPath $versionPath | ConvertFrom-Json).version
if ("$version" -cnotmatch '^([0-9]+)\.[0-9]+') {
    "Assert-SiteVersion: $VersionFile's version '$version' doesn't start with a major and minor version, such as 5.1.0."
    exit 1
}

$expected = "v$([int]$Matches[1])"
$label = (Get-Content -Raw -LiteralPath $configPath | ConvertFrom-Json).version
if (-not $label) {
    "Assert-SiteVersion: $Config sets no version: set it to `"$expected`"."
    exit 1
}
if ($label -cne $expected) {
    "Assert-SiteVersion: $Config's version is `"$label`", but $VersionFile's version is ${version}: set it to `"$expected`"."
    exit 1
}

"Assert-SiteVersion: $Config's version $label matches $VersionFile's version $version."
exit 0
