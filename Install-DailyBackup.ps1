param(
    [Parameter(Mandatory=$true)][string]$Executable,
    [string]$At = '21:00'
)
$ErrorActionPreference = 'Stop'
$exe = (Resolve-Path -LiteralPath $Executable).Path
if ((Get-Item -LiteralPath $exe).VersionInfo.ProductVersion -notlike '5.*') { throw 'Choose the executable of ParkingApp v5.' }
$time = [DateTime]::ParseExact($At, 'HH:mm', [Globalization.CultureInfo]::InvariantCulture)
$user = [Security.Principal.WindowsIdentity]::GetCurrent().Name
$action = New-ScheduledTaskAction -Execute $exe -Argument '--automatic-backup' -WorkingDirectory (Split-Path $exe)
$trigger = New-ScheduledTaskTrigger -Daily -At $time
$principal = New-ScheduledTaskPrincipal -UserId $user -LogonType Interactive -RunLevel Limited
$settings = New-ScheduledTaskSettingsSet -StartWhenAvailable -MultipleInstances IgnoreNew -ExecutionTimeLimit (New-TimeSpan -Minutes 10) -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries
Register-ScheduledTask -TaskName 'ParkingApp-v5-DailyBackup' -Description 'Daily verified SQL Server LocalDB backup of ParkingDB at 21:00 (local Windows time).' -Action $action -Trigger $trigger -Principal $principal -Settings $settings -Force | Out-Null
Get-ScheduledTaskInfo -TaskName 'ParkingApp-v5-DailyBackup'
