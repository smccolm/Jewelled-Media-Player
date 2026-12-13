$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
# Keep a running portable player intact when publishing a newer version.
$PlayerVersion=([xml](Get-Content -Raw -LiteralPath "$PSScriptRoot/Directory.Build.props")).Project.PropertyGroup.Version
$PlayerRelease="artifacts/Release-$PlayerVersion"
$env:DOTNET_CLI_TELEMETRY_OPTOUT='1'
$env:DOTNET_NOLOGO='1'
$env:DOTNET_CLI_HOME=Join-Path $PSScriptRoot '.tools/home'
$env:DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE='true'
if(Test-Path .tools/dotnet/dotnet.exe){
 $env:DOTNET_ROOT=(Resolve-Path .tools/dotnet).Path
 $env:Path="$env:DOTNET_ROOT;$env:Path"
}
function Invoke-PlayerDotnet {
 & dotnet @args
 if($LASTEXITCODE){throw "dotnet failed with code $LASTEXITCODE"}
}
