#Requires -Version 7.2
<#
.SYNOPSIS
从 test 母包读取更新地址。仅发送签名清单和相对线上版本已变化的文件，不传私钥。
#>
[CmdletBinding()]
param(
    [ValidateSet('Status','Check','Publish')][string]$Mode='Status',
    [switch]$RequireSynced,
    [ValidateRange(1025,65535)][int]$LocalTestPort
)
$ErrorActionPreference='Stop'
[Console]::OutputEncoding=[Text.UTF8Encoding]::new($false)
$project=Split-Path -Parent $PSScriptRoot
$build=Join-Path $project 'Builds\FpsPatch'
$trust="$build\Players\test\NeverGiveUp_Data\StreamingAssets\FpsPatch\bootstrap.json"
$config=Get-Content -LiteralPath $trust -Raw|ConvertFrom-Json
$id=$config.baseId
$origin=([uri]$config.endpoint)
if($id -cnotmatch '^[0-9a-f]{32}$' -or $origin.Scheme -ne 'https' -or $origin.IsLoopback -or
    $origin.AbsolutePath.TrimEnd('/') -cne '/Windows/test' -or $origin.UserInfo -or $origin.Query -or $origin.Fragment){
    throw '仅支持指定的 HTTPS test 渠道。'
}
$hostUrl=if($LocalTestPort){"http://127.0.0.1:$LocalTestPort"}else{$origin.GetLeftPart([UriPartial]::Authority)}
$url="$hostUrl/Windows/test/$id"
$api="$hostUrl/_fps/publish/test"
$root="$build\Windows\test\$id"
$manifest=Get-Content -LiteralPath "$root\version.json" -Raw|ConvertFrom-Json
$release=[int]$manifest.release
$source="$root\$release"
if($manifest.baseId -cne $id -or $release -lt 1){throw '本地发布记录与母包不一致。'}
$handler=[Net.Http.SocketsHttpHandler]::new()
$handler.AllowAutoRedirect=$false
$handler.UseProxy=$false
$handler.ConnectTimeout=[TimeSpan]::FromSeconds(10)
$web=[Net.Http.HttpClient]::new($handler)
$web.Timeout=[TimeSpan]::FromSeconds(25)
$public=[Security.Cryptography.RSA]::Create()
$public.FromXmlString($config.publicKey)
$cert=$null

function Read-Online {
    $response=$web.GetAsync("$url/version.json").GetAwaiter().GetResult()
    try {
        if([int]$response.StatusCode -eq 404){return $null}
        [void]$response.EnsureSuccessStatusCode()
        $bytes=$response.Content.ReadAsByteArrayAsync().GetAwaiter().GetResult()
    }finally{$response.Dispose()}
    $sig=$web.GetByteArrayAsync("$url/version.sig").GetAwaiter().GetResult()
    if(!$public.VerifyData($bytes,$sig,[Security.Cryptography.HashAlgorithmName]::SHA256,[Security.Cryptography.RSASignaturePadding]::Pkcs1)){
        throw '线上索引验签失败，未继续投放。'
    }
    $data=[Text.Encoding]::UTF8.GetString($bytes)|ConvertFrom-Json
    if($data.baseId -cne $id -or $data.release -lt 1){throw '线上母包不符。'}
    $digest=[Convert]::ToHexString([Security.Cryptography.SHA256]::HashData($bytes))
    if($data.release -gt $release){throw "线上版本 $($data.release) 高于本机 $release，请先恢复匹配的构建归档。"}
    if((Get-FileHash -LiteralPath "$root\$($data.release)\version.json").Hash -cne $digest){
        throw '同一发布号存在不同的签名清单，已停止。'
    }
    return $data
}

