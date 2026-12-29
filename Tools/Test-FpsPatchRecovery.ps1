#Requires -Version 7.2
<#
.SYNOPSIS
在独立测试母包副本上运行真实 Windows 客户端故障回归。只监听本机，签名用每次临时生成的密钥。
.DESCRIPTION
要求本地有 test 的第 1 版和指定的后续签名版本。不会切换渠道或覆盖已安装的游戏。
可传入一个本机 1080p60 视频，验证签名视频的下载与播放。数据放在单独的随机母包 ID 中。
#>
[CmdletBinding()]
param(
    [ValidateRange(2,2147483646)][int]$UpdateRelease=2,
    [string]$LoginVideo,
    [ValidateRange(1025,65535)][int]$Port=18764
)
$ErrorActionPreference='Stop'
$project=Split-Path -Parent $PSScriptRoot
$build=Join-Path $project 'Builds\FpsPatch'
$player=Join-Path $build 'Players\test'
$content=Join-Path $player 'NeverGiveUp_Data\StreamingAssets\FpsPatch'
$trust=Join-Path $content 'bootstrap.json'
$config=Get-Content -LiteralPath $trust -Raw|ConvertFrom-Json
if($config.baseId -cnotmatch '^[a-f0-9]{32}$' -or ([uri]$config.endpoint).AbsolutePath -cne '/Windows/test'){
    throw '仅可使用 test 客户端。'
}
$source=Join-Path $build "Windows\test\$($config.baseId)"
$token=[guid]::NewGuid().ToString('N')
$folder=Join-Path $build "RecoveryTests\$token"
$work=Join-Path $folder 'Player'
$data=Join-Path $work 'RecoveryTest_Data'
$local=Join-Path ([Environment]::GetFolderPath('UserProfile')) 'AppData\LocalLow'
$cache=Join-Path $local "DefaultCompany\NeverGiveUp\FpsPatch\$token"
$logDir=Join-Path $local "FPS-QA-Recovery\$token"
$hostUrl="http://127.0.0.1:$Port"
if((Test-Path $folder) -or (Test-Path $cache) -or (Get-Process RecoveryTest -ErrorAction SilentlyContinue)){
    throw '请检查临时目录和已运行的验收进程。'
}
$publish=Join-Path $project 'Server\PatchService\Deployment\Publish-Release.ps1'
foreach($v in 1,$UpdateRelease){
    & $publish -Source "$source\$v" -Trust $trust -Channel test -PatchRoot "$folder\Preview" -WhatIf
}
$initial=Get-Content "$source\1\version.json" -Raw|ConvertFrom-Json
$next=Get-Content "$source\$UpdateRelease\version.json" -Raw|ConvertFrom-Json
if(($next.policy.json|ConvertFrom-Json).mode -ne 'normal'){throw '需选择常规内容版本。'}
$changed=@($next.files|Where-Object {
    $f=$_
    !($initial.files|Where-Object {$_.name -ceq $f.name -and $_.sha256 -ceq $f.sha256})
} | Sort-Object size -Descending)
if(!$changed.Count -or $changed[0].size -lt 1024){throw '所选版本缺少可供分段回归的更新文件。'}
$sample=$changed[0]
$half=[int][math]::Floor($sample.size/2)
$utf8=[Text.UTF8Encoding]::new($false)
function New-SignedIndex($manifest,[int]$release) {
    $manifest.baseId=$token
    $manifest.release=$release
    $policy=$manifest.policy.json|ConvertFrom-Json
    $policy.baseId=$token
    $policy.release=$release
    $manifest.policy.json=$policy|ConvertTo-Json -Compress
    $manifest.policy.signature=[Convert]::ToBase64String($key.SignData(
        $utf8.GetBytes($manifest.policy.json),[Security.Cryptography.HashAlgorithmName]::SHA256,
        [Security.Cryptography.RSASignaturePadding]::Pkcs1))
    $bytes=$utf8.GetBytes(($manifest|ConvertTo-Json -Compress -Depth 8))
    @{
        'version.json'=$bytes
        'version.sig'=$key.SignData($bytes,[Security.Cryptography.HashAlgorithmName]::SHA256,
            [Security.Cryptography.RSASignaturePadding]::Pkcs1)
    }
}

