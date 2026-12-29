#Requires -Version 5.1
#Requires -RunAsAdministrator
[CmdletBinding(SupportsShouldProcess, DefaultParameterSetName='Trusted')]
param(
    [Parameter(Mandatory)][ipaddress]$PublicIp,
    [Parameter(Mandatory,ParameterSetName='Trusted')][ValidatePattern('^[0-9A-Fa-f]{40}$')][string]$CertificateThumbprint,
    [Parameter(Mandatory,ParameterSetName='Pinned')][switch]$CreatePinnedCertificate,
    [ValidateRange(1,64)][int]$MaxConnections=8,
    [ValidateRange(32,65536)][int]$KiBPerSecond=128,
    [switch]$OpenFirewall
)
$ErrorActionPreference='Stop'
$task='FPS-Patch-HTTPS'
$rule='FPS-Patch-HTTPS-9443'
$port=9443
$homeDir=Split-Path -Parent $PSScriptRoot
$binary=(Resolve-Path -LiteralPath (Join-Path $homeDir 'App\PatchService.exe')).Path
$content=Join-Path $homeDir 'Windows'
if ($homeDir -ne 'C:\FpsPatch' -or $binary -ne 'C:\FpsPatch\App\PatchService.exe') { throw 'Install in C:\FpsPatch only.' }
if ($PublicIp.AddressFamily -ne 'InterNetwork' -or [ipaddress]::IsLoopback($PublicIp) -or $PublicIp.Equals([ipaddress]::Any)) { throw 'Provide the public IPv4 address.' }
if (Get-NetTCPConnection -State Listen -LocalPort $port -ErrorAction SilentlyContinue) { throw 'TCP 9443 is occupied.' }
if (Get-ScheduledTask -TaskName $task -ErrorAction SilentlyContinue) { throw 'Patch task already registered.' }
if (Get-NetFirewallRule -Name $rule -ErrorAction SilentlyContinue) { throw 'Patch firewall rule already exists.' }
if (!$CreatePinnedCertificate) {
    $cert=Get-Item -LiteralPath "Cert:\LocalMachine\My\$CertificateThumbprint"
    if (!$cert.HasPrivateKey -or !$cert.Verify()) { throw 'A trusted machine TLS certificate with a private key is required.' }
}

function Grant-PatchRead([string]$Path, [switch]$Directory) {
    $item=Get-Item -LiteralPath $Path
    if ($item.Attributes -band [IO.FileAttributes]::ReparsePoint) { throw "Unexpected link: $Path" }
    $acl=Get-Acl -LiteralPath $Path
    $sid=New-Object Security.Principal.SecurityIdentifier('S-1-5-19')
    if($Directory){
        $ace=New-Object Security.AccessControl.FileSystemAccessRule($sid,'ReadAndExecute','ContainerInherit,ObjectInherit','None','Allow')
    } else {
        $ace=New-Object Security.AccessControl.FileSystemAccessRule($sid,'Read','Allow')
    }
    $acl.AddAccessRule($ace)
    Set-Acl -LiteralPath $Path -AclObject $acl
}

function Test-PatchHealth {
    $tcp=New-Object Net.Sockets.TcpClient
    try {
        $tcp.ReceiveTimeout=5000
        $tcp.SendTimeout=5000
        $tcp.Connect('127.0.0.1',$port)
        $tls=New-Object Net.Security.SslStream($tcp.GetStream(),$false,{
            param($sender,$leaf,$chain,$errors)
            if (!$leaf -or ($errors -ne 'None' -and (!$CreatePinnedCertificate -or $errors -ne 'RemoteCertificateChainErrors'))) { return $false }
            $sha=[Security.Cryptography.SHA256]::Create()
            try { return [BitConverter]::ToString($sha.ComputeHash($leaf.GetRawCertData())).Replace('-','') -ceq $pin }
            finally { $sha.Dispose() }
        })
        try {
            $tls.AuthenticateAsClient($PublicIp.ToString())
            $request=[Text.Encoding]::ASCII.GetBytes("GET /health HTTP/1.1`r`nHost: $PublicIp`:$port`r`nConnection: close`r`n`r`n")
            $tls.Write($request,0,$request.Length)
            $reader=New-Object IO.StreamReader($tls)
            $response=$reader.ReadToEnd()
            if ($response -notmatch '^HTTP/1\.1 200 ' -or $response -notmatch '"status":"ok"') { throw 'Patch health response failed.' }
        } finally { $tls.Dispose() }
    } finally { $tcp.Close() }
}

