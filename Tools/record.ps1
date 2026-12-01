$ErrorActionPreference='Stop'
$project=Split-Path $PSScriptRoot -Parent
$frames=Join-Path $project 'Recordings\frames'
New-Item -ItemType Directory -Path $frames -Force | Out-Null
$exe=Join-Path $project 'Builds\Windows\ForagingUniversity.exe'
$log=Join-Path $project 'Recordings\player.log'
$started=Get-Date
$job=Start-Process -FilePath $exe -ArgumentList @('-screen-fullscreen','0','-screen-width','1600','-screen-height','900','-verifyCapture',('"'+$frames+'"'),'-logFile',('"'+$log+'"')) -WindowStyle Normal -PassThru
Write-Output "Native game verification PID $($job.Id)"
$job.WaitForExit()
if($job.ExitCode -ne 0){throw "Native verification failed: $($job.ExitCode). See Recordings/player.log"}
$report=Get-Content -LiteralPath (Join-Path $frames 'native-verification.json') -Raw | ConvertFrom-Json
if((Get-Item -LiteralPath (Join-Path $frames 'native-verification.json')).LastWriteTime -lt $started){throw 'Native verification report is stale'}
if($report.frames -ne 1152){throw 'Native gameplay recording incomplete'}
$encoder=Join-Path (Split-Path $project -Parent) 'tools\video-encoder\imageio_ffmpeg\binaries\ffmpeg-win-x86_64-v9.0.2.exe'
& $encoder -hide_banner -loglevel warning -y -framerate 24 -i (Join-Path $frames '%05d.jpg') -an -c:v libx264 -preset fast -crf 19 -pix_fmt yuv420p -movflags +faststart (Join-Path $project 'Recordings\ForagingUniversity-Unity.mp4')
if($LASTEXITCODE -ne 0){throw 'Encoding failed'}
Copy-Item -LiteralPath (Join-Path $frames 'native-verification.json') -Destination (Join-Path $project 'Verification\native-verification.json') -Force
$release=@{exeSha256=(Get-FileHash -LiteralPath $exe -Algorithm SHA256).Hash;videoSha256=(Get-FileHash -LiteralPath (Join-Path $project 'Recordings\ForagingUniversity-Unity.mp4') -Algorithm SHA256).Hash;verifiedAt=(Get-Date).ToString('o')}
$release | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $project 'Verification\release.json') -Encoding UTF8
Write-Output 'Gameplay verification and MP4 ready'
