param([switch]$Deploy)
$ErrorActionPreference='Stop'
Set-Location (Split-Path $PSScriptRoot)
$game='D:\Program Files (x86)\steam\steamapps\common\Nuclear Option'
$target=Join-Path $game 'BepInEx\plugins\H6JNukeMissile'
$project=(Resolve-Path unity3a).Path
Copy-Item flight-test/FlightModel.cs,flight-test/FreeFlight.cs,src/MountedGear.cs,src/AirframeRig.cs,src/VisualDamage.cs unity3a/Assets/ -Force
$proc=Start-Process -FilePath E:\Unity\2022.3.62f2\Editor\Unity.exe -ArgumentList @('-batchmode','-nographics','-quit','-projectPath',('"{0}"' -f $project),'-executeMethod','PilotCheck.Run','-logFile',('"{0}\pilot.log"' -f $project)) -WindowStyle Hidden -PassThru
$proc.WaitForExit()
if($proc.ExitCode -ne 0 -or @(Select-String -Path unity3a/pilot.log -Pattern '^PILOT neutral and disabled elevator OK').Count -ne 2){throw 'See unity3a/pilot.log'}
dotnet build flight-test/H6JMistel.csproj -c Release --nologo
if($LASTEXITCODE){throw 'Build failed'}
if(!$Deploy){return}
$stage='flight-test/bin/Release'
$dest=Join-Path $target 'H6JMistel.dll'
$temp="$dest.incoming"
$backup=New-Item -ItemType Directory -Path ("flight-test/backup-"+(Get-Date -Format yyyyMMdd-HHmmss))
Copy-Item -LiteralPath $dest -Destination $backup.FullName
if((Get-FileHash $dest).Hash -ne (Get-FileHash (Join-Path $backup.FullName 'H6JMistel.dll')).Hash){throw 'Backup mismatch'}
Copy-Item "$stage/H6JMistel.dll" -Destination $temp -Force
[IO.File]::Replace($temp,$dest,[NullString]::Value)
if((Get-FileHash $dest).Hash -ne (Get-FileHash "$stage/H6JMistel.dll").Hash){throw 'Deployment mismatch'}
Write-Output $backup.FullName
Get-FileHash $dest | ForEach-Object Hash
