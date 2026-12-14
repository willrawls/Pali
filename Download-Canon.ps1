$ErrorActionPreference = 'Stop'
Set-Location -LiteralPath $PSScriptRoot
$downloadDirectory = Join-Path $PSScriptRoot 'downloads'
New-Item -ItemType Directory -Path $downloadDirectory -Force | Out-Null
$sources = @(
    @{ Name = 'bilara-data.zip'; Url = 'https://codeload.github.com/suttacentral/bilara-data/zip/b2eb2fba421f5c6f9b14199af15a7460963bb433'; Hash = '88DA5951F5B93A0D508F86BE46FBBD724E3C2D0CD04CB9853D0BF5696BBF60CA' },
    @{ Name = 'sc-data.zip'; Url = 'https://codeload.github.com/suttacentral/sc-data/zip/23faa2d0b212c8825e9dd6854556e02afe064a53'; Hash = '9DEF0D5B54E3CB6EE865D5F12726172E435364CAD9893855C578E8B277E1E4FF' },
    @{ Name = 'epitaka-ro_en-md.zip'; Url = 'https://github.com/dhammanana/epitaka.org/releases/download/ebook-latest/ro_en-md.zip'; Hash = '2D653F4A68ED3113E374BE34F598F6902BC22A5E720680DF745CCD4583CC65DB' }
)
foreach ($source in $sources) {
    $target = Join-Path $downloadDirectory $source.Name
    if (-not (Test-Path -LiteralPath $target)) { Invoke-WebRequest -Uri $source.Url -OutFile $target }
    if ((Get-FileHash -LiteralPath $target -Algorithm SHA256).Hash -ne $source.Hash) {
        throw "The source archive $($source.Name) differs from the reviewed edition. The E-Pitaka ebook-latest release may have changed. Review the new edition before updating the expected hash. No source files have been overwritten."
    }
}
python -m pip install -r (Join-Path $PSScriptRoot 'requirements-sources.txt')
if ($LASTEXITCODE -ne 0) { throw 'Source preparation dependency installation failed.' }
python -X utf8 (Join-Path $PSScriptRoot 'prepare_sources.py')
if ($LASTEXITCODE -ne 0) { throw 'Canon preparation failed.' }
python -X utf8 -m scripts.audit_sources
if ($LASTEXITCODE -ne 0) { throw 'Canonical English coverage audit failed.' }
Write-Host 'Canon sources are ready. Run ./Start-Pali.ps1 -Build.'
