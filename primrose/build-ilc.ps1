# Builds this checkout's compiler as a Windows x64 ilc.exe, laid out like the tools folder of the
# runtime.win-x64.Microsoft.DotNet.ILCompiler package, in <Root>\<Version>-primrose.
# Version must be the package this branch was cut from: its JIT and JIT interface DLLs are copied in unchanged.
param(
    [string]$Version = '11.0.0-rc.3.26522.148',
    [string]$Root = 'C:\Primrose\_ilc',
    [string[]]$PackageFolders = @('C:\Primrose\PrimroseEngine\.packages', "$env:USERPROFILE\.nuget\packages")
)

$ErrorActionPreference = 'Stop'
$repo = Split-Path -Parent $PSScriptRoot

$shipped = $PackageFolders |
    ForEach-Object { Join-Path $_ "runtime.win-x64.microsoft.dotnet.ilcompiler\$Version\tools" } |
    Where-Object { Test-Path (Join-Path $_ 'ilc.exe') } |
    Select-Object -First 1
if (-not $shipped) { throw "runtime.win-x64.microsoft.dotnet.ilcompiler $Version is not in any of: $($PackageFolders -join ', '). Restore a project that references it first." }

# The managed build copies the native JIT pieces next to the compiler; they are not built here.
$bin = Join-Path $repo 'artifacts\bin\coreclr\windows.x64.Release'
New-Item -ItemType Directory -Force $bin | Out-Null
Copy-Item (Join-Path $shipped '*.dll') $bin

& (Join-Path $repo 'dotnet.cmd') build (Join-Path $repo 'src\coreclr\tools\aot\ILCompiler\ILCompiler.csproj') -c Release -v:m
if ($LASTEXITCODE -ne 0) { throw 'Managed ILCompiler build failed.' }

$wrap = Join-Path $Root 'wrap'
Remove-Item -Recurse -Force $wrap -ErrorAction SilentlyContinue
New-Item -ItemType Directory -Force $wrap | Out-Null
Copy-Item (Join-Path $PSScriptRoot 'ilc.csproj') $wrap

# Published to a staging folder and renamed at the end, so a failed run never leaves a folder the engine would pick up.
$out = Join-Path $Root "$Version-primrose"
$staging = "$out.staging"
Remove-Item -Recurse -Force $staging -ErrorAction SilentlyContinue
Push-Location $wrap
try {
    dotnet publish ilc.csproj -c Release -r win-x64 "-p:IlcSrc=$repo\src\coreclr\tools\aot" "-p:IlcBin=$bin\ilc" -o $staging
    if ($LASTEXITCODE -ne 0) { throw 'Publishing ilc.exe failed.' }
} finally {
    Pop-Location
}
Copy-Item (Join-Path $shipped '*.dll') $staging

Remove-Item -Recurse -Force $out -ErrorAction SilentlyContinue
Move-Item $staging $out
Write-Host "Patched compiler: $out"
