#Requires -Version 7.2
[CmdletBinding(SupportsShouldProcess)]
param(
    [Parameter(Mandatory)][ValidateSet('local','test','production')][string]$Channel,
    [Parameter(Mandatory)][string]$PatchRoot,
    [int]$ConfirmRelease,
    [string]$ExpectedServerVersion,
    [string]$PublicCertificate,
    [switch]$VerifyOnline
)
$ErrorActionPreference='Stop'
$project=Split-Path -Parent $PSScriptRoot
$Channel=$Channel.ToLowerInvariant()
$player=if($Channel -eq 'local'){ 'Builds/RainyunTrial/ClientIL2CPP' } else { "Builds/FpsPatch/Players/$Channel" }
$trust=Join-Path $project "$player/NeverGiveUp_Data/StreamingAssets/FpsPatch/bootstrap.json"
$config=Get-Content -Raw -LiteralPath $trust | ConvertFrom-Json
$windows=Join-Path $project 'Builds/FpsPatch/Windows'
if($Channel -ne 'local'){ $windows=Join-Path $windows $Channel }
$folder=Join-Path $windows $config.baseId
$index=Get-Content -LiteralPath (Join-Path $folder 'version.json') -Raw | ConvertFrom-Json
$release=[int]$index.release
$source=Join-Path $folder "$release"
$script=Join-Path $project 'Server/PatchService/Deployment/Publish-Release.ps1'
& $script -Channel $Channel -Source $source -Trust $trust -PatchRoot $PatchRoot -ConfirmRelease $ConfirmRelease -ExpectedServerVersion $ExpectedServerVersion -PublicCertificate $PublicCertificate -WhatIf:$WhatIfPreference
if($WhatIfPreference -or !$VerifyOnline){ return }
$url=$config.endpoint.TrimEnd('/')+'/'+$config.baseId
if($Channel -ne 'local' -and ([uri]$url).Scheme -ne 'https'){ throw 'HTTPS required.' }
$checks=@('version.json','version.sig') + @($index.files | ForEach-Object { "$release/$($_.name)" })
$handler=[Net.Http.SocketsHttpHandler]::new()
$handler.AllowAutoRedirect=$false
$client=[Net.Http.HttpClient]::new($handler)
$client.Timeout=[TimeSpan]::FromSeconds(120)
$cert=$null
try {
    if ($config.certificateSha256) {
        if (!$PublicCertificate){$PublicCertificate=Join-Path $project 'Builds/FpsPatch/Rainyun/patch-public.cer'}
        $raw=[IO.File]::ReadAllBytes((Resolve-Path -LiteralPath $PublicCertificate).Path)
        if ([Convert]::ToHexString([Security.Cryptography.SHA256]::HashData($raw)) -ne $config.certificateSha256) {
            throw 'The supplied TLS certificate does not match the client pin.'
        }
        $cert=[Security.Cryptography.X509Certificates.X509Certificate2]::new($raw)
        $policy=[Security.Cryptography.X509Certificates.X509ChainPolicy]::new()
        $policy.TrustMode='CustomRootTrust'
        $null=$policy.CustomTrustStore.Add($cert)
        $handler.SslOptions.CertificateChainPolicy=$policy
    }
    foreach($file in $checks){
        $bytes=$client.GetByteArrayAsync("$url/$file").GetAwaiter().GetResult()
        $expected=(Get-FileHash -LiteralPath (Join-Path $source (Split-Path $file -Leaf))).Hash
        $actual=[Convert]::ToHexString([Security.Cryptography.SHA256]::HashData($bytes))
        if ($actual -ne $expected) { throw "Remote content mismatch $file" }
    }
} finally {
    $client.Dispose()
    if ($cert) { $cert.Dispose() }
}
Write-Output "Verified $($checks.Count) files at $url"
