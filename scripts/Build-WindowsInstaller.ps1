param([string]$Version = '0.2.1')
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
Set-Location -LiteralPath $root
$payload = Join-Path $root 'artifacts\payload'
New-Item -ItemType Directory -Path $payload -Force | Out-Null
dotnet publish src/Pali.Desktop/Pali.Desktop.csproj -c Release -r win-x64 --self-contained true -o $payload
if ($LASTEXITCODE -ne 0) { throw 'Desktop publish failed' }
python scripts/stage_sources.py $payload
if ($LASTEXITCODE -ne 0) { throw 'English source staging failed' }
Set-Content -LiteralPath (Join-Path $payload 'Pali.installed') -Value $Version -Encoding utf8
python scripts/harvest-msi.py
if ($LASTEXITCODE -ne 0) { throw 'Payload harvest failed' }
dotnet build installer/Pali.CustomActions/Pali.CustomActions.csproj -c Release
if ($LASTEXITCODE -ne 0) { throw 'Installer actions build failed' }
dotnet build installer/Pali.Setup/Pali.Setup.wixproj -c Release -o artifacts/installers
if ($LASTEXITCODE -ne 0) { throw 'MSI build failed' }
Get-FileHash artifacts/installers/Pali-Windows-x64.msi -Algorithm SHA256
