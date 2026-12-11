# Primrose branch

dotnet/runtime at the commit the `11.0.0-rc.3.26522.148` NativeAOT compiler package was built from, plus compiler build-time fixes. Each fix leaves the compiler's output byte-identical.

## Building the Windows compiler

```powershell
git clone --depth 1 -b primrose https://github.com/PrimroseGames/runtime C:\Primrose\_ilc\runtime
C:\Primrose\_ilc\runtime\primrose\build-ilc.ps1
```

This needs the `runtime.win-x64.Microsoft.DotNet.ILCompiler` package of the same version restored, and the Visual Studio C++ tools that a NativeAOT publish already needs. The script writes `C:\Primrose\_ilc\11.0.0-rc.3.26522.148-primrose\`. The engine's desktop player uses that folder when it exists, and the package's own compiler otherwise.

## Moving to a new compiler version

Find the runtime commit the new package was built from: it's listed in `src/source-manifest.json` of the dotnet/dotnet commit that the package's `.nuspec` names. Rebase `primrose` onto that commit, then change the default `-Version` in `build-ilc.ps1`.
