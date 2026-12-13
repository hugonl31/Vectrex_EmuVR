# Shader source of the two asset bundles

The mod loads its shaders from two Unity asset bundles in `<EmuVR>\UserData\VectrexStereo\`. The bundles are in the release zip; this folder holds their source.

| bundle | released md5 | project here | colour space | content |
|---|---|---|---|---|
| `vectrexstereo.bundle` | `9825e445122f816ec6ad6a7d136858cf` | `vectrexstereo/` | Gamma | 18 shaders: screen, the 3D Imager picture pass, phosphor, glass, overlay sheet, scratches, case walls, black parts; includes `VectrexAperture.cginc`, `VectrexScratchLit.cginc`, `VxReflOcc.cginc` |
| `vectrexwear.bundle` | `9873550313f201362306819e94a6098b` | `vectrexwear/` | Linear (as the UGC kit) | 10 shaders: the wear, reflection-occlusion and deferred-light shaders; include `VxReflOcc.cginc` |

Each project is a Unity **2018.4.12f1** project (EmuVR 1.0.13's Unity version), building for Windows 64-bit.
- `Assets/Shader/` holds the shaders that go into the bundle.
- `Assets/Editor/BuildBundle.cs` / `BuildWearBundle.cs` is the build script. It turns on VR with Single Pass Stereo, which EmuVR 1.0.13 renders with, so the stereo shader variants are compiled.
- `ProjectVersion.txt` records the editor version.

## Build
1. Create an empty Unity 2018.4.12f1 project.
2. Copy `Assets/` from the folder into it.
3. Run the build script in batch mode:
   ```
   Unity.exe -batchmode -quit -projectPath <project> -executeMethod BuildBundle.Run          (vectrexstereo)
   Unity.exe -batchmode -quit -projectPath <project> -executeMethod BuildWearBundle.Run      (vectrexwear)
   ```

The bundle is written to `<project>\Bundles\`.

## Reproducing the released bundles
- **vectrexstereo:** built as above, it gives exactly the released `vectrexstereo.bundle` except Unity's `gpuProgramID` numbers. Unity derives these from the shader source text, and the comments in this tree were rewritten for publication.
- **vectrexwear:** built with the texture files the release was built from (checked with those files; the textures extracted from the released bundle carry the same pixels), the same applies. Its compiled programs, serialized data and texture data are identical to the release; only the `gpuProgramID` numbers differ.
- **Caveat:** this repository has no Unity `.meta` files. A rebuild in a fresh project should give the same compiled shader programs and texture data (not tried in a fresh project), but Unity's asset and GUID ids (and the `gpuProgramID` numbers) can differ from the released bundles. A byte-for-byte match with the release needs the original project's `.meta` files as well (and the original comment text).
- **How this was checked:** both bundles were unpacked with Unity's `WebExtract` and `binary2text` tools and compared field by field.

## Not in this repository
- **The wear bundle's 36 textures** (`Assets/Tex/case_wear.png`, `Assets/Tex/w5/*.png`). They are procedural (seeded noise and scratch generators) and are binaries, which this repository does not carry. To rebuild `vectrexwear.bundle`, take them out of the released bundle (any Unity asset-bundle extractor) into `Assets/Tex/`.
- **Unity's built-in includes** the shaders use (e.g. `UnityStandardBRDF.cginc`); they come with the Unity editor.

## Licence and credits
- **GNU GPL v3** (`../../LICENSE`).
- **Ported shaders:** several shaders are ported from the author's Vectrex_EMU renderer (GPL-3.0): the scratch generator and lighting, the overlay sheet, the case wall / ABS plastic, and the phosphor bake.
- **VxDeferredShading.shader:** a modified copy of Unity 2018.4's built-in deferred light shader (`Internal-DeferredShading`), Unity built-in shader source, (c) 2016 Unity Technologies, MIT licence. The licence text: `../../licenses/Unity-BuiltinShaders-license.txt`, verbatim from `license.txt` in Unity's builtin_shaders-2018.4.12f1.zip.
