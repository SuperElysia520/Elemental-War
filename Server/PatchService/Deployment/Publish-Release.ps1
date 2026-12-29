#Requires -Version 5.1
[CmdletBinding(SupportsShouldProcess)]
param(
    [Parameter(Mandatory)][ValidateSet('local','test','production')][string]$Channel,
    [Parameter(Mandatory)][string]$Source,
    [Parameter(Mandatory)][string]$Trust,
    [Parameter(Mandatory)][string]$PatchRoot,
    [int]$ConfirmRelease,
    [string]$ExpectedServerVersion,
    [string]$PublicCertificate
)
$ErrorActionPreference='Stop'
$Channel=$Channel.ToLowerInvariant()
$config=Get-Content -Raw -LiteralPath $Trust | ConvertFrom-Json
$id=$config.baseId
if ($id -cnotmatch '^[0-9a-f]{32}$') { throw 'Invalid base ID.' }
$uri=[uri]$config.endpoint
if ($Channel -eq 'local') {
    if (!$uri.IsLoopback) { throw 'Local endpoint required.' }
} elseif ($uri.Scheme -ne 'https' -or $uri.AbsolutePath.TrimEnd('/') -cne "/Windows/$Channel" -or $uri.IsLoopback) {
    throw 'Wrong endpoint for channel.'
}
$key=[Security.Cryptography.RSA]::Create()
$key.FromXmlString($config.publicKey)
if ($key.KeySize -lt 2048) {throw 'Invalid signing key.'}
function Read-VerifiedIndex([string]$Folder) {
    $json=[IO.File]::ReadAllBytes((Join-Path $Folder 'version.json'))
    $signature=[IO.File]::ReadAllBytes((Join-Path $Folder 'version.sig'))
    if (!$key.VerifyData($json,$signature,[Security.Cryptography.HashAlgorithmName]::SHA256,[Security.Cryptography.RSASignaturePadding]::Pkcs1)) {throw 'Bad signature.'}
    $index=[Text.Encoding]::UTF8.GetString($json) | ConvertFrom-Json
    if ($index.baseId -cne $id -or $index.release -lt 1 -or !$index.files -or $index.files.name -cnotcontains 'FPS.HotUpdate.dll.bytes') {throw 'Incompatible release.'}
    return $index
}
function Test-ReleaseContent([string]$Folder) {
    $signed=Read-VerifiedIndex $Folder
    if ($signed.release -ne $release -or (Get-FileHash -LiteralPath (Join-Path $Folder 'version.json')).Hash -ne $digest) { throw 'Index mismatch.' }
    foreach($entry in $signed.files) {
        if (($entry.name -cne 'LoginBackground.mp4' -and $entry.name -cnotmatch '^[a-zA-Z0-9_-][a-zA-Z0-9_.-]*\.(bundle|bytes|json|version|hash)$') -or $entry.name -eq 'version.json') {throw 'Invalid file name.'}
        $path=Join-Path $Folder $entry.name
        $item=Get-Item -LiteralPath $path
        $expected=[BitConverter]::ToString([Convert]::FromBase64String($entry.sha256)).Replace('-','')
        if ($item.LinkType -or $item.Length -ne $entry.size -or (Get-FileHash -LiteralPath $path).Hash -ne $expected) {
            throw "Invalid content $path"
        }
    }
}
$Source=(Resolve-Path -LiteralPath $Source).Path
$PatchRoot=$ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($PatchRoot)
$index=Read-VerifiedIndex $Source
$release=[int]$index.release
$digest=(Get-FileHash -LiteralPath (Join-Path $Source 'version.json')).Hash
Test-ReleaseContent $Source
$base=Join-Path $PatchRoot "$Channel/$id"
$pointer=Join-Path $base 'current'
$target=Join-Path $base "$release"
$old=if(Test-Path -LiteralPath $pointer){[int](Get-Content -Raw -LiteralPath $pointer)}else{0}
if($old -gt $release){ throw 'Publish a signed higher release to roll back.' }
Write-Output "$Channel $id $old -> $release  resources=$($index.resourceVersion) code=$($index.codeVersion)"
if (!$PSCmdlet.ShouldProcess($base,"Activate release $release")) {return}
if ($Channel -eq 'production'){
    if ($ConfirmRelease -ne $release){throw 'Production requires -ConfirmRelease matching the signed release.'}
    # 在与签名母包、安装器同机的发布端检查。隔离的分发服务器只需要提供挂载目录。
    $project=[IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..\..\..'))
    $gate=Join-Path $project 'Tools\Test-FpsReleaseReadiness.ps1'
    if (!(Test-Path -LiteralPath $gate) -or $PSVersionTable.PSVersion -lt [version]'7.2'){
        throw 'Use the build workstation and PowerShell 7.2 or newer for production readiness checks.'
    }
    $expected=Join-Path $project "Builds\FpsPatch\Windows\production\$id\$release\version.json"
    $anchor=Join-Path $project 'Builds\FpsPatch\Players\production\NeverGiveUp_Data\StreamingAssets\FpsPatch\bootstrap.json'
    if ((Get-FileHash -LiteralPath $expected).Hash -cne (Get-FileHash -LiteralPath (Join-Path $Source 'version.json')).Hash -or
        (Get-FileHash -LiteralPath $anchor).Hash -cne (Get-FileHash -LiteralPath $Trust).Hash) {
        throw 'Release or trust does not match the local production artifacts.'
    }
    & $gate -Channel production -ExpectedServerVersion $ExpectedServerVersion -PublicCertificate $PublicCertificate
}
New-Item -ItemType Directory -Path $base -Force | Out-Null
$lock=[IO.File]::Open((Join-Path $base '.publish.lock'),'OpenOrCreate','ReadWrite','None')
try {
    if ((Test-Path -LiteralPath $pointer) -and [int](Get-Content -Raw -LiteralPath $pointer) -gt $release) { throw 'Newer release already active.' }
    if (!(Test-Path -LiteralPath $target)) {
        $stage=Join-Path $base ('.staging-'+[Guid]::NewGuid().ToString('N'))
        New-Item -ItemType Directory -Path $stage | Out-Null
        foreach($name in @('version.json','version.sig') + $index.files.name){
            Copy-Item -LiteralPath (Join-Path $Source $name) -Destination $stage
        }
        Test-ReleaseContent $stage
        [IO.Directory]::Move($stage,$target)
    }
    Test-ReleaseContent $target
    $next=Join-Path $base 'current.new'
    [IO.File]::WriteAllText($next,"$release")
    if(Test-Path -LiteralPath $pointer){ [IO.File]::Replace($next,$pointer,[NullString]::Value) }
    else{ [IO.File]::Move($next,$pointer) }
    Write-Output "Active release $release"
} finally {
    $lock.Dispose()
    $key.Dispose()
}
