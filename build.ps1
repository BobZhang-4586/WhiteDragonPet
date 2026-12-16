param([string]$OutputName="WhiteDragonPet.exe")
$ErrorActionPreference='Stop'
if([IO.Path]::GetFileName($OutputName) -ne $OutputName -or !$OutputName.EndsWith('.exe')){
    throw 'Choose an executable filename in the project directory.'
}
$destination=Join-Path $PSScriptRoot $OutputName
$build=(New-Item -ItemType Directory -Path (Join-Path $PSScriptRoot ('.pose-build-'+[guid]::NewGuid().ToString('N')))).FullName
$compiler="$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
Push-Location -LiteralPath $build
try {
    $rig=foreach($name in 'IdleRig','FreeRig','DeskRig','SeatRig'){"$PSScriptRoot\$name.cs"}
    & $compiler /nologo /optimize+ /codepage:65001 /out:PoseBuilder.exe @rig
    if($LASTEXITCODE){throw 'Rig compilation failed'}
    & .\PoseBuilder.exe $PSScriptRoot
    if($LASTEXITCODE){throw 'Pose rendering failed'}
    $resources=foreach($number in (1..39 + 43..87)){"/resource:row$number.png,row$number"}
    $sources=foreach($file in 'Pet','PetEffects','Motion','Monitor','CloudArt','Preferences','Settings'){"$PSScriptRoot\$file.cs"}
    & $compiler /nologo /optimize+ /platform:x64 /target:winexe /codepage:65001 /reference:System.Web.Extensions.dll @resources "/out:$destination" @sources
    if($LASTEXITCODE){throw 'Compilation failed'}
} finally {
    Pop-Location
    # Only remove output written by this invocation, never a user's project files.
    $folder=Get-Item -LiteralPath $build -Force
    if($folder.Parent.FullName -eq $PSScriptRoot -and $folder.Name -match '^\.pose-build-[a-f0-9]{32}$' -and !$folder.LinkType){
        foreach($item in (Get-ChildItem -LiteralPath $build -File)){
            if($item.Name -match '^(row\d+\.png|back-poses\.png|window-poses\.png|PoseBuilder\.exe)$'){
                Remove-Item -LiteralPath $item.FullName
            }
        }
        if(!(Get-ChildItem -LiteralPath $build -Force)){Remove-Item -LiteralPath $build}
    }
}
