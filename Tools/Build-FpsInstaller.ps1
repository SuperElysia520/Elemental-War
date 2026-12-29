#Requires -Version 7.2
[CmdletBinding()]
param(
    [Parameter(Mandatory)][ValidateSet('test','production')][string]$Channel,
    [string]$Compiler,
    [switch]$ReuseTestBase,
    [switch]$ValidateOnly
)
$ErrorActionPreference='Stop'
$project=Split-Path -Parent $PSScriptRoot
$Channel=$Channel.ToLowerInvariant()
if($ReuseTestBase -and $Channel -ne 'test'){throw 'Only test can repackage an existing base.'}
$player=Join-Path $project "Builds/FpsPatch/Players/$Channel"
$folder=Join-Path $player 'NeverGiveUp_Data/StreamingAssets/FpsPatch'
$trust=Join-Path $folder 'bootstrap.json'
$cfg=Get-Content $trust -Raw|ConvertFrom-Json
$target=[uri]$cfg.endpoint
if($target.Scheme -ne 'https' -or $target.IsLoopback -or $target.AbsolutePath.TrimEnd('/') -cne "/Windows/$Channel"){
    throw "Invalid endpoint for $Channel"
}
foreach($file in 'NeverGiveUp.exe','UnityPlayer.dll','GameAssembly.dll','NeverGiveUp_Data/StreamingAssets/FpsPatch/AOT/mscorlib.dll.bytes'){
    if(!(Test-Path -LiteralPath "$player/$file" -PathType Leaf)){throw "Missing $file"}
}
$version=((Select-String -LiteralPath "$project/ProjectSettings/ProjectSettings.asset" -Pattern '^  bundleVersion: (.+)$').Matches[0].Groups[1].Value).Trim()
if($cfg.playerVersion -cne $version){throw 'Player version differs from the project.'}
$other=if($Channel -eq 'test'){'production'}else{'test'}
$otherConfig="$project/Builds/FpsPatch/Players/$other/NeverGiveUp_Data/StreamingAssets/FpsPatch/bootstrap.json"
if(Test-Path $otherConfig){
    $alternate=Get-Content $otherConfig -Raw|ConvertFrom-Json
    if($cfg.publicKey -ceq $alternate.publicKey -or $cfg.baseId -ceq $alternate.baseId){throw 'Channels must be isolated.'}
}
& "$project/Server/PatchService/Deployment/Publish-Release.ps1" -Channel $Channel -Source "$folder/base" -Trust $trust -PatchRoot "$project/Builds/FpsPatch/InstallerCheck" -WhatIf
if($ValidateOnly){return}
if(!$Compiler){$Compiler=(Get-Command ISCC.exe -ErrorAction Stop).Source}
$options=@("/DPatchChannel=$Channel")
if($ReuseTestBase){$options+='/DReuseTestBase=1'}
& $Compiler @options "$project/Installer/FPS.iss"
if($LASTEXITCODE -ne 0){throw 'Inno Setup failed.'}
$exe = Join-Path $project "Builds/Installer/NeverGiveUp_$($Channel)_Setup_$($cfg.playerVersion).exe"
"$((Get-FileHash -LiteralPath $exe).Hash)  $(Split-Path $exe -Leaf)" | Set-Content -LiteralPath "$exe.sha256" -Encoding ascii
