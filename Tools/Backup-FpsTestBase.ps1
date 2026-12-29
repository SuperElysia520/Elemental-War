#Requires -Version 7.2
[CmdletBinding()]
param([switch]$InstallerOnly)
$ErrorActionPreference='Stop'
$project=Split-Path -Parent $PSScriptRoot
$build="$project\Builds\FpsPatch"
$player="$build\Players\test"
$config=Get-Content -LiteralPath "$player\NeverGiveUp_Data\StreamingAssets\FpsPatch\bootstrap.json" -Raw | ConvertFrom-Json
$id=$config.baseId
if($id -cnotmatch '^[0-9a-f]{32}$' -or ([uri]$config.endpoint).AbsolutePath -cne '/Windows/test'){throw 'Invalid test base.'}
$target="$build\Backups\$id\$(Get-Date -Format yyyyMMdd-HHmmss-fff)"
$files=@(Get-ChildItem -LiteralPath "$project\Builds\Installer" -Filter 'NeverGiveUp_test_Setup_*.exe*' -File -ErrorAction SilentlyContinue)
if(!$files -and $InstallerOnly){return}
[void](New-Item -Path $target -ItemType Directory)
foreach($file in $files){
    Copy-Item -LiteralPath $file.FullName -Destination $target
    if((Get-FileHash "$target\$($file.Name)").Hash -ne (Get-FileHash $file.FullName).Hash){throw 'Installer backup mismatch.'}
}
if(!$InstallerOnly){
    foreach($name in 'Players\test',"Archive\$id","Windows\test\$id"){
        $source="$build\$name"
        [void][IO.Directory]::CreateDirectory((Split-Path -Parent "$target\$name"))
        Copy-Item -LiteralPath $source -Destination "$target\$name" -Recurse
        foreach($item in Get-ChildItem -LiteralPath $source -Recurse -File){
            $relative=[IO.Path]::GetRelativePath($build,$item.FullName)
            if((Get-FileHash "$target\$relative").Hash -ne (Get-FileHash $item.FullName).Hash){throw "Backup mismatch $relative"}
        }
    }
}
"备份完成 $target"
