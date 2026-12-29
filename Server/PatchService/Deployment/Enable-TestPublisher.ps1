# Run once from the protected deployment folder beside Release/. Windows Server PowerShell 5.1.
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$OldHash,
    [Parameter(Mandatory)][string]$NewHash,
    [Parameter(Mandatory)][string]$ConfigHash,
    [Parameter(Mandatory)][string]$Pin,
    [Parameter(Mandatory)][string]$PublicIp
)
$ErrorActionPreference='Stop'
$name='FPS-Patch-HTTPS'
$root='C:\FpsPatch'
$exe="$root\App\PatchService.exe"
$conf="$root\App\test-publisher.conf"
$store="$root\Windows\.published-test"
$task=Get-ScheduledTask -TaskName $name
if($task.State -ne 'Running' -or $task.Actions.Execute -ne $exe -or $task.Actions.Arguments -notmatch '--PatchPort 9443 ' -or
    $task.Principal.UserId -ne 'LOCAL SERVICE' -or $task.Actions.Arguments -notlike '*--PatchRoot C:\FpsPatch\Windows *'){
    throw 'Check the existing 9443 patch task.'
}
function Read-OtherListeners {
    $tcp=Get-NetTCPConnection -State Listen -LocalPort 8443,5080
    $udp=Get-NetUDPEndpoint -LocalPort ((7777..7786)+(48777..48786))
    @($tcp)+@($udp) | ForEach-Object {"$($_.LocalPort)/$($_.OwningProcess)"} | Sort-Object
}
function Get-PatchProcess {
    $port=Get-NetTCPConnection -State Listen -LocalPort 9443
    $p=Get-Process -Id $port.OwningProcess
    if($p.Path -ne $exe){throw 'Unexpected process on 9443.'}
    $p
}
function Assert-PatchHealth([string]$Path,[string]$Expected){
    $tcp=New-Object Net.Sockets.TcpClient
    try {
        $tcp.ReceiveTimeout=5000
        $tcp.SendTimeout=5000
        $tcp.Connect('127.0.0.1',9443)
        $tls=New-Object Net.Security.SslStream($tcp.GetStream(),$false,{
            param($sender,$leaf,$chain,$errors)
            if (!$leaf -or ($errors -ne 'None' -and $errors -ne 'RemoteCertificateChainErrors')) { return $false }
            $sha=[Security.Cryptography.SHA256]::Create()
            try {return [BitConverter]::ToString($sha.ComputeHash($leaf.GetRawCertData())).Replace('-','') -ceq $pin}
            finally {$sha.Dispose()}
        })
        try {
            $tls.AuthenticateAsClient($PublicIp)
            $request=[Text.Encoding]::ASCII.GetBytes("GET $Path HTTP/1.1`r`nHost: $PublicIp`:9443`r`nConnection: close`r`n`r`n")
            $tls.Write($request,0,$request.Length)
            $reader=New-Object IO.StreamReader($tls)
            $response=$reader.ReadToEnd()
            if ($response -notmatch '^HTTP/1\.1 200 ' -or !$response.Contains($Expected)) {throw "Invalid response $Path"}
        } finally {$tls.Dispose()}
    } finally {$tcp.Close()}
}
function Start-Patch {
    Start-ScheduledTask -TaskName $name
    for($i=0;$i -lt 24;$i++){
        Start-Sleep -Milliseconds 500
        if(Get-NetTCPConnection -State Listen -LocalPort 9443 -ErrorAction SilentlyContinue){break}
    }
    $running=Get-PatchProcess
    Assert-PatchHealth '/health' '"status":"ok"'
    "Patch PID $($running.Id) HTTPS OK"
}
$running=Get-PatchProcess
$others=@(Read-OtherListeners)
if($others.Count -ne 22 -or (Test-Path "$root\Windows\production") -or (Test-Path $conf) -or
    (Get-PSDrive C).Free -lt 3GB -or (Get-FileHash $exe).Hash -cne $OldHash){
    throw 'Existing state must be reviewed.'
}
if((Test-Path $store) -and (((Get-Item -LiteralPath $store).Attributes -band [IO.FileAttributes]::ReparsePoint) -or
    (Get-ChildItem -LiteralPath $store -Force))){throw 'Check the existing test store.'}
Assert-PatchHealth '/health' '"status":"ok"'
$backup="$root\HostBackup-$(Get-Date -Format yyyyMMddHHmmss)"
New-Item -ItemType Directory -Path $backup | Out-Null
Copy-Item -LiteralPath $exe -Destination "$backup\PatchService.exe"
Copy-Item -LiteralPath "$PSScriptRoot\Release\PatchService.exe" -Destination "$exe.incoming"
Copy-Item -LiteralPath "$PSScriptRoot\Release\test-publisher.conf" -Destination "$conf.incoming"
if((Get-FileHash "$exe.incoming").Hash -cne $NewHash -or (Get-FileHash "$conf.incoming").Hash -cne $ConfigHash -or
    (Get-FileHash "$backup\PatchService.exe").Hash -cne $OldHash){throw 'Deployment hash mismatch.'}
New-Item -ItemType Directory -Path $store -Force | Out-Null
$acl=Get-Acl -LiteralPath $store
$sid=New-Object System.Security.Principal.SecurityIdentifier('S-1-5-19')
$rule=New-Object System.Security.AccessControl.FileSystemAccessRule($sid,'Modify','ContainerInherit,ObjectInherit','None','Allow')
$acl.AddAccessRule($rule)
Set-Acl -LiteralPath $store -AclObject $acl
if(@(Get-NetTCPConnection -State Established -LocalPort 9443 -ErrorAction SilentlyContinue).Count){throw '9443 is busy.'}
try {
    Stop-ScheduledTask -TaskName $name
    if(!$running.WaitForExit(15000)){throw 'Patch task did not exit.'}
    [IO.File]::Replace("$exe.incoming",$exe,"$backup\replaced.exe")
    [IO.File]::Move("$conf.incoming",$conf)
    Start-Patch
    Assert-PatchHealth '/_fps/publish/test' 'fps-test-push-v1'
    if(Compare-Object $others @(Read-OtherListeners)){throw 'Other listener IDs changed.'}
    "Enabled test uploads only. 22 listeners unchanged. Backup $backup"
} catch {
    $failure=$_
    if((Get-ScheduledTask -TaskName $name).State -eq 'Running'){
        Stop-ScheduledTask -TaskName $name
        Start-Sleep -Seconds 2
    }
    if(Test-Path $conf){[IO.File]::Move($conf,"$backup\inactive.conf")}
    if((Get-FileHash $exe).Hash -ne $OldHash){[IO.File]::Replace("$backup\replaced.exe",$exe,"$backup\failed.exe")}
    Start-Patch
    throw $failure
}
