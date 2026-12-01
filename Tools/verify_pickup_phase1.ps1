param([switch]$Build)
$ErrorActionPreference='Stop'
$pickupProject=Split-Path $PSScriptRoot -Parent
$pickupEditor=Join-Path (Split-Path $pickupProject -Parent) 'tools/Unity-6000.3.29f1/Editor/Unity.exe'
if($Build){
    $pickupBuild=Start-Process -FilePath $pickupEditor -ArgumentList @('-batchmode','-quit','-projectPath',('"'+$pickupProject+'"'),'-executeMethod','PickupDemoBuilder.Build','-logFile',('"'+$pickupProject+'\pickup-build.log"')) -WindowStyle Hidden -PassThru
    $pickupBuild.WaitForExit()
    if($pickupBuild.ExitCode -ne 0){throw 'Pickup Demo build failed. See pickup-build.log'}
}
$pickupFrames=Join-Path $pickupProject 'Recordings/PickupDemoPhase1'
New-Item -ItemType Directory -Path $pickupFrames -Force | Out-Null
$pickupStarted=Get-Date
# This is an interactive game verification. Keep its window visible so Windows renders its framebuffer.
$pickupRun=Start-Process -FilePath (Join-Path $pickupProject 'Builds/Windows/ForagingUniversity.exe') -ArgumentList @('-screen-fullscreen','0','-screen-width','1280','-screen-height','720','-verifyPickup',('"'+$pickupFrames+'"'),'-logFile',('"'+$pickupProject+'\Recordings\pickup-phase1-player.log"')) -PassThru
$pickupRun.WaitForExit()
if($pickupRun.ExitCode -ne 0){throw 'Native pickup checks failed. See Recordings/PickupDemoPhase1/verification.json'}
$pickupReportPath=Join-Path $pickupFrames 'verification.json'
if((Get-Item -LiteralPath $pickupReportPath).LastWriteTime -lt $pickupStarted){throw 'Stale native report'}
$pickupReport=Get-Content -LiteralPath $pickupReportPath -Raw | ConvertFrom-Json
if(!$pickupReport.passed -or $pickupReport.frames -ne 624){throw 'Incomplete phase one verification'}
$pickupEncoder=Join-Path (Split-Path $pickupProject -Parent) 'tools/video-encoder/imageio_ffmpeg/binaries/ffmpeg-win-x86_64-v9.0.2.exe'
& $pickupEncoder -hide_banner -loglevel warning -y -framerate 24 -i (Join-Path $pickupFrames '%05d.jpg') -frames:v 624 -an -c:v libx264 -preset fast -crf 19 -pix_fmt yuv420p -movflags +faststart (Join-Path $pickupProject 'Recordings/PickupDemo-Phase1.mp4')
if($LASTEXITCODE -ne 0){throw 'Video encoding failed'}
Write-Output 'Phase one native checks and 26-second actual-player recording complete.'
