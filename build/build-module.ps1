<#
.SYNOPSIS
    Compiles src/SoundBoost into src/SoundBoost/bin/SoundBoost.dll, which QuickSound.exe then carries inside.
    Needs the C++ tools of Visual Studio. Without this step QuickSound still builds, but cannot install its sound boost.
#>
$ErrorActionPreference = 'Stop'

$source = Join-Path $PSScriptRoot '..\src\SoundBoost' | Resolve-Path
$bin = Join-Path $source 'bin'
New-Item -ItemType Directory -Force -Path $bin | Out-Null

$vswhere = "${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer\vswhere.exe"
$vs = & $vswhere -latest -products * -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath
if (-not $vs) { throw 'The C++ tools of Visual Studio are missing.' }

# /MT and no manifest: Windows loads it into its sound engine, where nothing else can be counted on.
$compile = 'cl /nologo /std:c++17 /O2 /W4 /WX /MT /guard:cf /DUNICODE /D_UNICODE /LD ..\SoundBoost.cpp /Fe:SoundBoost.dll ' +
    '/link /DEF:..\SoundBoost.def /MANIFEST:NO /Brepro ole32.lib advapi32.lib'
cmd /d /c "`"$vs\VC\Auxiliary\Build\vcvars64.bat`" >nul && cd /d `"$bin`" && $compile"
if ($LASTEXITCODE -ne 0) { throw 'The sound module does not compile.' }
