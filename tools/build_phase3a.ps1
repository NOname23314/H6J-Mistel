$ErrorActionPreference='Stop'
Set-Location (Split-Path $PSScriptRoot)
$project=(Resolve-Path unity3a).Path
Copy-Item src/ExitGate.cs,src/CarrierGuard.cs unity3a/Assets/Editor/ -Force
Copy-Item src/FreeFlight.cs,src/FlightModel.cs,src/MountedGear.cs,src/AirframeRig.cs,src/VisualDamage.cs unity3a/Assets/ -Force
Copy-Item assets/*.fbx unity3a/Assets/Models -Force
Copy-Item assets/textures/* unity3a/Assets/Models/textures -Force
$proc=Start-Process -FilePath E:\Unity\2022.3.62f2\Editor\Unity.exe -ArgumentList @('-batchmode','-nographics','-quit','-projectPath',('"{0}"' -f $project),'-executeMethod','Pack.Run','-logFile',('"{0}\pack.log"' -f $project)) -WindowStyle Hidden -PassThru
$proc.WaitForExit()
if($proc.ExitCode -ne 0){throw 'Unity packaging or verification failed. See unity3a/pack.log'}
Select-String -Path unity3a/pack.log -Pattern '^CHECK '
$target='D:\Program Files (x86)\steam\steamapps\common\Nuclear Option\BepInEx\plugins\H6JNukeMissile'
$stage=Join-Path $PWD 'src\obj\deploy'
dotnet build src/H6JMistel.csproj -c Release --nologo -o $stage
if($LASTEXITCODE){throw 'Build failed'}






New-Item -ItemType Directory -Force -Path $target | Out-Null
foreach($name in 'mistel3a','H6JMistel.dll'){
    $src=Join-Path $stage $name
    $dest=Join-Path $target $name
    $temp=Join-Path $target ($name+'.incoming')
    Copy-Item -LiteralPath $src -Destination $temp -Force
    if(Test-Path -LiteralPath $dest){[IO.File]::Replace($temp,$dest,[NullString]::Value)}
    else {Move-Item -LiteralPath $temp -Destination $dest}
    if((Get-FileHash $src).Hash -ne (Get-FileHash $dest).Hash){throw "Deployment mismatch for $name"}
    Write-Output "Deployed $name"
}

