[CmdletBinding()]
param(
    [switch]$Test,
    [switch]$Package,
    [switch]$Smoke
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
$root = $PSScriptRoot
$assets = Join-Path $root 'assets'
$output = Join-Path $root 'artifacts'
$executable = Join-Path $output 'Yuzu.exe'
$poses = 'idle', 'blink', 'wave', 'walk', 'walk2', 'sleep', 'snack', 'tea', 'read', 'play', 'carry', 'cheer'

# The .NET Framework compiler ships with supported Windows desktop editions.
$compiler = @(
    (Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'),
    (Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe')
) | Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1
if (-not $compiler) {
    throw 'Install or enable .NET Framework 4.8, then run this script again.'
}
[void][System.IO.Directory]::CreateDirectory($output)
$sources = @(Get-ChildItem (Join-Path $root 'src\*.cs') -File | Sort-Object Name | ForEach-Object FullName)
$common = @('/nologo', '/langversion:5', '/codepage:65001', '/optimize+', '/warn:4', '/platform:anycpu',
            '/reference:System.dll', '/reference:System.Core.dll', '/reference:System.Drawing.dll',
            '/reference:System.Windows.Forms.dll')
$assetFiles = [ordered]@{}
foreach ($resident in 'fox', 'hare') {
    $directory = Join-Path $assets $resident
    foreach ($pose in $poses) {
        $assetFiles.Add("$resident.$pose.png", (Join-Path $directory "$pose.png"))
    }
}
$assetFiles.Add('observatory.jpg', (Join-Path $assets 'observatory.jpg'))
$resources = foreach ($name in $assetFiles.Keys) {
    $file = $assetFiles[$name]
    if (-not (Test-Path -LiteralPath $file -PathType Leaf)) { throw "Missing artwork: $file" }
    "/resource:$file,$name"
}
& $compiler @common '/target:winexe' "/win32icon:$(Join-Path $assets 'Yuzu.ico')" "/out:$executable" @resources @sources
if ($LASTEXITCODE -ne 0) { throw 'Yuzu did not compile.' }

if ($Test) {
    $tests = @(Get-ChildItem (Join-Path $root 'tests\*Tests.cs') -File | Sort-Object Name)
    if ($tests.Count -eq 0) { throw 'No tests found.' }
    foreach ($suite in $tests) {
        $testExe = Join-Path $output "$($suite.BaseName).exe"
        & $compiler @common '/target:exe' "/main:DeskPet.Tests.$($suite.BaseName)" "/out:$testExe" @sources $suite.FullName
        if ($LASTEXITCODE -ne 0) { throw "Failed to compile $($suite.Name)." }
        & $testExe
        if ($LASTEXITCODE -ne 0) { throw "$($suite.BaseName) failed." }
    }

    $assembly = [Reflection.Assembly]::Load([IO.File]::ReadAllBytes($executable))
    $names = @($assembly.GetManifestResourceNames() | Sort-Object)
    $expected = @($assetFiles.Keys | Sort-Object)
    if (Compare-Object $expected $names) { throw 'Unexpected embedded artwork.' }
    $sha = [Security.Cryptography.SHA256]::Create()
    try {
        foreach ($name in $expected) {
            $embedded = $assembly.GetManifestResourceStream($name)
            $original = [IO.File]::OpenRead($assetFiles[$name])
            try {
                if ([Convert]::ToBase64String($sha.ComputeHash($embedded)) -ne [Convert]::ToBase64String($sha.ComputeHash($original))) {
                    throw "Damaged artwork: $name"
                }
            } finally { $embedded.Dispose(); $original.Dispose() }
        }
    } finally { $sha.Dispose() }
    Write-Output 'All 24 animal sprites and the observatory panorama matched the source artwork.'
}

if ($Smoke) {
    & (Join-Path $root 'tests\windows-smoke.ps1') -ExePath $executable
}

if ($Package) {
    Add-Type -AssemblyName System.IO.Compression
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $archive = Join-Path $output 'Yuzu-DeskPet-Windows.zip'
    $tempArchive = Join-Path $output ("Yuzu-{0}.zip" -f [Guid]::NewGuid())
    $zip = [IO.Compression.ZipFile]::Open($tempArchive, [IO.Compression.ZipArchiveMode]::Create)
    try {
        [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip, $executable, 'Yuzu.exe')
        [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip, (Join-Path $root 'QUICKSTART.txt'), 'QUICKSTART.txt')
    } finally { $zip.Dispose() }
    Move-Item -LiteralPath $tempArchive -Destination $archive -Force
    Write-Output "Packaged $archive"
}
Write-Output "Built $executable"
