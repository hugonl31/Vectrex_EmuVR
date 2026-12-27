# The Vectrex core for EmuVR, 0.48

`RetroArch\cores\vectrex_emu_libretro.dll` in this release is the Vectrex_EMU libretro core, EmuVR build **0.48**:
- the core's source at tag [v2.1.0](https://github.com/hugonl31/Vectrex_EMU/tree/v2.1.0);
- plus `emuvr_0.48_vs_v2.1.0.patch` in this folder.

That is the complete source of the modified DLL (GPL-3.0, as the core itself).

`vectrex_emu_libretro.info` goes to `RetroArch\info\`. Game Scanner reads from it which files are Vectrex games. It is the file from v2.1.0 with the version number of this build, only the file types used in EmuVR, and without two notes on overlays that do not apply in EmuVR.

## What is new since 0.47 (Vectrex_EmuVR v1.0.1)

- No blue patches where lines cross or meet: each line's white core and blue edge come from the line itself, not from the brightest light near it. The 3D Imager's colours are as before.

This change is in v2.1.0 itself, not in the patch.

## What was new in 0.47, since 0.43 (Vectrex_EmuVR v1.0.0)

- Small missing bits of lines and letters are drawn as on a real Vectrex (the timing of the shift register).
- UVMC2: Tensor Valley finds its 3D models, because the running game is on its own SD card.
- UVMC2 games save back to their SD card folder more reliably.

These changes are in v2.0.8 itself, not in the patch.

## What the patch does

Three look.txt keys for the 3D Imager games only, and the version number. The VectrexStereo mod writes the keys for the core into `UserData\VectrexStereo\look_core.txt`, which the core reads through `VECTREX_LOOK_TXT`, live. They work exactly as in 0.43.

| key | what it does | 0 |
|---|---|---|
| `imagerglow` | the glass's glow (the soft halo round the lines): its light x value^2.2 | no halo |
| `imagertrail` | the afterglow (both parts), as shown x value - its light x value^2.2, on top of `trailbright` | no afterglow |
| `imagertraillen` | both afterglow fade times x value | practically none |

- A key that is missing, or outside 0 to 1, counts as 1: the picture as the unpatched core draws it.
- 2D games are not affected at all.
- The lit lines themselves are never changed.
- The keys act in the GPU picture (EmuVR's); the CPU-only fallback picture ignores them.
- With any key below 1, the picture stays in 16-bit float until after the VR brightness lift, so faint glow and afterglow fade without 8-bit steps.

## Building

1. Apply the patch to the v2.1.0 source:

   ```
   git apply emuvr_0.48_vs_v2.1.0.patch
   ```

2. Build the EmuVR flavour with Visual C++ (x64), as the v2.1.0 tree builds the core, with `/DVX_EMUVR`:

   ```
   cl /O2 /openmp /TC /LD /DVX_EMUVR /Isrc\core /Ilibretro libretro\libretro_vx.c src\core\state\state_vecx.c src\core\state\state_e6809.c src\core\state\state_e8910.c src\core\state\state_core.c src\core\cm33.c src\core\rp2350.c src\core\host.c src\core\arm11.c src\core\usbhost.c /link /DEF:<this folder>\exports.def /DELAYLOAD:VCOMP140.DLL delayimp.lib
   ```

The released DLL: 2,441,216 bytes, md5 `5c1804a91ba93d8f36f858eeab60d3cb`, `library_version` "0.48".

## Is this the released source? (checked for v1.0.2)

- **The source:** v2.1.0 was downloaded from its public tag and patched with the file in this folder. The result is identical, file for file, to the source the released DLL was built from.
- **The build:** with Visual C++ 2019 (14.29.30133), that source gives a DLL of the same size. Built from the same folder path as the release, it is byte-identical except two time stamps (4 bytes).
- **At another folder path** more bytes differ, because the compiler then orders the uninitialised variables differently. The size, the sections and every text in the DLL stay the same.
