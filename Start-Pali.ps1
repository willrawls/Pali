param([switch]$Build)
$ErrorActionPreference = 'Stop'
Set-Location -LiteralPath $PSScriptRoot
$exe = Join-Path $PSScriptRoot 'artifacts\desktop\Pali.Desktop.exe'
if ($Build -or -not (Test-Path -LiteralPath $exe)) {
    dotnet publish src/Pali.Desktop/Pali.Desktop.csproj -c Release -o artifacts/desktop
    if ($LASTEXITCODE -ne 0) { throw 'Pali build failed.' }
}
$env:PALI_HOME = $PSScriptRoot
Start-Process -FilePath $exe -WorkingDirectory $PSScriptRoot