function Send-TestContent($context,$index,[string]$fault) {
    $reply=$context.Response
    $path=$context.Request.Url.AbsolutePath
    $prefix="/Windows/test/$token/"
    try{
        if(!$path.StartsWith($prefix,[StringComparison]::Ordinal)){ $reply.StatusCode=404;return }
        $relative=$path.Substring($prefix.Length)
        if($fault -eq 'unavailable'){ $reply.StatusCode=503;return }
        if($index.ContainsKey($relative)){
            $bytes=$index[$relative]
            if($fault -eq 'signature' -and $relative -eq 'version.sig'){
                $bytes=$bytes.Clone()
                $bytes[0]=$bytes[0] -bxor 1
            }
        }else{
            $parts=$relative.Split('/')
            if($parts.Length -ne 2 -or $parts[0] -ne "$($next.release)" -or $parts[1] -cnotin $next.files.name){
                $reply.StatusCode=404
                return
            }
            $name=$parts[1]
            $file=if($name -ceq 'LoginBackground.mp4' -and $LoginVideo){$LoginVideo}else{"$source\$UpdateRelease\$name"}
            $bytes=[IO.File]::ReadAllBytes($file)
            if($fault -eq 'payload' -and $name -ceq $sample.name){$bytes[0]=$bytes[0] -bxor 1}
        }
        $range=$context.Request.Headers['Range']
        $offset=0
        if($range){
            if($range -notmatch '^bytes=(\d+)-$' -or [long]$Matches[1] -ge $bytes.Length){$reply.StatusCode=416;return}
            $offset=[int]$Matches[1]
            $reply.StatusCode=206
            $reply.Headers['Content-Range']="bytes $offset-$($bytes.Length-1)/$($bytes.Length)"
        }
        $reply.ContentLength64=$bytes.Length-$offset
        "$fault $($reply.StatusCode) $relative $range" |Add-Content "$folder\requests.txt"
        $reply.OutputStream.Write($bytes,$offset,$bytes.Length-$offset)
    }finally{$reply.Close()}
}

function Test-Startup([string]$case,[int]$expected,[bool]$offline=$false){
    $log=Join-Path $logDir "$case.log"
    $process=Start-Process -FilePath "$work\RecoveryTest.exe" -WorkingDirectory $work -WindowStyle Hidden -PassThru -ArgumentList (
        "-batchmode -force-d3d11 -screen-width 1024 -screen-height 576 -fpsValidatePanels -fpsValidateLoginVideo -logFile ""$log""")
    $clock=[Diagnostics.Stopwatch]::StartNew()
    $deadline=if($case -eq 'video'){310}else{90}
    $video=if($case -eq 'video'){'PASS naturalLoop=true'}else{'MOVING'}
    $result=''
    try{
        while(!$process.HasExited -and $clock.Elapsed.TotalSeconds -lt $deadline){
            if($script:pending.Wait(150)){
                Send-TestContent $script:pending.Result $script:served $case
                $script:pending=$server.GetContextAsync()
                continue
            }
            if(!(Test-Path -LiteralPath $log)){continue}
            $result=Get-Content -LiteralPath $log -Raw
            if($result -match 'Fatal Error|Crash!!!|Exception:|更新视频加载失败|Playback failed'){throw "客户端异常 $log"}
            if($result -match "\[FPS Patch\] base=$token release=$expected " -and $result -match "\[Login Video\] $video"){break}
        }
        if($result -notmatch "\[FPS Patch\] selected=$expected .*offline=$offline" -or
            $result -notmatch "\[FPS Patch\] base=$token release=$expected " -or $result -notmatch "\[Login Video\] $video"){
            throw "$case 实际选版或视频不符，请检查 $log"
        }
        if($expected -gt 1 -and [int](Get-Content "$cache\active" -Raw) -ne $expected){throw '激活标记不符'}
        $diagnostic=switch($case){
            'signature' {'补丁签名无效'}
            'payload' {'下载文件校验失败'}
            'unavailable' {'503'}
            'interrupted' {'上次未完成加载'}
            'repair' {'缓存校验失败'}
        }
        if($diagnostic -and $result -notmatch $diagnostic){throw "$case 未出现预期诊断 $diagnostic"}
        "$case PASS release=$expected offline=$offline seconds=$([int]$clock.Elapsed.TotalSeconds)"|Tee-Object "$folder\checks.txt" -Append
    } finally {
        if(!$process.HasExited -and (!$process.CloseMainWindow() -or !$process.WaitForExit(2500))){
            $process.Kill()
            $process.WaitForExit()
        }
        if(Test-Path -LiteralPath $log){Copy-Item -LiteralPath $log -Destination $folder}
    }
}

