$ErrorActionPreference = 'Stop'
[void][IO.Directory]::CreateDirectory((Join-Path $PSScriptRoot 'outputs'))
& (Join-Path $PSScriptRoot 'src/Package.ps1')
& (Join-Path $PSScriptRoot 'src/Verify.ps1')
