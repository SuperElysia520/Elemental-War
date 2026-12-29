#Requires -Version 7.2
[CmdletBinding()]
param()
$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
$service=Join-Path $root 'Server/PatchService'
$target=Join-Path $root 'Builds/FpsPatch/Rainyun'
$stage=Join-Path $root ('Builds/FpsPatch/Archive/Host-'+[guid]::NewGuid().ToString('N'))
dotnet publish "$service/PatchService.csproj" -c Release -r win-x64 --self-contained true `
    -p:DebugType=None -p:DebugSymbols=false -o $stage --configfile "$service/NuGet.Config"
if($LASTEXITCODE -ne 0){throw 'Patch service build failed.'}
if (!(Test-Path -LiteralPath "$stage/PatchService.exe") -or (Test-Path -LiteralPath "$stage/PatchService.dll")){
    throw 'Native AOT output required.'
}
$package="$target/Native"
New-Item -ItemType Directory "$package/App","$package/Deployment" -Force | Out-Null
Copy-Item -LiteralPath "$stage/PatchService.exe" -Destination "$package/App/PatchService.exe" -Force
$files=@('App/PatchService.exe')
foreach($name in 'Install-RainyunPatch.ps1','Publish-Release.ps1'){
    Copy-Item -LiteralPath "$service/Deployment/$name" -Destination "$package/Deployment/$name" -Force
    $files+="Deployment/$name"
}
Copy-Item -LiteralPath "$root/docs/客户端资源与热更新.md" -Destination "$package/README.md" -Force
$files+='README.md'
$zip="$target/FPS-PatchService-Windows.zip"
$archive=[IO.Compression.ZipFile]::Open("$zip.new",'Create')
try{
    foreach($file in $files){[IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive,"$package/$file",$file) | Out-Null}
}finally{$archive.Dispose()}
[IO.File]::Move("$zip.new",$zip,$true)
Get-FileHash -LiteralPath $zip
