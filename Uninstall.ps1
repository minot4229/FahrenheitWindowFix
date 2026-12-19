#Requires -Version 5.1
[CmdletBinding()]
param(
    [Alias('GamePath')][string] $GameDir,
    [switch] $NonInteractive
)

$ErrorActionPreference = 'Stop'
& (Join-Path $PSScriptRoot 'Install.ps1') @PSBoundParameters -Uninstall
