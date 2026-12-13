param([string]$Configuration='Release',[switch]$Offline)
. "$PSScriptRoot/Env.ps1"
if(!$Offline){ Invoke-PlayerDotnet restore Emerald.slnx --locked-mode '-p:SelfContained=true' }
Invoke-PlayerDotnet build Emerald.slnx -c $Configuration --no-restore --verbosity minimal '-m:1'
