$ErrorActionPreference='Stop'
. "$PSScriptRoot/../Env.ps1"
$registry=& "$PlayerRelease/Emerald.Cli.exe" actions list --json|ConvertFrom-Json
if($registry.status -ne 'completed'){throw 'No action registry'}
$registry|ConvertTo-Json -Depth 16|Set-Content docs/actions.v1.json
$peers=Get-Content artifacts/results/UIA.json -Raw|ConvertFrom-Json
$cli=(Get-Content artifacts/results/Cli.json -Raw|ConvertFrom-Json).requests
$mcp=(Get-Content artifacts/results/Mcp.json -Raw|ConvertFrom-Json).requests
$operations=foreach($op in $registry.result){
 $exact=@($peers|Where-Object Id -eq $op.id)
 $area,$verb=$op.id.Split('.')
 $cliHits=@($cli|Where-Object{$_[0] -eq $op.id -and !$_.Item(1)}).Count
 $mcpHits=@($mcp|Where-Object{$_[0] -eq $op.id -and !$_.Item(1)}).Count
 [pscustomobject]@{Action=$op.id;Scope=$op.scope;CLI="$area $verb";MCP=$op.tool;CLIObserved=$cliHits;MCPObserved=$mcpHits;ExactAutomationId=($exact.Count -gt 0);Description=$op.description}
}
$operations|Export-Csv artifacts/results/actions.csv
$packages=foreach($project in 'Player','Cli','Core','Mcp'){
 $lock=Get-Content "$project/packages.lock.json" -Raw|ConvertFrom-Json
 foreach($framework in $lock.dependencies.PSObject.Properties){
  foreach($lib in $framework.Value.PSObject.Properties){
   if(!$lib.Value.resolved){continue}
   $id=$lib.Name.ToLower()
   $version=$lib.Value.resolved
   $spec=".packages/$id/$version/$id.nuspec"
   $metadata=if(Test-Path $spec){([xml](Get-Content $spec -Raw)).package.metadata}
   [pscustomobject]@{Project=$project;Package=$lib.Name;Version=$version;License=$metadata.license.InnerText;ProjectUrl=$metadata.projectUrl;NugetHash=$lib.Value.contentHash}
  }
 }
}
$packages|Sort-Object Project,Package -Unique|Export-Csv artifacts/results/packages.csv
