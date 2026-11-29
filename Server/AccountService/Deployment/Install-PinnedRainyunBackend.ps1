#Requires -Version 5.1
#Requires -PSEdition Desktop
#Requires -RunAsAdministrator
param(
    [string]$PublicIp = '',
    [ValidateRange(1024, 65535)][int]$HttpsPort = 8443,
    [ValidateRange(1, 24535)][int]$MatchStartPort = 7777,
    [ValidateRange(1, 20)][int]$MatchServerCount = 10,
    [string]$InstallDirectory = 'C:\FpsAccount\App',
    [string]$StateDirectory = 'C:\FpsAccount\State',
    [string]$PackageDirectory = ''
)
$ErrorActionPreference = 'Stop'

if ([string]::IsNullOrWhiteSpace($PackageDirectory)) {
    if (Test-Path -LiteralPath (Join-Path $PSScriptRoot 'AccountService.dll') -PathType Leaf) {
        $PackageDirectory = $PSScriptRoot
    }
    else {
        $PackageDirectory = Split-Path -Parent $PSScriptRoot
    }
}

function Get-CheckedPath([string]$Root, [string]$Relative) {
    $base = [IO.Path]::GetFullPath($Root).TrimEnd('\', '/')
    $cleanRel = $Relative.Replace('/', '\').TrimStart('\')
    $result = [IO.Path]::GetFullPath((Join-Path $base $cleanRel))
    if (-not $result.StartsWith($base + '\', [StringComparison]::OrdinalIgnoreCase)) {
        throw ('Invalid package path: ' + $Relative)
    }
    return $result
}

function Protect-RestrictedDirectory([string]$Path) {
    New-Item -ItemType Directory -Force -Path $Path | Out-Null
    $acl = New-Object Security.AccessControl.DirectorySecurity
    $acl.SetAccessRuleProtection($true, $false)
    foreach ($sidValue in @([Security.Principal.WindowsIdentity]::GetCurrent().User.Value, 'S-1-5-18', 'S-1-5-32-544')) {
        $sid = New-Object Security.Principal.SecurityIdentifier($sidValue)
        $acl.AddAccessRule((New-Object Security.AccessControl.FileSystemAccessRule($sid, 'FullControl', 'ContainerInherit,ObjectInherit', 'None', 'Allow')))
    }
    Set-Acl -LiteralPath $Path -AclObject $acl
}

function Test-LocalPinnedTls([int]$Port, [string]$ExpectedPin) {
    $tcp = New-Object System.Net.Sockets.TcpClient
    try {
        $tcp.Connect('127.0.0.1', $Port)
        $matched = $false
        $ssl = New-Object System.Net.Security.SslStream($tcp.GetStream(), $false, {
            param($s, $cert, $chain, $err)
            if ($null -eq $cert) { return $false }
            $sha = [System.Security.Cryptography.SHA256]::Create()
            try {
                $actual = [BitConverter]::ToString($sha.ComputeHash($cert.GetRawCertData())).Replace('-', '')
                return [string]::Equals($actual, $ExpectedPin, [StringComparison]::OrdinalIgnoreCase)
            }
            finally { $sha.Dispose() }
        })
        $ssl.AuthenticateAsClient('127.0.0.1')
        $req = [System.Text.Encoding]::ASCII.GetBytes("GET /health HTTP/1.1`r`nHost: 127.0.0.1:$Port`r`nConnection: close`r`n`r`n")
        $ssl.Write($req, 0, $req.Length)
        $reader = New-Object System.IO.StreamReader($ssl)
        $resp = $reader.ReadToEnd()
        return ($resp -match '"status"\s*:\s*"ok"')
    }
    finally {
        $tcp.Close()
    }
}

if ($HttpsPort -eq 5080) { throw 'HttpsPort 不能使用内部回环端口 5080。' }
$package = (Resolve-Path -LiteralPath $PackageDirectory).Path.TrimEnd('\', '/')
$manifestPath = Join-Path $package 'package-manifest.json'
if (Test-Path -LiteralPath $manifestPath -PathType Leaf) {
    $parsedManifest = Get-Content -Raw -Encoding UTF8 -LiteralPath $manifestPath | ConvertFrom-Json
    $manifest = @($parsedManifest)
    foreach ($file in $manifest) {
        $relPath = [string]$file.path
        if ($relPath -eq 'Deployment/Install-PinnedRainyunBackend.ps1' -or $relPath -eq 'Deployment/Install-PinnedRainyunBackend.cmd' -or $relPath -eq 'Install-PinnedRainyunBackend.cmd') {
            continue
        }
        $source = Get-CheckedPath $package $relPath
        if (-not (Test-Path -LiteralPath $source -PathType Leaf) -or (Get-FileHash -LiteralPath $source -Algorithm SHA256).Hash.ToLowerInvariant() -ne ([string]$file.sha256).ToLowerInvariant()) {
            throw ('Package checksum failed: ' + $relPath)
        }
    }
}

$install = [IO.Path]::GetFullPath($InstallDirectory).TrimEnd('\', '/')
$state = [IO.Path]::GetFullPath($StateDirectory).TrimEnd('\', '/')
foreach ($pair in @(@($install, $package), @($install, $state), @($package, $state))) {
    if ($pair[0].Equals($pair[1], [StringComparison]::OrdinalIgnoreCase) -or
        $pair[0].StartsWith($pair[1] + '\', [StringComparison]::OrdinalIgnoreCase) -or
        $pair[1].StartsWith($pair[0] + '\', [StringComparison]::OrdinalIgnoreCase)) {
        throw 'InstallDirectory、StateDirectory 与解压上传目录必须彼此独立，不能互相嵌套。'
    }
}

$deployConfigPath = Join-Path $state 'pinned-deployment.json'
if (Test-Path -LiteralPath $deployConfigPath -PathType Leaf) {
    $existingDeploy = Get-Content -Raw -Encoding UTF8 -LiteralPath $deployConfigPath | ConvertFrom-Json
    if ([string]::IsNullOrWhiteSpace($PublicIp)) { $PublicIp = [string]$existingDeploy.publicIp }
}
if ([string]::IsNullOrWhiteSpace($PublicIp)) {
    $PublicIp = (Read-Host '请输入这台雨云服务器的公网 IPv4 地址（若使用雨云 NAT 映射，填客户端实际连接的公网 IP）').Trim()
}
$ip = $null
if (-not [Net.IPAddress]::TryParse($PublicIp, [ref]$ip) -or $ip.AddressFamily -ne [Net.Sockets.AddressFamily]::InterNetwork -or [Net.IPAddress]::IsLoopback($ip) -or $ip.Equals([Net.IPAddress]::Any)) {
    throw '请输入有效的公网 IPv4 地址。'
}

foreach ($legacyTaskName in @('FPS-AccountService', 'FPS-UgsPvpBridge')) {
    $t = Get-ScheduledTask -TaskName $legacyTaskName -ErrorAction SilentlyContinue
    if ($null -ne $t) {
        Stop-ScheduledTask -TaskName $legacyTaskName -ErrorAction SilentlyContinue
        if ($legacyTaskName -eq 'FPS-UgsPvpBridge') {
            Disable-ScheduledTask -TaskName $legacyTaskName -ErrorAction SilentlyContinue | Out-Null
        }
    }
}
Get-Process -Name 'AccountService' -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
Start-Sleep -Seconds 2

Protect-RestrictedDirectory $state
New-Item -ItemType Directory -Force -Path (Join-Path $state 'data') | Out-Null
New-Item -ItemType Directory -Force -Path (Join-Path $state 'tls') | Out-Null

$backupRoot = Join-Path (Split-Path -Parent $state) ('FpsAccountBackups\' + (Get-Date -Format 'yyyyMMdd-HHmmss'))
Protect-RestrictedDirectory $backupRoot
if (Test-Path -LiteralPath (Join-Path $state 'data\accounts.json')) {
    Copy-Item -LiteralPath (Join-Path $state 'data\accounts.json') -Destination (Join-Path $backupRoot 'accounts.json') -Force
}

New-Item -ItemType Directory -Force -Path $install | Out-Null
foreach ($item in Get-ChildItem -LiteralPath $package -File -Recurse) {
    $relative = $item.FullName.Substring($package.Length + 1)
    if ($relative -match '\.(pdb|log|pid)$') { continue }
    $dest = Get-CheckedPath $install $relative
    New-Item -ItemType Directory -Force -Path ([IO.Path]::GetDirectoryName($dest)) | Out-Null
    Copy-Item -LiteralPath $item.FullName -Destination $dest -Force
}

$exePath = Join-Path $install 'AccountService.exe'
$dllPath = Join-Path $install 'AccountService.dll'
if (-not (Test-Path -LiteralPath $exePath) -and -not (Test-Path -LiteralPath $dllPath)) {
    throw '解压目录未找到 AccountService.exe，请确认已完整解压压缩包。'
}

$stdoutLog = Join-Path $state 'service-stdout.log'
$stderrLog = Join-Path $state 'service-stderr.log'
$runnerPath = Join-Path $state 'run-pinned-account-service.ps1'
$utf8Bom = New-Object Text.UTF8Encoding($true)
$utf8NoBom = New-Object Text.UTF8Encoding($false)
$runnerScript = @"
`$ErrorActionPreference = 'Stop'
`$env:ASPNETCORE_ENVIRONMENT = 'Production'
Remove-Item Env:FPS_UGS_PVP_CONFIG -ErrorAction SilentlyContinue
`$exe = '$($exePath.Replace("'", "''"))'
`$dll = '$($dllPath.Replace("'", "''"))'
`$argsList = @(
    '--contentRoot', '$($install.Replace("'", "''"))',
    '--AccountStorePath=$(Join-Path $state 'data\accounts.json')',
    '--PinnedHttps:PublicIp=$($ip.ToString())',
    '--PinnedHttps:Port=$HttpsPort',
    '--PvpMatchmaking:ServerAddress=$($ip.ToString())',
    '--PvpMatchmaking:StartPort=$MatchStartPort',
    '--PvpMatchmaking:ServerCount=$MatchServerCount'
)
if (Test-Path -LiteralPath `$exe) { & `$exe @argsList 1>> '$($stdoutLog.Replace("'", "''"))' 2>> '$($stderrLog.Replace("'", "''"))' }
else { & dotnet `$dll @argsList 1>> '$($stdoutLog.Replace("'", "''"))' 2>> '$($stderrLog.Replace("'", "''"))' }
exit `$LASTEXITCODE
"@
[IO.File]::WriteAllText($runnerPath, $runnerScript, $utf8Bom)

$taskName = 'FPS-AccountService'
$action = New-ScheduledTaskAction -Execute 'powershell.exe' -Argument ('-NoProfile -ExecutionPolicy Bypass -File "' + $runnerPath + '"') -WorkingDirectory $install
$trigger = New-ScheduledTaskTrigger -AtStartup
$settings = New-ScheduledTaskSettingsSet -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries -StartWhenAvailable -RestartCount 3 -RestartInterval (New-TimeSpan -Minutes 1) -ExecutionTimeLimit ([TimeSpan]::Zero)
Register-ScheduledTask -TaskName $taskName -Action $action -Trigger $trigger -Settings $settings -User 'SYSTEM' -RunLevel Highest -Force | Out-Null

Start-ScheduledTask -TaskName $taskName

$pinFile = Join-Path $state 'tls\certificate-pin.json'
$ready = $false
$pinInfo = $null
for ($i = 0; $i -lt 50; $i++) {
    Start-Sleep -Milliseconds 400
    try {
        $health = Invoke-RestMethod -Uri 'http://127.0.0.1:5080/health' -TimeoutSec 3
        if ($health.status -eq 'ok' -and $health.service -eq 'fps-account' -and (Test-Path -LiteralPath $pinFile)) {
            $pinInfo = Get-Content -Raw -Encoding UTF8 -LiteralPath $pinFile | ConvertFrom-Json
            if (Test-LocalPinnedTls $HttpsPort ([string]$pinInfo.certificateSha256)) {
                $ready = $true
                break
            }
        }
    } catch { }
}
if (-not $ready) {
    $errTail = if (Test-Path -LiteralPath $stderrLog) { (Get-Content -LiteralPath $stderrLog -Tail 15) -join "`n" } else { '' }
    throw ('AccountService 或 HTTPS 握手未能在预期时间内就绪（端口 ' + $HttpsPort + '）。日志：' + $errTail)
}

$deployMeta = [ordered]@{
    mode = 'PinnedBareIpHttps'
    publicIp = $ip.ToString()
    httpsPort = $HttpsPort
    publicUrl = $pinInfo.publicUrl
    certificateSha256 = $pinInfo.certificateSha256
    installDirectory = $install
    stateDirectory = $state
    updatedUtc = [DateTime]::UtcNow.ToString('o')
}
[IO.File]::WriteAllText($deployConfigPath, ($deployMeta | ConvertTo-Json -Depth 4), $utf8NoBom)

Write-Host ''
Write-Host '============================================================' -ForegroundColor Green
Write-Host '  雨云自建账号与大厅后端部署成功（本机 HTTPS 握手已验证通过）' -ForegroundColor Green
Write-Host '============================================================' -ForegroundColor Green
Write-Host ('1. Unity 服务器 HTTPS 地址 : ' + $pinInfo.publicUrl) -ForegroundColor Yellow
Write-Host ('2. 证书 SHA-256 指纹 (64位) : ' + $pinInfo.certificateSha256) -ForegroundColor Yellow
Write-Host ('3. 证书到期时间 (5年免续期) : ' + $pinInfo.expiresUtc)
Write-Host ('4. 账号与存档持久化目录     : ' + $state)
Write-Host ('5. 同机专服内网回环地址     : http://127.0.0.1:5080（无需放行公网）')
Write-Host ''
Write-Host ('请在雨云安全组与 Windows Defender 防火墙放行：TCP ' + $HttpsPort + '，以及专服 UDP ' + $MatchStartPort + '-' + ($MatchStartPort + $MatchServerCount - 1) + ' 和 UDP ' + ($MatchStartPort + 41000) + '-' + ($MatchStartPort + 41000 + $MatchServerCount - 1) + '（无需开放 80/443）。') -ForegroundColor Cyan
