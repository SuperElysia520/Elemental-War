#Requires -Version 7.2
[CmdletBinding(SupportsShouldProcess,ConfirmImpact='High')]
param(
    [ValidatePattern('^[0-9a-f]{32}$')][string]$CleanBaseId,
    [switch]$ExportLog
)
$ErrorActionPreference='Stop'
$project=Split-Path -Parent $PSScriptRoot
$player=Join-Path ([Environment]::GetFolderPath('UserProfile')) 'AppData\LocalLow\DefaultCompany\NeverGiveUp'
$cache=Join-Path $player 'FpsPatch'
$live=@(foreach($name in 'test','production'){
    $config=Join-Path $project "Builds/FpsPatch/Players/$name/NeverGiveUp_Data/StreamingAssets/FpsPatch/bootstrap.json"
    if(Test-Path -LiteralPath $config){(Get-Content -LiteralPath $config -Raw|ConvertFrom-Json).baseId}
})
if(!(Test-Path -LiteralPath $cache)){return}
foreach($dir in Get-ChildItem -LiteralPath $cache -Directory){
    if($dir.Name -cnotmatch '^[0-9a-f]{32}$' -or $dir.LinkType){continue}
    $files=@(Get-ChildItem -LiteralPath $dir.FullName -File -Recurse -Force)
    $active=Join-Path $dir.FullName 'active'
    [pscustomobject]@{
        BaseId=$dir.Name
        Current=$dir.Name -in $live
        Release=if(Test-Path -LiteralPath $active){Get-Content -LiteralPath $active -Raw}else{'builtin'}
        Bytes=[int64]($files|Measure-Object -Property Length -Sum).Sum
        Partial=@($files|Where-Object Extension -eq '.part').Count
    }
}
if($ExportLog){
    $log=Join-Path $player 'Player.log'
    $dest=Join-Path $project 'Logs'
    [IO.Directory]::CreateDirectory($dest)|Out-Null
    $file=Join-Path $dest ("FPS-ClientContent-"+(Get-Date -Format 'yyyyMMdd-HHmmss')+'.txt')
    Select-String -LiteralPath $log -Pattern '^\[FPS Patch\]|^更新不可用|^缓存校验失败|^清理旧补丁失败' |
        ForEach-Object Line | Set-Content -LiteralPath $file
    Write-Output $file
}
if(!$CleanBaseId){return}
if($CleanBaseId -in $live -or !$live.Count){throw '无法确认旧母包，或仍为当前构建。'}
if(Get-Process NeverGiveUp -ErrorAction SilentlyContinue){throw '请先退出客户端。'}
$target=Join-Path $cache $CleanBaseId
$root=Get-Item -LiteralPath $cache
$dir=Get-Item -LiteralPath $target
if($root.LinkType -or $dir.LinkType -or !$dir.PSIsContainer -or $dir.Parent.FullName -cne $root.FullName -or
    $dir.FullName -cne $target -or $dir.Name -cne $CleanBaseId){throw '不允许清理重定向目录。'}
if(Get-ChildItem -LiteralPath $target -Force -Recurse -Attributes ReparsePoint){throw '目录中存在链接。'}
if($PSCmdlet.ShouldProcess($target,'清理指定旧母包缓存及其断点文件')){
    Remove-Item -LiteralPath $dir.FullName -Force -Recurse
}