if (!$PSCmdlet.ShouldProcess("$homeDir on TCP $port","Install a LOCAL SERVICE patch task (firewall=$OpenFirewall, dedicated certificate=$CreatePinnedCertificate)")) {return}
New-Item -ItemType Directory -Path $content -Force | Out-Null
Grant-PatchRead (Split-Path $binary) -Directory
Grant-PatchRead $content -Directory
$registered=$false
$createdRule=$false
$newCert=$null
try {
    if ($CreatePinnedCertificate) {
        $parameters=@{
            Subject="CN=$PublicIp"
            FriendlyName='FPS-Patch-HTTPS-9443'
            CertStoreLocation='Cert:\LocalMachine\My'
            Type='SSLServerAuthentication'
            TextExtension=@("2.5.29.17={text}IPAddress=$PublicIp")
            KeyAlgorithm='RSA'
            KeyLength=2048
            KeyExportPolicy='NonExportable'
            Provider='Microsoft Software Key Storage Provider'
            HashAlgorithm='SHA256'
            NotAfter=(Get-Date).AddYears(2)
        }
        $newCert=New-SelfSignedCertificate @parameters
        $cert=$newCert
        $privateKey=[Security.Cryptography.X509Certificates.RSACertificateExtensions]::GetRSAPrivateKey($cert)
        try {
            $keyName=$privateKey.Key.UniqueName
            if (!$keyName) { throw 'Missing CNG key name.' }
            Grant-PatchRead (Join-Path $env:ProgramData "Microsoft\Crypto\Keys\$keyName")
        } finally { $privateKey.Dispose() }
    }
    $sha=[Security.Cryptography.SHA256]::Create()
    try { $pin=[BitConverter]::ToString($sha.ComputeHash($cert.RawData)).Replace('-','') }
    finally { $sha.Dispose() }
    $arguments="--PatchRoot $content --PatchPort $port --MaxConnections $MaxConnections --KiBPerSecond $KiBPerSecond --CertificateThumbprint $($cert.Thumbprint)"
    if ($CreatePinnedCertificate) { $arguments+=" --CertificateSha256 $pin" }
    $action=New-ScheduledTaskAction -Execute $binary -Argument $arguments -WorkingDirectory (Split-Path $binary)
    $principal=New-ScheduledTaskPrincipal -UserId 'S-1-5-19' -LogonType ServiceAccount
    $trigger=New-ScheduledTaskTrigger -AtStartup
    $settings=New-ScheduledTaskSettingsSet -ExecutionTimeLimit ([TimeSpan]::Zero) -RestartCount 3 -RestartInterval (New-TimeSpan -Minutes 1) -StartWhenAvailable -Priority 7
    Register-ScheduledTask -TaskName $task -Action $action -Trigger $trigger -Settings $settings -Principal $principal | Out-Null
    $registered=$true
    Start-ScheduledTask -TaskName $task
    for($i=0; $i -lt 15; $i++){
        Start-Sleep -Seconds 1
        $listener=Get-NetTCPConnection -LocalPort $port -State Listen -ErrorAction SilentlyContinue | Select-Object -First 1
        if ($listener) { break }
    }
    if (!$listener -or (Get-Process -Id $listener.OwningProcess).Path -ne $binary -or (Get-ScheduledTask -TaskName $task).State -ne 'Running'){
        throw "Patch startup failed. Task result: $((Get-ScheduledTaskInfo -TaskName $task).LastTaskResult)"
    }
    Test-PatchHealth
    if ($OpenFirewall) {
        New-NetFirewallRule -Name $rule -DisplayName $rule -Direction Inbound -Protocol TCP -LocalPort $port -Program $binary -Action Allow -Profile Any | Out-Null
        $createdRule=$true
        if ((Get-NetFirewallRule -Name $rule -PolicyStore ActiveStore).Enabled -ne 'True') {throw 'Firewall rule inactive.'}
    }
    [IO.File]::WriteAllBytes((Join-Path $homeDir 'patch-public.cer'),$cert.RawData)
    "TLS PASS $PublicIp TCP $port PID $($listener.OwningProcess) Firewall=$OpenFirewall"
    "SHA256 $pin"
    "Expires UTC $($cert.NotAfter.ToUniversalTime().ToString('s'))"
} catch {
    if ($createdRule) { Remove-NetFirewallRule -Name $rule }
    if ($registered) {
        Stop-ScheduledTask -TaskName $task
        Unregister-ScheduledTask -TaskName $task -Confirm:$false
    }
    if ($newCert) { Remove-Item -LiteralPath "Cert:\LocalMachine\My\$($newCert.Thumbprint)" -DeleteKey }
    throw
}
