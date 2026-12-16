# Builds Mono's multithreaded browser runtime from this branch with the Emscripten the .NET workload installed,
# and copies its archives to where the engine's browser player links them from.
param(
    [string]$Version = "11.0.1",
    [string]$Configuration = "Release",
    [string]$Destination = "C:\Primrose\_monoaot"
)
$ErrorActionPreference = "Stop"
$repo = Resolve-Path "$PSScriptRoot\.."
$packs = Join-Path $env:ProgramFiles "dotnet\packs"
$emscripten = "Microsoft.NET.Runtime.Emscripten.6.0.2"

# The runtime build splits its command lines on spaces, so the packs are reached through junctions.
$links = Join-Path $repo "artifacts\emsdk"
$targets = @{
    "sdk"    = "$packs\$emscripten.Sdk.win-x64\$Version\tools"
    "node"   = "$packs\$emscripten.Node.win-x64\$Version\tools"
    "python" = "$packs\$emscripten.Python.win-x64\$Version\tools"
    "cache"  = "$packs\$emscripten.Cache.win-x64\$Version\tools\emscripten\cache"
}
New-Item -ItemType Directory -Force $links | Out-Null
foreach ($name in $targets.Keys) {
    if (!(Test-Path $targets[$name])) { throw "Missing $($targets[$name]): install the wasm-tools workload for $Version." }
    if (!(Test-Path "$links\$name")) { New-Item -ItemType Junction -Path "$links\$name" -Target $targets[$name] | Out-Null }
}

$env:EMSDK_PATH = "$links\sdk\"
$env:EMSDK_PYTHON = "$links\python\python.exe"
$env:DOTNET_EMSCRIPTEN_LLVM_ROOT = "$links\sdk\bin"
$env:DOTNET_EMSCRIPTEN_BINARYEN_ROOT = "$links\sdk\"
$env:DOTNET_EMSCRIPTEN_NODE_JS = "$links\node\bin\node.exe"
$env:EM_CACHE = "$links\cache"

Push-Location $repo
try {
    & .\build.cmd -subset mono.runtime -os browser -arch wasm -c $Configuration /p:WasmEnableThreads=true "/p:EmscriptenPythonToolsPath=$links\python\"
    if ($LASTEXITCODE -ne 0) { throw "The Mono browser build failed ($LASTEXITCODE)." }
} finally {
    Pop-Location
}

$built = Join-Path $repo "artifacts\bin\mono\browser.wasm.$Configuration"
$native = Join-Path $Destination "$Version-primrose\native"
New-Item -ItemType Directory -Force $native | Out-Null
Copy-Item "$built\*.a" $native
Get-ChildItem $native -Filter *.a | ForEach-Object { $_.Name }
