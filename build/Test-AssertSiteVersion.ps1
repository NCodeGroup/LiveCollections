# Copyright (c) 2026 NCode Group
# SPDX-License-Identifier: Apache-2.0

<#
.SYNOPSIS
    Prove that build/Assert-SiteVersion.ps1 fails when the site's version label and version.json's major version differ.

.DESCRIPTION
    Builds a fixture in a temporary folder, a version.json and a docs/site/site.config.json, and runs
    build/Assert-SiteVersion.ps1 against it: a label of v5 for version 5.1.0 passes, a label of v2 fails and names the
    label to set, a label of V5 fails because the check is case-sensitive, and a config with no version fails and says
    so. A version of 12.0 with a label of v12 passes, and a version that doesn't start with a major and minor version
    fails with its message. So does a version whose major is a non-ASCII digit. A root that holds only version.json
    fails and names the missing config. Prints "Test-AssertSiteVersion: PASSED" and exits 0 when every case holds, else
    names each failed case and exits 1. Deletes the fixture either way.

.EXAMPLE
    ./build/Test-AssertSiteVersion.ps1
#>
[CmdletBinding()]
param()
$ErrorActionPreference = 'Stop'
$assert = Join-Path $PSScriptRoot 'Assert-SiteVersion.ps1'
$fixture = Join-Path ([IO.Path]::GetTempPath()) "assert-siteversion-$([guid]::NewGuid().ToString('N'))"
$config = Join-Path $fixture 'docs/site/site.config.json'
$versionFile = Join-Path $fixture 'version.json'
$failures = @()

function Invoke-Assert([string]$Root = $fixture) {
    $output = pwsh -NoProfile -File $assert -Root $Root 2>&1
    [pscustomobject]@{ ExitCode = $LASTEXITCODE; Output = ($output -join "`n") }
}

$only = Join-Path $fixture 'only'

New-Item -ItemType Directory -Path (Split-Path -Parent $config), $only | Out-Null
try {
    Set-Content -LiteralPath $versionFile -Value '{ "version": "5.1.0" }'
    Set-Content -LiteralPath $config -Value '{ "title": "Fixture", "version": "v5" }'
    $result = Invoke-Assert
    if ($result.ExitCode -ne 0 -or -not $result.Output.Contains('matches version.json''s version 5.1.0')) {
        $failures += "A label of v5 for version 5.1.0 passes: exit $($result.ExitCode)`n$($result.Output)"
    }

    Set-Content -LiteralPath $config -Value '{ "title": "Fixture", "version": "v2" }'
    $result = Invoke-Assert
    if ($result.ExitCode -ne 1 -or -not $result.Output.Contains('version is "v2", but version.json''s version is 5.1.0: set it to "v5".')) {
        $failures += "A label of v2 fails and names the label to set: exit $($result.ExitCode)`n$($result.Output)"
    }

    Set-Content -LiteralPath $config -Value '{ "title": "Fixture", "version": "V5" }'
    $result = Invoke-Assert
    if ($result.ExitCode -ne 1 -or -not $result.Output.Contains('set it to "v5"')) {
        $failures += "A label of V5 fails because the check is case-sensitive: exit $($result.ExitCode)`n$($result.Output)"
    }

    Set-Content -LiteralPath $config -Value '{ "title": "Fixture" }'
    $result = Invoke-Assert
    if ($result.ExitCode -ne 1 -or -not $result.Output.Contains('sets no version: set it to "v5".')) {
        $failures += "A config with no version fails and says so: exit $($result.ExitCode)`n$($result.Output)"
    }

    Set-Content -LiteralPath $versionFile -Value '{ "version": "12.0" }'
    Set-Content -LiteralPath $config -Value '{ "title": "Fixture", "version": "v12" }'
    $result = Invoke-Assert
    if ($result.ExitCode -ne 0) {
        $failures += "A label of v12 for version 12.0 passes: exit $($result.ExitCode)`n$($result.Output)"
    }

    Set-Content -LiteralPath $versionFile -Value '{ "version": "next" }'
    $result = Invoke-Assert
    if ($result.ExitCode -ne 1 -or -not $result.Output.Contains('doesn''t start with a major and minor version')) {
        $failures += "A version with no major and minor fails and says so: exit $($result.ExitCode)`n$($result.Output)"
    }

    Set-Content -LiteralPath $versionFile -Value '{ "version": "\u0665.1" }'
    $result = Invoke-Assert
    if ($result.ExitCode -ne 1 -or -not $result.Output.Contains('doesn''t start with a major and minor version')) {
        $failures += "A version whose major isn't an ASCII digit fails and says so: exit $($result.ExitCode)`n$($result.Output)"
    }

    Set-Content -LiteralPath (Join-Path $only 'version.json') -Value '{ "version": "5.1.0" }'
    $result = Invoke-Assert -Root $only
    if ($result.ExitCode -ne 1 -or -not $result.Output.Contains('docs/site/site.config.json not found')) {
        $failures += "A root without the config fails and names it: exit $($result.ExitCode)`n$($result.Output)"
    }
}
finally { Remove-Item -LiteralPath $fixture -Recurse -Force }

if ($failures) {
    foreach ($failure in $failures) { "FAILED: $failure" }
    exit 1
}
'Test-AssertSiteVersion: PASSED'
exit 0
