[CmdletBinding()]
param([Parameter(Mandatory = $true)][string]$ExePath)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
$pet = (Resolve-Path -LiteralPath $ExePath).Path
$compiler = @(
    (Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'),
    (Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe')
) | Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1
if (-not $compiler) { throw 'The Windows .NET Framework compiler is required for the UI smoke test.' }

# The test launches a separate copy of the app using an isolated journal directory.
$tempDir = Join-Path ([System.IO.Path]::GetTempPath()) ('DeskPetSmoke-' + [Guid]::NewGuid().ToString('N'))
[void][System.IO.Directory]::CreateDirectory($tempDir)
try {
    $runner = Join-Path $tempDir 'WindowsSmoke.exe'
    & $compiler /nologo /target:exe /langversion:5 /codepage:65001 /reference:Accessibility.dll "/out:$runner" (Join-Path $PSScriptRoot 'WindowsSmoke.cs')
    if ($LASTEXITCODE -ne 0) { throw 'The Windows UI smoke-test runner failed to build.' }
    & $runner $pet (Join-Path $tempDir 'profile')
    if ($LASTEXITCODE -ne 0) { throw 'The packaged desktop app failed the Windows UI smoke test.' }
} finally {
    Remove-Item -LiteralPath $tempDir -Recurse -Force
}
