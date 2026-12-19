#Requires -Version 5.1
# Compile the production code and independent configuration checks in a temporary directory.
$ErrorActionPreference = 'Stop'
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (!(Test-Path -LiteralPath $compiler)) {
    $compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe'
}
$test = Join-Path $env:TEMP ('FahrenheitTests-' + [Guid]::NewGuid().ToString('N') + '.exe')
$sources = @('FahrenheitDisplay.cs','WindowModes.cs','Tests.cs') | ForEach-Object { Join-Path $PSScriptRoot $_ }
try {
    & $compiler /nologo /target:exe /main:Tests /codepage:65001 /warnaserror+ /reference:System.Windows.Forms.dll /reference:System.Drawing.dll "/out:$test" $sources
    if ($LASTEXITCODE -ne 0) { throw 'Test build failed.' }
    & $test (Join-Path $PSScriptRoot 'dgVoodoo.conf')
    if ($LASTEXITCODE -ne 0) { throw 'Display checks failed.' }
} finally {
    if ([IO.File]::Exists($test)) { [IO.File]::Delete($test) }
}
