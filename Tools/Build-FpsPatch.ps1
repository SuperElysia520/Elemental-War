[CmdletBinding()]
param(
    [ValidateSet('Client','Server','Patch','Verify','Resources','Test','Generate','Preview','Rollback','Report','Policy','CheckTest','PushTest','RevertTest','SetupTest','VerifyPlayerTest')]
    [string]$Task = 'Client',
    [string]$Editor,
    [string]$Endpoint,
    [ValidatePattern('^[A-Fa-f0-9]{64}$')][string]$CertificateSha256,
    [ValidateSet('local','test','production')][string]$Channel='local',
    [int]$RollbackTo,
    [ValidateSet('auto','resources','code')][string]$Kind='auto',
    [ValidateSet('normal','optional','required','maintenance')][string]$Mode,
    [string]$Message,
    [string]$UpgradeUrl,
    [string]$UpgradeSite,
    [string]$PayloadSite,
    [ValidatePattern('^[A-Fa-f0-9]{64}$')][string]$NextCertificateSha256,
    [string]$SigningKey
)
$ErrorActionPreference = 'Stop'
$project = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$version = ((Get-Content -LiteralPath "$project\ProjectSettings\ProjectVersion.txt" -First 1) -split ' ')[1]
if (!$Editor) {
    $installed = unity editors path $version --format json | ConvertFrom-Json
    if (!$installed.success) { throw "找不到 Unity $version，请用 -Editor 指定 Unity.exe。" }
    $Editor = Join-Path $installed.data.path 'Editor\Unity.exe'
}
if (!(Test-Path -LiteralPath $Editor -PathType Leaf)) { throw "找不到 $Editor" }
$methods = @{
    Client='PvpDedicatedServerBuilder.BuildWindowsClient'
    Server='PvpDedicatedServerBuilder.BuildWindowsServer'
    Resources='FpsPatchAssets.BuildResources'
    Patch='FpsPatchPublisher.BuildUpdate'
    Verify='FpsPatchPublisher.ValidateRelease'
    Test='FpsPatchValidation.Run'
    Generate='FpsPatchEnvironment.Generate'
    Report='FpsPatchAssets.Report'
    Policy='FpsPatchPublisher.PublishPolicy'
    Preview='FpsPatchPublisher.Preview'
    CheckTest='FpsTestWorkflow.Check'
    PushTest='FpsTestWorkflow.Publish'
    RevertTest='FpsTestWorkflow.Rollback'
    SetupTest='FpsTestWorkflow.Package'
    VerifyPlayerTest='FpsTestWorkflow.VerifyPlayer'
    Rollback='FpsPatchPublisher.Rollback'
}
$previousShell=$env:FPS_PWSH_PATH
$testWorkflow=$Task -in 'CheckTest','PushTest','RevertTest','SetupTest','VerifyPlayerTest'
if($testWorkflow -and $Channel -ne 'test'){throw '一键发布工具仅支持 -Channel test。'}
$log = Join-Path $project "Logs\FPS-$Task.log"
New-Item -ItemType Directory -Force -Path "$project\Logs" | Out-Null
$delivery=@{FPS_PATCH_MODE=$Mode;FPS_PATCH_MESSAGE=$Message;FPS_PATCH_UPGRADE_URL=$UpgradeUrl;FPS_PATCH_KIND=$Kind
    FPS_PATCH_NEXT_PIN=$NextCertificateSha256;FPS_PATCH_CDN=$PayloadSite;FPS_PATCH_UPGRADE_SITE=$UpgradeSite}
if($Task -eq 'Policy' -and !$Mode){throw '策略发布需要指定 -Mode'}
$oldDelivery=@{}
$drive = $null
$oldEndpoint = $env:FPS_PATCH_ENDPOINT
$oldCertificate = $env:FPS_PATCH_CERTIFICATE_SHA256
$oldKey = $env:FPS_PATCH_SIGNING_KEY
$oldChannel=$env:FPS_PATCH_CHANNEL
$oldRollback=$env:FPS_PATCH_ROLLBACK
$oldTemp = $env:TEMP
$oldTmp = $env:TMP
try {
    if($testWorkflow){$env:FPS_PWSH_PATH=(Get-Process -Id $PID).Path}
    $env:FPS_PATCH_CHANNEL=$Channel.ToLowerInvariant()
    if($Task -eq 'Rollback' -and $RollbackTo -lt 1){ throw '需要指定 -RollbackTo 旧版发布号。' }
    $env:FPS_PATCH_ROLLBACK="$RollbackTo"
    if ($Endpoint) { $env:FPS_PATCH_ENDPOINT=$Endpoint }
    if ($CertificateSha256) { $env:FPS_PATCH_CERTIFICATE_SHA256=$CertificateSha256 }
    if ($Channel -eq 'local' -and $Task -eq 'Client' -and ($Endpoint -or $oldEndpoint)) {
        throw '使用远端地址时请选择 -Channel test 或 production。'
    }
    if ($SigningKey) { $env:FPS_PATCH_SIGNING_KEY=(Resolve-Path -LiteralPath $SigningKey).Path }
    # 部分 Mono 版本在 Linker 回调解析中文路径会失败。仅为这个批处理进程准备英文路径。
    if ($project -match '[^\x00-\x7F]') {
        $letter = 90..68 | ForEach-Object { [char]$_ } | Where-Object { !(Test-Path ("${_}:\")) } | Select-Object -First 1
        if (!$letter) { throw '没有可用于临时映射的盘符。' }
        $candidate = "${letter}:"
        subst.exe $candidate (Split-Path -Parent $project)
        if ($LASTEXITCODE -ne 0) { throw '创建临时路径失败。' }
        $drive = $candidate
        $project = "$drive\$(Split-Path -Leaf $project)"
    }
    $env:TEMP = Join-Path $project 'Library\FpsPatch\NativeTemp'
    $env:TMP = $env:TEMP
    New-Item -ItemType Directory -Path $env:TEMP -Force | Out-Null
    $method = $methods[$Task]
    $subtarget = if ($Task -eq 'Server') { 'Server' } else { 'Player' }
    $arguments = "-batchmode -quit -nographics -standaloneBuildSubtarget $subtarget -projectPath `"$project`" -executeMethod $method -logFile `"$log`""
    foreach($name in $delivery.Keys){
        $oldDelivery[$name]=[Environment]::GetEnvironmentVariable($name)
        [Environment]::SetEnvironmentVariable($name,$delivery[$name])
    }
    $process = Start-Process -FilePath $Editor -ArgumentList $arguments -WindowStyle Hidden -PassThru
    $process.WaitForExit()
    if ($process.ExitCode -ne 0) { throw "Unity 任务 $Task 失败，日志 $log" }
    Write-Output "$Task 完成。日志 $log"
}
finally {
    foreach($name in $oldDelivery.Keys){[Environment]::SetEnvironmentVariable($name,$oldDelivery[$name])}
    $env:TEMP=$oldTemp
    $env:TMP=$oldTmp
    if ($drive) { subst.exe $drive /D }
    $env:FPS_PWSH_PATH=$previousShell
    $env:FPS_PATCH_ENDPOINT=$oldEndpoint
    $env:FPS_PATCH_CERTIFICATE_SHA256=$oldCertificate
    $env:FPS_PATCH_SIGNING_KEY=$oldKey
    $env:FPS_PATCH_CHANNEL=$oldChannel
    $env:FPS_PATCH_ROLLBACK=$oldRollback
}
