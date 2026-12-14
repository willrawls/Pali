param([string]$MsiPath = (Join-Path $PSScriptRoot '../artifacts/installers/Pali-Windows-x64.msi'), [switch]$RunKeyGate)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
Add-Type -Path (Join-Path $root 'installer/Pali.CustomActions/bin/Release/net472/WixToolset.Dtf.WindowsInstaller.dll')
$msi = (Resolve-Path -LiteralPath $MsiPath).Path
$db = [WixToolset.Dtf.WindowsInstaller.Database]::new($msi, [WixToolset.Dtf.WindowsInstaller.DatabaseOpenMode]::ReadOnly)
function Value([string]$Sql) {
    $values = @($db.ExecuteStringQuery($Sql))
    if ($values.Count -ne 1) { throw "Expected one MSI result: $Sql" }
    return $values[0]
}
function Check([bool]$Condition, [string]$Message) { if (!$Condition) { throw $Message }; Write-Host "PASS: $Message" }
try {
    $end = Value 'SELECT `Condition` FROM `ControlEvent` WHERE `Dialog_` = ''ApiKeyDlg'' AND `Control_` = ''Install'' AND `Event` = ''EndDialog'''
    Check ($end -eq '1') 'First Install click returns directly to the installation sequence'
    Check (@($db.ExecuteStringQuery('SELECT `Event` FROM `ControlEvent` WHERE `Dialog_` = ''ApiKeyDlg'' AND `Control_` = ''Install'' AND `Event` = ''DoAction''')).Count -eq 0) 'Install does not block inside a button custom action'
    $progress = [int](Value 'SELECT `Attributes` FROM `Dialog` WHERE `Dialog` = ''InstallingDlg''')
    Check (($progress -band 2) -eq 0) 'Progress remains visible while the installer executes'
    $button = [int](Value 'SELECT `Attributes` FROM `Control` WHERE `Dialog_` = ''InstallingDlg'' AND `Control` = ''Install''')
    Check (($button -band 2) -eq 0) 'Install button is disabled during installation'
    Check ((Value 'SELECT `Value` FROM `Property` WHERE `Property` = ''LAUNCH_AFTER_INSTALL''') -eq '1') 'Launch after Installation defaults to checked'
    $helpRight = [int](Value 'SELECT `X` FROM `Control` WHERE `Dialog_` = ''ApiKeyDlg'' AND `Control` = ''Help''') + [int](Value 'SELECT `Width` FROM `Control` WHERE `Dialog_` = ''ApiKeyDlg'' AND `Control` = ''Help''')
    Check ([int](Value 'SELECT `X` FROM `Control` WHERE `Dialog_` = ''ApiKeyDlg'' AND `Control` = ''LaunchAfter''') -gt $helpRight) 'Launch checkbox is to the right of key setup instructions'
    $execute = [int](Value 'SELECT `Sequence` FROM `InstallUISequence` WHERE `Action` = ''ExecuteAction''')
    $launch = [int](Value 'SELECT `Sequence` FROM `InstallUISequence` WHERE `Action` = ''LaunchPali''')
    Check ($launch -gt $execute) 'Launch follows successful installation'
    Check ((Value 'SELECT `Condition` FROM `InstallUISequence` WHERE `Action` = ''LaunchPali''') -match 'LAUNCH_AFTER_INSTALL = 1') 'Unchecking launch suppresses automatic startup'
    Check ((Value 'SELECT `Value` FROM `Property` WHERE `Property` = ''REINSTALLMODE''') -match 'a') 'Reinstallation forces replacement of program files'
    foreach ($table in @('InstallUISequence', 'InstallExecuteSequence')) {
        $set = [int](Value ('SELECT `Sequence` FROM `' + $table + '` WHERE `Action` = ''SetREINSTALL'''))
        $cost = [int](Value ('SELECT `Sequence` FROM `' + $table + '` WHERE `Action` = ''CostInitialize'''))
        Check ($set -lt $cost) "$table prepares reinstall before file costing"
    }
} finally { $db.Dispose() }
if ($RunKeyGate) {
    $log = Join-Path $root 'artifacts/no-key.log'
    $install = Start-Process msiexec.exe -ArgumentList @('/i', ('"'+$msi+'"'), '/qn', '/norestart', 'PALI_VALIDATED=1', '/l*v', ('"'+$log+'"')) -WindowStyle Hidden -Wait -PassThru
    Check ($install.ExitCode -eq 1603) 'Missing key rejects installation despite a forged validation property'
    Check ([bool](Select-String -Path $log -Pattern 'Action start.*RequireValidatedKey')) 'Rejection comes from the credential gate'
}
