#Requires -Version 7.2
<#
.SYNOPSIS
检查本地渠道产物、客户端信任设置和安装器，不联网、不投放、不读取私钥。
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)][ValidateSet('test','production')][string]$Channel,
    [string]$PublicCertificate,
    [string]$ExpectedServerVersion
)
$ErrorActionPreference='Stop'
$Channel=$Channel.ToLowerInvariant()
$project=Split-Path -Parent $PSScriptRoot
$assets=Join-Path $project 'Builds/FpsPatch'
$player=Join-Path $assets "Players/$Channel"
$content=Join-Path $player 'NeverGiveUp_Data/StreamingAssets/FpsPatch'
$trust=Join-Path $content 'bootstrap.json'
if(!(Test-Path -LiteralPath $trust -PathType Leaf)){throw "缺少 $Channel 母包。未创建任何发布目录。"}
$cfg=Get-Content -LiteralPath $trust -Raw|ConvertFrom-Json
if($cfg.baseId -cnotmatch '^[0-9a-f]{32}$'){throw '母包标识无效'}
& "$PSScriptRoot/Build-FpsInstaller.ps1" -Channel $Channel -ValidateOnly
$id=$cfg.baseId
$history=Join-Path $assets "Windows/$Channel/$id"
$archive=Join-Path $assets "Archive/$id"
$current=Get-Content -LiteralPath "$history/version.json" -Raw|ConvertFrom-Json
if($current.baseId -cne $id -or $current.release -lt 1){throw '渠道清单不匹配'}
$source=Join-Path $history ([int]$current.release).ToString()
foreach($name in 'version.json','version.sig'){
    if((Get-FileHash -LiteralPath "$source/$name").Hash -cne (Get-FileHash -LiteralPath "$history/$name").Hash){
        throw "当前索引与签名发布目录不符 $name"
    }
}
& "$project/Server/PatchService/Deployment/Publish-Release.ps1" -Channel $Channel -Source $source -Trust $trust -PatchRoot "$assets/InstallerCheck" -WhatIf
foreach($name in 'client-contract.sha256','FPS.Contracts.dll','mscorlib.dll','resources.tsv',"resources-$($current.release).tsv"){
    if(!(Test-Path -LiteralPath "$archive/$name" -PathType Leaf)){throw "缺少母包归档 $name"}
}
if((Get-FileHash "$archive/mscorlib.dll").Hash -cne (Get-FileHash "$content/AOT/mscorlib.dll.bytes").Hash){throw 'AOT 元数据与母包不匹配'}
$setup=Join-Path $project "Builds/Installer/NeverGiveUp_$($Channel)_Setup_$($cfg.playerVersion).exe"
if((Get-FileHash -LiteralPath $setup).Hash -cne ((Get-Content -LiteralPath "$setup.sha256" -Raw) -split '\s+')[0]){throw '安装包摘要不符'}
$items=[System.Collections.Generic.List[string]]::new()
if(!$ExpectedServerVersion -or $ExpectedServerVersion -cne $cfg.playerVersion){$items.Add('请核对对战服和客户端的游戏版本')}
if($Channel -eq 'production'){
    $other=Join-Path $assets 'Players/test/NeverGiveUp_Data/StreamingAssets/FpsPatch/bootstrap.json'
    if(!(Test-Path -LiteralPath $other)){$items.Add('需保留测试公钥以核对渠道隔离')}
    elseif((Get-Content $other -Raw|ConvertFrom-Json).publicKey -ceq $cfg.publicKey){$items.Add('正式渠道不得复用测试密钥')}
}
if(!$cfg.upgradeSite){$items.Add('未指定整包下载站，请确认升级链接实测可用')}
if(!$cfg.payloadSite){Write-Warning '载荷仍走清单源。上线前确认带宽及限速。'}
if($cfg.certificateSha256){
    if(!$PublicCertificate){$PublicCertificate=Join-Path $assets 'Rainyun/patch-public.cer'}
    if((Get-FileHash -LiteralPath $PublicCertificate).Hash -cne $cfg.certificateSha256){throw '部署证书与母包指纹不符'}
    $cert=[Security.Cryptography.X509Certificates.X509Certificate2]::new([IO.File]::ReadAllBytes((Resolve-Path -LiteralPath $PublicCertificate).Path))
    try {
        if($cert.NotBefore -gt (Get-Date) -or $cert.NotAfter -le (Get-Date).AddDays(30)){$items.Add('证书尚未生效或距到期不足 30 天')}
        if($cfg.nextCertificateSha256 -and $cfg.nextCertificateSha256 -eq $cfg.certificateSha256){$items.Add('备用证书必须与当前证书不同')}
        if(!$cfg.nextCertificateSha256){$items.Add('固定证书尚未配置下一张指纹')}
    } finally { $cert.Dispose() }
}
foreach($binary in $setup,"$player/NeverGiveUp.exe"){
    if((Get-AuthenticodeSignature -LiteralPath $binary).Status -ne 'Valid'){$items.Add("需要有效的程序签名 $(Split-Path $binary -Leaf)")}
}
$items|ForEach-Object {Write-Warning $_}
if($Channel -eq 'production' -and $items.Count){throw '正式发布前置检查未通过'}
"Local verification $Channel $id release=$($current.release) review=$($items.Count). No deployment."
