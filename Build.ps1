#Requires -Version 5.1
[CmdletBinding()]
param([switch] $Package)
$ErrorActionPreference = 'Stop'
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (!(Test-Path -LiteralPath $compiler)) {
    $compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe'
}
$exe = Join-Path $PSScriptRoot 'Fahrenheit Display.exe'
$sources = @('FahrenheitDisplay.cs','WindowModes.cs') | ForEach-Object { Join-Path $PSScriptRoot $_ }
& $compiler /nologo /target:winexe /optimize+ /platform:anycpu /codepage:65001 /warnaserror+ /reference:System.Windows.Forms.dll /reference:System.Drawing.dll "/out:$exe" $sources
if ($LASTEXITCODE -ne 0) { throw 'Display panel build failed.' }
Write-Host "Built $exe"
if ($Package) {
    $output = Join-Path $PSScriptRoot 'dist'
    [void][IO.Directory]::CreateDirectory($output)
    $zip = Join-Path $output 'FahrenheitWindowFix-v1.0.0.zip'
    # Explicit list prevents accidental inclusion of the game, backups or user data.
    $files = @('Fahrenheit Display.exe','dgVoodoo.conf','Install.cmd','Install.ps1','Uninstall.cmd','Uninstall.ps1','README.md')
    $paths = $files | ForEach-Object { Join-Path $PSScriptRoot $_ }
    Compress-Archive -LiteralPath $paths -DestinationPath $zip -Force
    $hash = (Get-FileHash -LiteralPath $zip -Algorithm SHA256).Hash.ToLowerInvariant()
    [IO.File]::WriteAllText("$zip.sha256","$hash  $([IO.Path]::GetFileName($zip))" + [Environment]::NewLine,[Text.Encoding]::ASCII)
    Write-Host "Created $zip"
}
