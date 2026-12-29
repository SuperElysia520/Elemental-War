#Requires -Version 7.2
[CmdletBinding()]
param([int]$Port=18763)
$ErrorActionPreference='Stop'
$project=Split-Path -Parent $PSScriptRoot
$hostExe=Join-Path $project 'Builds/FpsPatch/Rainyun/Native/App/PatchService.exe'
$path=Join-Path $project ('tmp/FpsPatchValidation/'+[guid]::NewGuid().ToString('N'))
$trust=Join-Path $project 'Builds/RainyunTrial/ClientIL2CPP/NeverGiveUp_Data/StreamingAssets/FpsPatch/bootstrap.json'
$id=(Get-Content -LiteralPath $trust -Raw | ConvertFrom-Json).baseId
$publish=Join-Path $project 'Server/PatchService/Deployment/Publish-Release.ps1'
$client=Join-Path $project 'Builds/FpsPatch/Windows'
$release=(Get-Content -Raw -LiteralPath "$client/$id/version.json" | ConvertFrom-Json).release
$source="$client/$id/$release"
& "$PSScriptRoot/Publish-FpsPatch.ps1" -Channel local -PatchRoot $path
$folder=Join-Path $path "local/$id"
$bad=Join-Path $path 'mutated'
Copy-Item -LiteralPath $source -Destination $bad -Recurse
Add-Content -LiteralPath "$bad/FPS.HotUpdate.dll.bytes" -Encoding ascii -Value "invalid"
$rejected=$false
try { & $publish -Channel local -Source $bad -Trust $trust -PatchRoot $path }
catch { if ($_.Exception.Message -notmatch '^Invalid content') {throw}; $rejected=$true }
if(!$rejected -or (Get-Content -LiteralPath "$folder/current" -Raw) -ne "$release"){ throw 'Damaged payload accepted.' }
$server=Start-Process -WindowStyle Hidden -FilePath $hostExe -ArgumentList "--PatchRoot ""$path"" --LocalTest true --PatchPort $Port" -PassThru -RedirectStandardOutput "$path/access.log" -RedirectStandardError "$path/error.log"
try {
    Start-Sleep -Seconds 3
    if($server.HasExited){throw 'Failed to start loopback service.'}
    $url="http://127.0.0.1:$Port/$id"
    if((Invoke-RestMethod "http://127.0.0.1:$Port/health").status -ne 'ok'){throw 'Health check failed.'}
    $index=Invoke-WebRequest "$url/version.json" -TimeoutSec 15
    if ($index.Headers['Cache-Control'] -notcontains 'no-store'){throw 'Index must not be cached.'}
    $payload=Invoke-WebRequest "$url/$release/FPS.HotUpdate.dll.bytes" -Headers @{Range='bytes=16-63'}
    if ($payload.StatusCode -ne 206 -or $payload.RawContentLength -ne 48){throw 'Range request failed.'}
    $expected=[IO.File]::ReadAllBytes("$source/FPS.HotUpdate.dll.bytes")
    if([Convert]::ToHexString($expected[16..63]) -ne [Convert]::ToHexString($payload.Content)){throw 'Incorrect partial content.'}
    $bundle=Get-ChildItem -LiteralPath $source -Filter '*.bundle' -File | Sort-Object Length -Descending | Select-Object -First 1
    if ($bundle.Length -ge 262144) {
        $http=[Net.Http.HttpClient]::new()
        $http.Timeout=[TimeSpan]::FromSeconds(12)
        $sha=[Security.Cryptography.SHA256]::Create()
        try {
            $timer=[Diagnostics.Stopwatch]::StartNew()
            $requests=foreach($offset in 0,131072){
                $request=[Net.Http.HttpRequestMessage]::new([Net.Http.HttpMethod]::Get,"$url/$release/$($bundle.Name)")
                $request.Headers.Range=[Net.Http.Headers.RangeHeaderValue]::new($offset,$offset+131071)
                $http.SendAsync($request)
            }
            $original=[IO.File]::ReadAllBytes($bundle.FullName)
            foreach($i in 0,1){
                $part=$requests[$i].GetAwaiter().GetResult()
                $bytes=$part.Content.ReadAsByteArrayAsync().GetAwaiter().GetResult()
                $digest=[Security.Cryptography.SHA256]::HashData($bytes)
                $expected=$sha.ComputeHash($original,131072*$i,131072)
                $part.RequestMessage.Dispose()
                $part.Dispose()
                if([int]$part.StatusCode -ne 206 -or [Convert]::ToHexString($digest) -ne [Convert]::ToHexString($expected)){
                    throw "Incorrect concurrent range $i"
                }
            }
            if ($timer.Elapsed.TotalSeconds -lt 1.7){ throw "Aggregate bandwidth check failed: $($timer.Elapsed)" }
            Write-Output "Two concurrent 128 KiB ranges transferred in $($timer.Elapsed.TotalSeconds) s."
        } finally { $sha.Dispose(); $http.Dispose() }
    }
    foreach($name in @('current','bootstrap.json','../health.txt',"$release/local-test-rsa2048.xml")){
        if((Invoke-WebRequest "$url/$name" -SkipHttpErrorCheck).StatusCode -ne 404){throw "Unexpected access $name"}
    }
    if((Invoke-WebRequest "$url/version.json" -Method Post -SkipHttpErrorCheck).StatusCode -ne 405){throw 'Unexpected write method.'}
    Write-Output 'PASS verified staging, corrupt upload rejection, no-store, byte range, file allowlist, read-only endpoints.'
} finally {
    if(!$server.HasExited){$server.Kill(); $server.WaitForExit()}
}
