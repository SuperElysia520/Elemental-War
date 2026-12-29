#Requires -Version 7.2
<#
.SYNOPSIS
用当前 Windows test 母包验证指定在线发布号。默认验证选版、资源、热更代码、视频画面及所有文件。
.DESCRIPTION
只读服务器，使用客户端正常独立缓存。-Cycles 增加 HUD、页面绑定和训练场回归。
-SoakMinutes 可启用持续登录驻留，至少 5 分钟才要求登录视频自然循环。
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)][ValidateRange(1,2147483647)][int]$ExpectedRelease,
    [switch]$Cycles,
    [ValidateRange(0,1440)][int]$SoakMinutes=0
)
$ErrorActionPreference='Stop'
$project=Split-Path -Parent $PSScriptRoot
$build=Join-Path $project 'Builds\FpsPatch'
$player=Join-Path $build 'Players\test'
$install=Join-Path $player 'NeverGiveUp_Data\StreamingAssets\FpsPatch'
$trust=Join-Path $install 'bootstrap.json'
$config=Get-Content $trust -Raw|ConvertFrom-Json
$id=$config.baseId
if($id -cnotmatch '^[a-f0-9]{32}$' -or ([uri]$config.endpoint).AbsolutePath -cne '/Windows/test'){
    throw '仅可使用 test 母包。'
}
$source=Join-Path $build "Windows\test\$id\$ExpectedRelease"
$report=Join-Path $build "Validation-Rainyun\$id\Player-$([DateTime]::UtcNow.ToString('yyyyMMdd-HHmmss'))"
& "$project\Server\PatchService\Deployment\Publish-Release.ps1" -Channel test -Source $source -Trust $trust -PatchRoot "$report\Preview" -WhatIf
$manifest=Get-Content "$source\version.json" -Raw|ConvertFrom-Json
if($manifest.release -ne $ExpectedRelease -or ($manifest.policy.json|ConvertFrom-Json).mode -ne 'normal'){
    throw '此脚本只验证指定正常发布版本，不处理维护或升级弹窗。'
}
$local=Join-Path ([Environment]::GetFolderPath('UserProfile')) 'AppData\LocalLow'
$cache=Join-Path $local "DefaultCompany\NeverGiveUp\FpsPatch\$id"
$logs=Join-Path $local "FPS-QA-$id\$([IO.Path]::GetFileName($report))"
$version="base=$id release=$ExpectedRelease content=$($manifest.resourceVersion) code=$($manifest.codeVersion) "
if((Test-Path $report) -or (Test-Path $logs)){throw '请使用独立日志目录。'}
[void][IO.Directory]::CreateDirectory($report)
[void][IO.Directory]::CreateDirectory($logs)

function Test-Player([string]$name,[string]$flags,[string]$pass,[int]$limit){
    if(Get-Process -Name NeverGiveUp -ErrorAction SilentlyContinue){throw '已有客户端在运行。'}
    $log="$logs\$name.log"
    $arguments="-batchmode -force-d3d11 -screen-width 1280 -screen-height 720 -fpsValidatePanels -logFile ""$log"" $flags"
    $p=Start-Process -FilePath "$player\NeverGiveUp.exe" -WindowStyle Hidden -WorkingDirectory $player -ArgumentList $arguments -PassThru
    $clock=[Diagnostics.Stopwatch]::StartNew()
    $nextSample=15
    $text=''
    try {
        do {
            Start-Sleep -Seconds 1
            if(!(Test-Path -LiteralPath $log)){continue}
            $text=Get-Content -LiteralPath $log -Raw
            if($text -match 'Exception:|Fatal Error|Crash!!!|更新不可用|更新视频加载失败|\[Login Video\] (Invalid|No active|Playback failed)'){
                throw "客户端报错，检查 $log"
            }
            $p.Refresh()
            if($name -eq 'login' -and $clock.Elapsed.TotalSeconds -ge $nextSample){
                [pscustomobject]@{seconds=[int]$clock.Elapsed.TotalSeconds;privateBytes=$p.PrivateMemorySize64;
                    workingSet=$p.WorkingSet64;cpuSeconds=[int]$p.TotalProcessorTime.TotalSeconds} |
                    Export-Csv "$report\memory.csv" -NoTypeInformation -Append
                $nextSample+=15
            }
            if($text -match $pass -and $text.Contains($version) -and ($name -ne 'login' -or $clock.Elapsed.TotalSeconds -ge $SoakMinutes*60)){
                break
            }
        }while(!$p.HasExited -and $clock.Elapsed.TotalSeconds -lt $limit)
        if(!$text -or !$text.Contains($version) -or $text -notmatch $pass -or
            $text -notmatch "selected=$ExpectedRelease .*offline=False" -or $text -notmatch 'panels=\d+' -or
            ($name -eq 'login' -and ($text -notmatch 'START 1920x1080 fps=60' -or $clock.Elapsed.TotalSeconds -lt $SoakMinutes*60))){
            throw "未通过 $name，检查 $log"
        }
        "$name PASS $version seconds=$([int]$clock.Elapsed.TotalSeconds)"|Tee-Object "$report\checks.txt" -Append
    } finally {
        # 场景探针会主动退出。进程发出退出信号后，Windows 仍可能短暂列出该进程。
        $ownedId=$p.Id
        if(!$p.WaitForExit(1000) -and (!$p.CloseMainWindow() -or !$p.WaitForExit(3000))){
            if(!$p.HasExited){$p.Kill()}
            $p.WaitForExit()
        }
        $p.Dispose()
        for($i=0;$i -lt 40 -and (Get-Process -Id $ownedId -ErrorAction SilentlyContinue);$i++){
            Start-Sleep -Milliseconds 250
        }
        if(Test-Path $log){Copy-Item $log $report}
    }
}

$saved=$env:FPS_ACCOUNT_CLIENT_URL
try{
    $env:FPS_ACCOUNT_CLIENT_URL='http://127.0.0.1:5097'
    $video=if($SoakMinutes -ge 5){'PASS naturalLoop=true'}else{'MOVING'}
    Test-Player 'login' '-fpsValidateLoginVideo' "\[Login Video\] $video" (180+$SoakMinutes*60)
    if($Cycles){
        Test-Player 'hud' '-fpsValidateScenes' 'PASS HUD .*x100, hits=10000' 240
        Test-Player 'screens' '-fpsValidateScreens' 'PASS inactive screen bindings x100 wardrobe/arsenal x50' 240
        Test-Player 'training' '-fpsValidateTraining -fpsTrainingCycles' 'PASS training x50' 720
    }
    $root=Join-Path $install 'base'
    if($ExpectedRelease -gt 1){
        if([int](Get-Content "$cache\active" -Raw) -ne $ExpectedRelease){throw '激活标记与预期不符。'}
        $root=Join-Path $cache $ExpectedRelease
    }
    $items=@('version.json','version.sig')+@($manifest.files.name)
    $checks=foreach($file in $items){
        $hash=(Get-FileHash -LiteralPath "$root\$file").Hash
        if($hash -cne (Get-FileHash -LiteralPath "$source\$file").Hash){throw "校验失败 $file"}
        "$hash  $file"
    }
    $checks|Set-Content "$report\files.sha256" -Encoding ascii
    "PASS $($items.Count) files $report"
}finally{ $env:FPS_ACCOUNT_CLIENT_URL=$saved }
