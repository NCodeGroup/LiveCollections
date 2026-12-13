# Copyright (c) 2026 NCode Group
# SPDX-License-Identifier: Apache-2.0

<#
.SYNOPSIS
    Prove that build/Test-Aot.ps1 passes only when the publish and the published executable both succeed, and names
    the failed stage otherwise.

.DESCRIPTION
    Copies build/Test-Aot.ps1 into a fixture in a temporary folder and runs it with a fake dotnet first on PATH, which
    records its arguments and, as each case asks, fails, writes nothing, or writes the platform's executable, named
    NCode.LiveCollections.AotSmoke.exe on Windows and NCode.LiveCollections.AotSmoke elsewhere, as a copy of a program
    that exits 0 or of one that exits non-zero. A publish and a run that succeed print "Test-Aot: PASSED" and exit 0
    after one publish of the smoke project in Release into artifacts/aot; a failed publish, a publish that writes no
    executable, also over one an earlier run left, and an executable that exits non-zero each exit 1 and name the failed
    stage. Prints "Test-TestAot: PASSED" and exits 0 when every case holds, else names each failed case and exits 1.
    Deletes the fixture and restores PATH either way.

.EXAMPLE
    ./build/Test-TestAot.ps1
#>
[CmdletBinding()]
param()
$ErrorActionPreference = 'Stop'
$testAot = Join-Path $PSScriptRoot 'Test-Aot.ps1'
$fixture = Join-Path ([IO.Path]::GetTempPath()) "test-testaot-$([guid]::NewGuid().ToString('N'))"
$bin = Join-Path $fixture 'bin'
$fakes = Join-Path $fixture 'fakes'
$extension = if ($IsWindows) { '.exe' } else { '' }
$passing = Join-Path $fakes "passing$extension"
$failing = Join-Path $fakes "failing$extension"
$project = Join-Path $fixture 'tests/NCode.LiveCollections.AotSmoke/NCode.LiveCollections.AotSmoke.csproj'
$output = Join-Path $fixture 'artifacts/aot'
$executable = Join-Path $output "NCode.LiveCollections.AotSmoke$extension"
$calls = Join-Path $fixture 'calls.txt'
$modeFile = Join-Path $fixture 'mode.txt'
$publish = "publish $project --configuration Release --output $output --nologo"
$path = $env:PATH
$failures = @()

function Invoke-TestAot([string]$Mode) {
    Set-Content -LiteralPath $modeFile -Value $Mode
    Remove-Item -LiteralPath $calls -Force -ErrorAction SilentlyContinue
    if (Test-Path -LiteralPath $calls) { throw "Test-TestAot: could not delete $calls before a case." }
    $lines = @(pwsh -NoProfile -File (Join-Path $fixture 'build/Test-Aot.ps1') 2>&1 | ForEach-Object { "$_" })
    [pscustomobject]@{
        ExitCode = $LASTEXITCODE
        Lines    = $lines
        Output   = ($lines -join "`n")
        Calls    = @(if (Test-Path -LiteralPath $calls) { Get-Content -LiteralPath $calls })
    }
}

New-Item -ItemType Directory -Path (Join-Path $fixture 'build'), $bin, $fakes | Out-Null
try {
    Copy-Item -LiteralPath $testAot -Destination (Join-Path $fixture 'build/Test-Aot.ps1')
    if ($IsWindows) {
        Copy-Item -LiteralPath (Join-Path ([Environment]::SystemDirectory) 'hostname.exe') -Destination $passing
        Copy-Item -LiteralPath (Join-Path ([Environment]::SystemDirectory) 'where.exe') -Destination $failing
    }
    else {
        Set-Content -LiteralPath $passing -Value "#!/bin/sh`nexit 0"
        Set-Content -LiteralPath $failing -Value "#!/bin/sh`nexit 3"
        chmod +x $passing $failing
        if ($LASTEXITCODE) { throw 'Test-TestAot: could not make the fake executables executable.' }
    }
    Set-Content -LiteralPath (Join-Path $bin 'dotnet.ps1') -Value @'
$fixture = Split-Path -Parent $PSScriptRoot
Add-Content -LiteralPath (Join-Path $fixture 'calls.txt') -Value ($args -join ' ')
$mode = (Get-Content -Raw -LiteralPath (Join-Path $fixture 'mode.txt')).Trim()
if ($mode -eq 'publish-fails') { exit 1 }
if ($mode -eq 'no-executable') { exit 0 }
$output = $args[[array]::IndexOf($args, '--output') + 1]
$extension = if ($IsWindows) { '.exe' } else { '' }
New-Item -ItemType Directory -Path $output -Force | Out-Null
Copy-Item -LiteralPath (Join-Path $fixture "fakes/$mode$extension") -Destination (Join-Path $output "NCode.LiveCollections.AotSmoke$extension")
exit 0
'@

    & $passing *> $null
    if ($LASTEXITCODE) { throw "Test-TestAot: the passing fake exits $LASTEXITCODE, not 0." }
    & $failing *> $null
    $failingExit = $LASTEXITCODE
    if (-not $failingExit) { throw 'Test-TestAot: the failing fake exits 0.' }

    $env:PATH = $bin + [IO.Path]::PathSeparator + $path

    $result = Invoke-TestAot 'passing'
    if ($result.ExitCode -ne 0 -or $result.Lines -cnotcontains 'Test-Aot: PASSED' -or ($result.Calls -join '|') -ne $publish) {
        $failures += "A publish and a run that succeed pass after one publish into artifacts/aot: exit $($result.ExitCode), calls $($result.Calls -join '|')`n$($result.Output)"
    }

    $result = Invoke-TestAot 'failing'
    if ($result.ExitCode -ne 1 -or $result.Lines -cnotcontains "Test-Aot: FAILED: the published smoke application exited with $failingExit.") {
        $failures += "An executable that exits $failingExit fails and names its exit code: exit $($result.ExitCode)`n$($result.Output)"
    }

    $result = Invoke-TestAot 'publish-fails'
    if ($result.ExitCode -ne 1 -or $result.Lines -cnotcontains 'Test-Aot: FAILED: publishing the smoke application with PublishAot failed.') {
        $failures += "A failed publish fails and says so: exit $($result.ExitCode)`n$($result.Output)"
    }

    Remove-Item -LiteralPath $output -Recurse -Force -ErrorAction SilentlyContinue
    $result = Invoke-TestAot 'no-executable'
    if ($result.ExitCode -ne 1 -or $result.Lines -cnotcontains "Test-Aot: FAILED: the publish wrote no $executable.") {
        $failures += "A publish that writes no executable fails and names it: exit $($result.ExitCode)`n$($result.Output)"
    }

    New-Item -ItemType Directory -Path $output -Force | Out-Null
    Copy-Item -LiteralPath $passing -Destination $executable
    $result = Invoke-TestAot 'no-executable'
    if ($result.ExitCode -ne 1 -or $result.Lines -cnotcontains "Test-Aot: FAILED: the publish wrote no $executable.") {
        $failures += "A publish that writes no executable fails over one an earlier run left: exit $($result.ExitCode)`n$($result.Output)"
    }
}
finally {
    $env:PATH = $path
    Remove-Item -LiteralPath $fixture -Recurse -Force
}

if ($failures) {
    foreach ($failure in $failures) { "FAILED: $failure" }
    exit 1
}
'Test-TestAot: PASSED'
exit 0
