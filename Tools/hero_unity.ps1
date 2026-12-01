param([ValidateSet('HeroAuthor.Create','HeroBuild.Install','HeroBuild.Build','HeroBuild.Validate')][string]$Method='HeroAuthor.Create',[string]$LogName='hero-author.log')
$ErrorActionPreference='Stop'
$project=Split-Path $PSScriptRoot -Parent
$editor=Join-Path (Split-Path $project -Parent) 'tools\Unity-6000.3.29f1\Editor\Unity.exe'
$job=Start-Process -FilePath $editor -ArgumentList @('-batchmode','-quit','-projectPath',('"'+$project+'"'),'-executeMethod',$Method,'-logFile',('"'+(Join-Path $project $LogName)+'"')) -WindowStyle Hidden -PassThru
Write-Output "Unity PID $($job.Id): $Method";$job.WaitForExit();Write-Output "Exit code $($job.ExitCode)";exit $job.ExitCode