function Send-Update($previous,$delta) {
    $keyPath=$env:FPS_PATCH_SIGNING_KEY
    if(!$keyPath){$keyPath=Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) 'FPS\PatchSigning\rainyun-test.xml'}
    $keyPath=(Resolve-Path -LiteralPath $keyPath).Path
    if($keyPath.StartsWith($project+'\',[StringComparison]::OrdinalIgnoreCase)){throw '签名私钥必须放在项目目录之外。'}
    $temp="$build\send-$([guid]::NewGuid().ToString('N')).tmp"
    $key=[Security.Cryptography.RSA]::Create()
    $request=[Net.Http.HttpRequestMessage]::new([Net.Http.HttpMethod]::Put,"$api/$id")
    $stream=[IO.FileStream]::new($temp,'CreateNew','ReadWrite','None',65536,'DeleteOnClose')
    try {
        $key.FromXmlString([IO.File]::ReadAllText($keyPath))
        if($key.ToXmlString($false) -cne $public.ToXmlString($false)){throw '请选择与当前 test 母包匹配的密钥。'}
        foreach($file in @('version.json','version.sig')+@($delta|ForEach-Object name)){
            $inputFile=[IO.File]::OpenRead("$source\$file")
            try{$inputFile.CopyTo($stream)}finally{$inputFile.Dispose()}
        }
        $stream.Position=0
        $size=(Get-Item "$source\version.json").Length
        $digest=(Get-FileHash "$source\version.json").Hash
        $timestamp=[DateTimeOffset]::UtcNow.ToUnixTimeSeconds()
        $proof=@('fps-test-push-v1',$id,$previous,$size,$digest,$stream.Length,$timestamp) -join [char]10
        $signature=$key.SignData([Text.Encoding]::ASCII.GetBytes($proof),[Security.Cryptography.HashAlgorithmName]::SHA256,
            [Security.Cryptography.RSASignaturePadding]::Pkcs1)
        $request.Headers.Add('X-Fps-Time',"$timestamp")
        $request.Headers.Add('X-Fps-Index-Size',"$size")
        $request.Headers.Add('X-Fps-Digest',$digest)
        $request.Headers.Add('X-Fps-Previous',"$previous")
        $request.Headers.Add('X-Fps-Proof',[Convert]::ToBase64String($signature))
        $request.Headers.ExpectContinue=$true
        $request.Content=[Net.Http.StreamContent]::new($stream)
        $request.Content.Headers.ContentLength=$stream.Length
        $upload=[Net.Http.HttpClient]::new($handler,$false)
        try {
            $upload.Timeout=[TimeSpan]::FromMinutes(30)
            $response=$upload.SendAsync($request).GetAwaiter().GetResult()
            try {
                if([int]$response.StatusCode -eq 409){throw '服务器正在发布或版本发生变化，请再次检查。'}
                if([int]$response.StatusCode -eq 507){throw '服务器剩余空间不足，已保留原版本。'}
                if([int]$response.StatusCode -eq 401){throw '上传未获授权，请检查签名密钥和系统时间。'}
                [void]$response.EnsureSuccessStatusCode()
                if($response.Content.ReadAsStringAsync().GetAwaiter().GetResult() -cne $digest){throw '服务器回执摘要不符。'}
            }finally{$response.Dispose()}
        }finally{$upload.Dispose()}
    }finally{$stream.Dispose();$request.Dispose();$key.Dispose()}
}

try {
    if(!$LocalTestPort -and $config.certificateSha256){
        $raw=[IO.File]::ReadAllBytes("$build\Rainyun\patch-public.cer")
        if([Convert]::ToHexString([Security.Cryptography.SHA256]::HashData($raw)) -cnotin @($config.certificateSha256,$config.nextCertificateSha256)){
            throw '本机公钥证书不匹配当前母包。'
        }
        $cert=[Security.Cryptography.X509Certificates.X509Certificate2]::new($raw)
        $policy=[Security.Cryptography.X509Certificates.X509ChainPolicy]::new()
        $policy.TrustMode='CustomRootTrust'
        [void]$policy.CustomTrustStore.Add($cert)
        $handler.SslOptions.CertificateChainPolicy=$policy
    }
    if($web.GetStringAsync($api).GetAwaiter().GetResult() -cne 'fps-test-push-v1'){throw '未找到 test 上传服务。'}
    $online=Read-Online
    $previous=[int]$online.release
    if($RequireSynced -and $previous -ne $release){throw "线上 $previous 与本机 $release 不一致，请先在高级工具重传已签发版本。"}
    if($Mode -eq 'Status'){
        "线上 $previous · 本机 $release · test · $hostUrl"
        return
    }
    foreach($name in 'version.json','version.sig'){
        if((Get-FileHash "$root\$name").Hash -cne (Get-FileHash "$source\$name").Hash){throw '本地索引不一致。'}
    }
    & "$project\Server\PatchService\Deployment\Publish-Release.ps1" -Channel test -Source $source -Trust $trust -PatchRoot "$build\InstallerCheck" -WhatIf | Out-Null
    $known=@{}
    foreach($file in $online.files){$known[$file.name]=$file.sha256}
    $changed=@($manifest.files|Where-Object {$known[$_.name] -cne $_.sha256})
    $bytes=[long](($changed|Measure-Object size -Sum).Sum)
    "test $id  线上 $previous → 本机 $release  资源 $($manifest.resourceVersion)  代码 $($manifest.codeVersion)  增量 $bytes 字节"
    if($Mode -eq 'Check'){return}
    if($previous -eq $release){'线上版本和本地签名清单一致，无需重复发布。';return}
    Send-Update $previous $changed
    $verified=Read-Online
    if($verified.release -ne $release){throw '在线复核未通过，请先查看服务器版本。'}
    "已发布并在线验签 test $release，变更 $($changed.Count) 个文件。"
} finally {
    $public.Dispose()
    $web.Dispose()
    if($cert){$cert.Dispose()}
}
