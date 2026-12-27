# Building the VectrexStereo mod

`src/` is the complete source of `Mods\VectrexStereo.dll` 0.41.5 (md5 `ba285e7bdf98c0f7c11b41d246b1210c`). It was released in Vectrex_EmuVR v1.0.0; v1.0.1 and v1.0.2 ship the same file, unchanged. The source:
- all 34 `.cs` files compiled into it;
- this includes the test and diagnostic classes (VectrexCadTest, VectrexOverlayTest, VectrexLightSurvey, VectrexPostProbe). They are compiled in but stay idle unless their trigger files exist in UserData.

## What you need
- **Windows,** with the .NET Framework 4 C# compiler, which comes with Windows: `%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe`.
- **EmuVR 1.0.13** with **MelonLoader 0.6.1** installed (start it once). The build references these DLLs from it, reading only:
  - `MelonLoader\net35\MelonLoader.dll`;
  - `MelonLoader\net35\0Harmony.dll` (Harmony, shipped with MelonLoader);
  - `EmuVR_Data\Managed\UnityEngine.dll`;
  - from `EmuVR_Data\Managed\`: `UnityEngine.CoreModule`, `.ImageConversionModule`, `.AssetBundleModule`, `.XRModule`, `.VRModule`, `.PhysicsModule` and `.AudioModule` (each `.dll`).

  EmuVR's own game code (Assembly-CSharp) is not referenced: the mod reaches it by reflection at run time.

## Build
```
build.bat "C:\path\to\EmuVR_1.0.13"
```
- **Output:** `bin\VectrexStereo.dll`. Copy it to `<EmuVR>\Mods\` (or install the release zip).
- **Compiler warnings:** expected (unused variables, unreachable code); there are no errors.

## Is this the released source? (checked for v1.0.1)
- **The check:** this exact tree was built with `build.bat` against EmuVR 1.0.13 + MelonLoader 0.6.1.
- **Result:** the output has the same size as the released DLL, 796,672 bytes, and is byte-identical to it except 3 fields the compiler regenerates on every build:
  - the PE header time stamp;
  - the module version ID, MVID (16 bytes in the #GUID heap);
  - the random GUID in the compiler-made type name `<PrivateImplementationDetails>{...}` (the hex digits of that name in the #Strings heap).
- **Why the md5 differs:** the .NET Framework csc has no `/deterministic` switch, so these fields differ on every build. All code, metadata, resources and type names are identical.

## Licence
- GNU GPL v3 (`../LICENSE`).
- Several shaders and parts of the scratch, peel and plastic code are ported from the author's Vectrex_EMU renderer (also GPL-3.0): https://github.com/hugonl31/Vectrex_EMU.

## Shaders
The shaders live in the two asset bundles in `UserData\VectrexStereo\`; their source is in `shaders/`, see `shaders/README.md`.
