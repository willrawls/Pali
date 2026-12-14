$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
Set-Location -LiteralPath $root
$profile = Join-Path $env:TEMP ('PaliScrollSmoke-' + [guid]::NewGuid().ToString('N'))
$canon = Join-Path $profile 'upload_sources'
New-Item -ItemType Directory -Path $canon -Force | Out-Null
Set-Content -LiteralPath (Join-Path $canon 'Book_fixture.txt') -Value "===== mn1 | offline fixture | HUMAN ENGLISH =====`nMindfulness and kindness for an offline UI test." -Encoding utf8
Set-Content -LiteralPath (Join-Path $profile '.env.local') -Value 'OPENAI_API_KEY=sk-offline-fixture-not-a-real-key' -Encoding utf8
$paragraph = 'This is older offline fixture text, long enough to test navigation through the conversation. '
$history = @(
 @{Role='user';Text='FIRST PROMPT: How can I begin?';Sources=$null},
 @{Role='assistant';Text=('FIRST OLD REPLY. ' + ($paragraph * 50));Sources=$null},
 @{Role='user';Text='SECOND PROMPT: How can I continue?';Sources=$null},
 @{Role='assistant';Text=('BEGINNING OF THE RESTORED REPLY. ' + ($paragraph * 50));Sources=$null}
)
$history | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath (Join-Path $profile 'conversation.json') -Encoding utf8
$output = Join-Path $root 'artifacts/ui-smoke'
dotnet publish src/Pali.Desktop/Pali.Desktop.csproj -c Debug --self-contained true -o $output --verbosity minimal
if ($LASTEXITCODE -ne 0) { throw 'Offline UI smoke build failed' }
$profile | Set-Content -LiteralPath (Join-Path $root 'artifacts/scroll-smoke-profile.txt') -Encoding utf8
Start-Process -FilePath (Join-Path $output 'Pali.Desktop.exe') -Environment @{PALI_SMOKE_DATA_DIRECTORY=$profile;PALI_HOME=$profile} -WindowStyle Normal
Write-Host "Offline test profile: $profile"
