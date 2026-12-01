param([ValidateSet('CampusBuilder.Generate','CampusBuilder.Prepare','CampusBuilder.Bake','CampusBuilder.Build','RushVerification.Verify')][string]$Method='CampusBuilder.Prepare',[string]$LogName='prepare.log')
$ErrorActionPreference='Stop'
$project=Split-Path $PSScriptRoot -Parent
$editor=Join-Path (Split-Path $project -Parent) 'tools\Unity-6000.3.29f1\Editor\Unity.exe'
$log=Join-Path $project $LogName
$job=Start-Process -FilePath $editor -ArgumentList @('-batchmode','-quit','-projectPath',('"'+$project+'"'),'-executeMethod',$Method,'-logFile',('"'+$log+'"')) -WindowStyle Hidden -PassThru
Write-Output "Unity PID $($job.Id) - $Method"
$job.WaitForExit();Write-Output "Unity exit code: $($job.ExitCode)";exit $job.ExitCode
