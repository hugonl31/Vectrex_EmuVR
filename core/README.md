# The Vectrex core for EmuVR, 0.43

`RetroArch\cores\vectrex_emu_libretro.dll` in this release is the Vectrex_EMU libretro core, EmuVR build **0.43**:
- the core's source at tag [v1.9.9](https://github.com/hugonl31/Vectrex_EMU/tree/v1.9.9) (EmuVR build 0.41);
- plus `emuvr_0.43_vs_0.41.patch` in this folder.

That is the complete source of the modified DLL (GPL-3.0, as the core itself). The change will come with the next Vectrex_EMU release; until then this patch is the reference.

## What 0.43 changes

Three look.txt keys for the 3D Imager games only. The VectrexStereo mod writes them for the core into `UserData\VectrexStereo\look_core.txt`, which the core reads through `VECTREX_LOOK_TXT`, live.

| key | what it does | 0 |
|---|---|---|
| `imagerglow` | the glass's glow (the soft halo round the lines): its light x value^2.2 | no halo |
| `imagertrail` | the afterglow (both parts), as shown x value - its light x value^2.2, on top of `trailbright` | no afterglow |
| `imagertraillen` | both afterglow fade times x value | practically none |

- A key that is missing, or outside 0 to 1, counts as 1, which is exactly build 0.41.
- 2D games are not affected at all.
- The lit lines themselves are never changed.
- The keys act in the GPU picture (EmuVR's); the CPU-only fallback picture ignores them.
- With any key below 1, the picture stays in 16-bit float until after the VR brightness lift, so faint glow and afterglow fade without the 8-bit steps of 0.42 (the faintest step left: 13/255 as seen).

## Building

1. Apply the patch to the v1.9.9 source:

   ```
   git apply emuvr_0.43_vs_0.41.patch
   ```

2. Build the EmuVR flavour with Visual C++ (x64), as the v1.9.9 tree builds the core, with `/DVX_EMUVR`:

   ```
   cl /O2 /openmp /TC /LD /DVX_EMUVR /Isrc\core /Ilibretro libretro\libretro_vx.c src\core\state\state_vecx.c src\core\state\state_e6809.c src\core\state\state_e8910.c src\core\state\state_core.c src\core\cm33.c src\core\rp2350.c src\core\host.c src\core\arm11.c src\core\usbhost.c /link /DEF:<this folder>\exports.def /DELAYLOAD:VCOMP140.DLL delayimp.lib
   ```

The released DLL: md5 `a49d1f1b1eae73e840d86ee7c8c4191d`, `library_version` "0.43".