$server=[Net.HttpListener]::new()
$server.Prefixes.Add("$hostUrl/")
$key=[Security.Cryptography.RSA]::Create(2048)
$savedAccount=$env:FPS_ACCOUNT_CLIENT_URL
try{
    $env:FPS_ACCOUNT_CLIENT_URL='http://127.0.0.1:5097'
    $server.Start()
    [void][IO.Directory]::CreateDirectory($work)
    [void][IO.Directory]::CreateDirectory($logDir)
    "独立回归目录 $folder"
    foreach($name in 'baselib.dll','GameAssembly.dll','UnityPlayer.dll','UnityCrashHandler64.exe'){
        Copy-Item -LiteralPath "$player\$name" -Destination $work
    }
    Copy-Item -LiteralPath "$player\NeverGiveUp.exe" -Destination "$work\RecoveryTest.exe"
    Copy-Item -LiteralPath "$player\NeverGiveUp_Data" -Destination $data -Recurse
    $clone="$data\StreamingAssets\FpsPatch"
    $config.endpoint="$hostUrl/Windows/test"
    $config.baseId=$token
    $config.publicKey=$key.ToXmlString($false)
    $config.certificateSha256=$config.nextCertificateSha256=$config.payloadSite=$config.upgradeSite=''
    $config | ConvertTo-Json -Depth 8 | Set-Content "$clone\bootstrap.json" -Encoding utf8NoBOM
    $baseline=New-SignedIndex $initial 1
    foreach($name in $baseline.Keys){[IO.File]::WriteAllBytes("$clone\base\$name",$baseline[$name])}
    $script:pending=$server.GetContextAsync()
    $script:served=New-SignedIndex $next $UpdateRelease
    Test-Startup 'signature' 1 $true
    Test-Startup 'payload' 1 $true
    if(Test-Path "$cache\active"){throw '错误文件已被激活'}
    $partial="$cache\$UpdateRelease\$($sample.name).part"
    $bytes=[IO.File]::ReadAllBytes("$source\$UpdateRelease\$($sample.name)")
    $prefix=[byte[]]::new($half)
    [Array]::Copy($bytes,$prefix,$half)
    [IO.File]::WriteAllBytes($partial,$prefix)
    Test-Startup 'resume' $UpdateRelease
    if((Test-Path $partial) -or !(Select-String -LiteralPath "$folder\requests.txt" -SimpleMatch "resume 206 $UpdateRelease/$($sample.name) bytes=$half-" -Quiet)){
        throw '没有从断点成功续传'
    }
    Test-Startup 'unavailable' $UpdateRelease $true
    $fresh=$UpdateRelease+1
    $script:served=New-SignedIndex $next $fresh
    [IO.File]::WriteAllText("$cache\trial",$fresh.ToString())
    Test-Startup 'interrupted' $UpdateRelease
    $fresh++
    $script:served=New-SignedIndex $next $fresh
    Test-Startup 'restart' $fresh
    $badFile=Join-Path "$cache\$fresh" $sample.name
    [IO.File]::WriteAllText($badFile,'damaged QA fixture')
    Test-Startup 'repair' $fresh
    if((Get-FileHash $badFile).Hash -cne (Get-FileHash "$source\$UpdateRelease\$($sample.name)").Hash){
        throw '已缓存文件未被修复'
    }
    if($LoginVideo){
        $LoginVideo=(Resolve-Path -LiteralPath $LoginVideo).Path
        $digest=[Convert]::ToBase64String([Convert]::FromHexString((Get-FileHash $LoginVideo).Hash))
        $next.files=@($next.files|Where-Object name -cne 'LoginBackground.mp4')+@(
            [ordered]@{name='LoginBackground.mp4';sha256=$digest;size=(Get-Item $LoginVideo).Length})
        $fresh++
        $script:served=New-SignedIndex $next $fresh
        Test-Startup 'video' $fresh
        if((Get-FileHash "$cache\$fresh\LoginBackground.mp4").Hash -cne (Get-FileHash $LoginVideo).Hash){
            throw '本地视频内容不匹配'
        }
    }
    "PASS test-only base $token" | Tee-Object "$folder\checks.txt" -Append
} finally {
    $env:FPS_ACCOUNT_CLIENT_URL=$savedAccount
    $key.Dispose()
    $server.Close()
}
