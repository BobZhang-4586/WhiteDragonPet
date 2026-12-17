param([string]$OutputName='WhiteDragonPet.exe')
$ErrorActionPreference='Stop'
if([IO.Path]::GetFileName($OutputName) -ne $OutputName -or !$OutputName.EndsWith('.exe')){
    throw 'Choose an executable filename in this directory.'
}
$destination=Join-Path $PSScriptRoot $OutputName
if(Test-Path -LiteralPath $destination){throw 'Choose a fresh output filename to preserve an existing build.'}
$compiler="$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$resources=foreach($n in (1..39 + 43..87)){
    $path=Join-Path $PSScriptRoot "character\strips\row$n.png"
    if(!(Test-Path -LiteralPath $path -PathType Leaf)){throw "Missing strip $n"}
    "/resource:$path,row$n"
}
$sources=foreach($file in 'Pet','PetEffects','Motion','Monitor','CloudArt','Preferences','Settings',
        'animation/Poses','animation/Timeline','animation/Clips','animation/Transitions',
        'animation/DeskLayout','rendering/PoseRenderer'){Join-Path $PSScriptRoot "$file.cs"}
& $compiler /nologo /optimize+ /platform:x64 /target:winexe /codepage:65001 /reference:System.Web.Extensions.dll @resources "/out:$destination" @sources
if($LASTEXITCODE){throw 'Compilation failed'}
