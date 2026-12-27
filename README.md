# Vectrex for EmuVR (Vectrex_EmuVR v1.0.2)

A detailed GCE Vectrex for EmuVR 1.0.13:
- the console, its controller, cartridge and overlay sheets as 3D objects;
- nine optional cartridge stands (5x5 to 10x10 carts);
- the Vectrex_EMU emulator core;
- the VectrexStereo mod.

[![Web Wars on the Vectrex in EmuVR, the controller in front](docs/img/2b_web_wars_front.jpg)](docs/img/2b_web_wars_front.jpg)

> Vectrex is a trademark of its owners. This project is not affiliated with or endorsed by GCE, Milton Bradley, Hasbro, Smith Engineering, EmuVR, MelonLoader or Libretro. Non-commercial. Users supply their own cartridge ROMs, labels and overlays and are responsible for having the right to use them. Third-party material will be removed on request.

## Features
- **The console:** a CAD-modelled Vectrex with a phosphor screen, curved tube glass and a glossy bezel.
- **Vectrex_EMU:** the emulator core (EmuVR build 0.48, see [`core/`](core/)), with a soft VR brightness lift and an adjustable phosphor afterglow.
- **3D Imager in VR:** each eye sees its own picture, with crisp lines and an adjustable glow and trail. The colour disc spins up after power-on, starts where it last came to rest, and coasts down like a flywheel when the game stops: the motor hum keeps its pitch while its rhythm and volume slow.
- **Overlay sheets** you can hold to the screen and take off, each with its scratches and its plastic glow.
- **Controller bay:** a Vectrex taken from the list comes with its controller stored in the bay and plugged into port 1. The cable is laid on the shortest route.
- **Wear and light:**
  - worn plastic (scratches and smudges);
  - reflection occlusion;
  - lamp highlights with proper shadows;
  - an optional live reflection in the screen glass.
- **One settings page,** `UserData\VectrexStereo\look.txt`: every setting with its default, its range and its performance cost, plus a low-spec preset. See [docs/LOOK_KEYS.md](docs/LOOK_KEYS.md) and [docs/PERFORMANCE.md](docs/PERFORMANCE.md).
- **Cartridge stands:** nine sizes from 25 to 100 carts, with rows that rise like stadium seating so every label stays visible; worn matte ABS like the console. See [Cartridge stands](#cartridge-stands-optional).
- **Last Human,** an arena shooter for the Vectrex by Hugo Bokhorst, with its overlay.

## Gallery
Screenshots from EmuVR 1.0.13 with v1.0.0, 4096 x 3072. The models and the mod are unchanged since. Click a picture for the full size.

<table>
<tr><td width="50%"><a href="docs/img/1_off.jpg"><img src="docs/img/1_off.jpg" alt="The Vectrex switched off"></a><br><sub>Switched off, the controller stored in its bay</sub></td><td width="50%"><a href="docs/img/2_web_wars.jpg"><img src="docs/img/2_web_wars.jpg" alt="Web Wars in play"></a><br><sub>Web Wars, the controller out of the bay</sub></td></tr>
<tr><td width="50%"><a href="docs/img/3_clean_sweep.jpg"><img src="docs/img/3_clean_sweep.jpg" alt="Clean Sweep with its overlay"></a><br><sub>Clean Sweep with its overlay</sub></td><td width="50%"><a href="docs/img/3b_clean_sweep_close.jpg"><img src="docs/img/3b_clean_sweep_close.jpg" alt="Clean Sweep close-up"></a><br><sub>Overlay and phosphor close up</sub></td></tr>
<tr><td width="50%"><a href="docs/img/4_night_armor_attack.jpg"><img src="docs/img/4_night_armor_attack.jpg" alt="Armor Attack at night"></a><br><sub>Armor Attack at night, the screen as the only light</sub></td><td width="50%"><a href="docs/img/4b_night_front.jpg"><img src="docs/img/4b_night_front.jpg" alt="Armor Attack at night, front"></a><br><sub>The phosphor glow in the dark</sub></td></tr>
<tr><td width="50%"><a href="docs/img/5_stand_gce.jpg"><img src="docs/img/5_stand_gce.jpg" alt="The 5x5 cartridge stand with 25 GCE games"></a><br><sub>The 5x5 cartridge stand with 25 GCE games</sub></td><td width="50%"><a href="docs/img/5b_stand_with_console.jpg"><img src="docs/img/5b_stand_with_console.jpg" alt="The stand beside the console"></a><br><sub>The stand beside the console</sub></td></tr>
<tr><td width="50%"><a href="docs/img/7_close_cartridge.jpg"><img src="docs/img/7_close_cartridge.jpg" alt="A cartridge close up"></a><br><sub>The cartridge: label, satin plastic and wear</sub></td><td width="50%"><a href="docs/img/7b_close_cartridge_edge.jpg"><img src="docs/img/7b_close_cartridge_edge.jpg" alt="The cartridge edge and connector"></a><br><sub>The cartridge edge and connector</sub></td></tr>
<tr><td width="50%"><a href="docs/img/8_close_controller.jpg"><img src="docs/img/8_close_controller.jpg" alt="The controller close up"></a><br><sub>The controller: joystick, buttons, glossy and matte plastic</sub></td><td width="50%"><a href="docs/img/8b_close_controller_top.jpg"><img src="docs/img/8b_close_controller_top.jpg" alt="The controller from above"></a><br><sub>The controller from above</sub></td></tr>
</table>

<sub>Cartridge label and overlay art by Simon Quincey, shown with his permission (the art is not included in the release). Game titles are trademarks of their owners.</sub>

## How the model was made
Everything starts from one real Vectrex: the author's own European console from Milton Bradley. Click a picture for the full size.

**1. Scan and measure.** The console was covered in reflective marker dots and scanned with a Revopoint POP 3 3D scanner. The scans cover the front, the top, one side and the screen. They are shown here exactly as they came out, with holes where the scanner saw nothing and bumps where the markers sat. They served as a guide, next to photos taken square-on from a distance, digital calipers and an angle gauge, which went into dimensioned drawings.

<table>
<tr><td width="50%"><a href="docs/img/making/01_scanner_dots.jpg"><img src="docs/img/making/01_scanner_dots.jpg" alt="The real Vectrex covered in scanner dots"></a><br><sub>The real console with its marker dots, ready to scan</sub></td><td width="50%"><a href="docs/img/making/02_scan_body.jpg"><img src="docs/img/making/02_scan_body.jpg" alt="The raw 3D scan of the case"></a><br><sub>The raw scan of the case: 1.6 million triangles</sub></td></tr>
<tr><td width="50%"><a href="docs/img/making/02b_scan_front.jpg"><img src="docs/img/making/02b_scan_front.jpg" alt="The raw scan from the front"></a><br><sub>The scan from the front</sub></td><td width="50%"><a href="docs/img/making/02c_scan_side.jpg"><img src="docs/img/making/02c_scan_side.jpg" alt="The raw scan from the side"></a><br><sub>The scan from the side and above</sub></td></tr>
<tr><td width="50%"><a href="docs/img/making/02d_scan_triangles.jpg"><img src="docs/img/making/02d_scan_triangles.jpg" alt="The triangles of the scan mesh around a marker dot"></a><br><sub>The scan mesh up close: one marker dot, about 23 mm across the picture</sub></td><td width="50%"><a href="docs/img/making/07_scan_screen.jpg"><img src="docs/img/making/07_scan_screen.jpg" alt="The raw 3D scan of the screen"></a><br><sub>The separate scan of the screen</sub></td></tr>
<tr><td width="50%"><a href="docs/img/making/03_calipers.jpg"><img src="docs/img/making/03_calipers.jpg" alt="The case and the digital calipers used to measure it"></a><br><sub>The case and the digital calipers used to measure it</sub></td><td width="50%"><a href="docs/img/making/04_drawing.jpg"><img src="docs/img/making/04_drawing.jpg" alt="Dimensioned drawing of the side"></a><br><sub>One of the dimensioned drawings, traced from photos and measurements</sub></td></tr>
</table>

**2. The screen: glass and phosphor.** A test grid on the real tube shows how it bends the picture, and the emulator copies that shape. The curve of the glass comes from the separate scan of the screen. In the model the glass is a real, thick piece with the phosphor behind it, so the picture sits at the right depth in VR.

<table>
<tr><td width="50%"><a href="docs/img/making/05_tube_grid.jpg"><img src="docs/img/making/05_tube_grid.jpg" alt="A test grid on the real tube"></a><br><sub>A test grid on the real tube</sub></td><td width="50%"><a href="docs/img/making/06_tube_compared.jpg"><img src="docs/img/making/06_tube_compared.jpg" alt="The real tube next to the emulated one"></a><br><sub>The grid on the real tube, on an ideal tube and on the emulated one</sub></td></tr>
<tr><td colspan="2"><a href="docs/img/making/08_tube_section.jpg"><img src="docs/img/making/08_tube_section.jpg" alt="Cross-section of the glass and phosphor"></a><br><sub>Cross-section of the finished model, with its dimensions</sub></td></tr>
</table>

**3. The CAD model.** The case was rebuilt from scratch as exact planes and true radii instead of cleaning up the scan, then finished by hand in Fusion 360. Along the way it was checked against photos of the real console from the same camera position.

<table>
<tr><td width="50%"><a href="docs/img/making/09_fusion360.jpg"><img src="docs/img/making/09_fusion360.jpg" alt="The underside of the case in Fusion 360"></a><br><sub>Rounding the foot supports in Fusion 360</sub></td><td width="50%"><a href="docs/img/making/10_photo_vs_cad_bottom.jpg"><img src="docs/img/making/10_photo_vs_cad_bottom.jpg" alt="The real underside next to the CAD model"></a><br><sub>The real underside and the CAD model</sub></td></tr>
<tr><td width="50%"><a href="docs/img/making/11_photo_vs_cad_back.jpg"><img src="docs/img/making/11_photo_vs_cad_back.jpg" alt="The real back next to the CAD model"></a><br><sub>The real back and the CAD model</sub></td><td width="50%"><a href="docs/img/making/12_photo_vs_cad_side.jpg"><img src="docs/img/making/12_photo_vs_cad_side.jpg" alt="The real side next to the CAD model"></a><br><sub>The real side and the CAD model</sub></td></tr>
</table>

**4. Plastic and wear.** Close-up photos of the real console show which parts are glossy and which are grained. The last step was light wear: fine scratches and smudges that only show when light falls across the plastic.

<table>
<tr><td width="50%"><a href="docs/img/making/13_gloss_and_grain.jpg"><img src="docs/img/making/13_gloss_and_grain.jpg" alt="The glossy frame and the grained plastic around the screen"></a><br><sub>The real screen edge: a thin glossy frame, with grained plastic around it</sub></td><td width="50%"><a href="docs/img/making/14_wear.jpg"><img src="docs/img/making/14_wear.jpg" alt="The case without and with wear"></a><br><sub>The case without and with wear, both brightened to make it visible</sub></td></tr>
</table>

<sub>Besides the author's own photos, Evan-Amos's public-domain Vectrex photos on Wikimedia Commons and US design patent D276,539 served as references.</sub>

## Download
The release zip `Vectrex_EmuVR_v1.0.2.zip` is under **Releases**. The repository holds the source and the documentation; the zip holds the files to install.

## What is included (in the zip)
| path in EmuVR | what |
|---|---|
| `RetroArch\cores\vectrex_emu_libretro.dll` | the Vectrex_EMU emulator core (GPL-3.0) |
| `RetroArch\info\vectrex_emu_libretro.info` | the core's info file: tells Game Scanner which files are Vectrex games |
| `RetroArch\system\vectrex_emu\bios.bin` | the Vectrex BIOS with Mine Storm (8 KB). Smith Engineering allows it to be copied freely for non-commercial use. |
| `Mods\VectrexStereo.dll` | the mod (GPL-3.0; needs MelonLoader). Source: [`mod/`](mod/) |
| `UserData\VectrexStereo\` | the mod's data: two asset bundles (shaders GPL-3.0, wear textures CC BY-NC 4.0), vxreflocc.bin, the 3D Imager motor sound, and look.txt (installed only when you do not have one yet) |
| `Custom\UGC\` | the console, controller, cartridge and overlay-sheet models, and nine cartridge stands (CC BY-NC 4.0) |
| `Games\Vectrex\Last Human.bin` | Last Human v1.5.2, (c) Hugo Bokhorst, included with the author's permission; redistribution only as part of this package. Its high scores and calibration are kept in `RetroArch\saves\Last Human.bin.ds2431`. |
| `Games\Vectrex\emuvr_override_custom.cfg` | keeps the game window no taller than your monitor (only installed when you do not have one yet) |
| `Games\Vectrex Overlay\Last Human.bin` | its overlay (a PNG picture), the one example overlay |
| `Custom\Labels\Vectrex Overlay\Last Human.png` | the same picture as the overlay's label (EmuVR needs it, see below) |

## What you supply yourself (not included)
- **Other game ROMs** (`.bin` / `.vec`) in `<EmuVR>\Games\Vectrex\`.
- **Overlays:**
  - a PNG picture per game, renamed to the game's name with `.bin`, in `<EmuVR>\Games\Vectrex Overlay\`. For example, `Mine Storm.bin` is the overlay for `Games\Vectrex\Mine Storm.bin`;
  - **and** the same PNG as its label: `<EmuVR>\Custom\Labels\Vectrex Overlay\Mine Storm.png`. Without the label EmuVR does not hand the overlay out.
- **Cartridge labels** (optional): PNGs named after the games, in `<EmuVR>\Custom\Labels\Vectrex\`.
- **Optional, for PiTrex programs and the vector movies:** Malban's PiTrex SD card (vide.malban.de), unpacked into `<EmuVR>\RetroArch\system\vectrex_emu\pitrex\`.

## Where to get the rest
- **EmuVR 1.0.13:** your own copy, started once with Game Scanner so that RetroArch is downloaded.
- **MelonLoader 0.6.1** from the official page (the installer does not install it): https://github.com/LavaGang/MelonLoader/releases/tag/v0.6.1. Install it for `EmuVR.exe`, start EmuVR once, close it.

## Install
1. Unpack the zip into a folder of its own (not into the EmuVR folder). Close EmuVR and Game Scanner.
2. Run `install.bat` from that folder.
   - It finds your EmuVR folder: the folder you start it from, the folder the package is in, or it asks you.
   - It checks EmuVR 1.0.13, MelonLoader and RetroArch, and shows what it will do.
   - You can also name the folder: `install.bat "D:\EmuVR"`.
3. It backs up every file it replaces into `<EmuVR>\Backup_Vectrex_EmuVR_<date>\` before copying. These are never touched:
   - your look.txt, your own BIOS, games and labels (an existing Last Human.bin, label or bios.bin is kept);
   - settings.ini, RetroArch's settings and the registry.
4. For the Vectrex media it adds only what is missing. All of it is backed up and undone by `uninstall.bat`:
   - `Game Scanner\custom_media.txt` gets the lines `Vectrex = "vectrex_emu_libretro|vecx_libretro"` and `Vectrex Overlay = "vectrex_emu_libretro"`, so Game Scanner offers this core for Vectrex games and knows the "Vectrex Overlay" media;
   - `Games\Vectrex\emuvr_core.txt` and `Games\Vectrex Overlay\emuvr_core.txt` (the media and core of the two folders), only if these files do not exist yet.

   To skip this step: `powershell -ExecutionPolicy Bypass -File install.ps1 -NoMediaConfig`.
5. Put your games and overlays in place and run Game Scanner. Check that the Vectrex folder uses the core `vectrex_emu_libretro` and the overlay folder the media "Vectrex Overlay".
6. Start EmuVR. Take "Vectrex" from the systems list: its controller comes stored in the bay and plugged in. Insert a cartridge and switch the console on with its power switch; hold an overlay to the screen to put it on.

<a id="upgrade-from-v100"></a>

## Upgrade from an older version
New in v1.0.2: the emulator core is build 0.48 (was 0.47).
- No more blue patches where lines cross or meet: every line keeps its white core and its blue edge.

New since v1.0.0 (these came with v1.0.1):
- Game Scanner finds your Vectrex games and overlays. v1.0.0 lacked a small file it needs for that: `RetroArch\info\vectrex_emu_libretro.info`.
- The whole picture shows on 1080p and 1440p monitors too. With v1.0.0 the top of the picture was missing there.
- Small missing bits of lines and letters are drawn as on a real Vectrex.
- UVMC2 games: Tensor Valley finds its 3D models, and games save back to their SD card folder more reliably.
- Last Human v1.5.2: the level label is clear of the time bar, and score and lives sit in the middle of the overlay's boxes.

The mod, the models and the cartridge stands are the same files as in v1.0.0 and v1.0.1.

To upgrade:
1. Close EmuVR and Game Scanner. Do not start them before step 4 is done.
2. Unpack the v1.0.2 zip into a new folder of its own.
3. Run `uninstall.bat` from the new folder. It takes the old version out. (`install.bat` alone stops and asks for this.)
4. Run `install.bat` from the same folder. It puts v1.0.2 in.
5. Run Game Scanner and click "Scan Games for EmuVR": it finds your games in `Games\Vectrex` and your overlays. Then start EmuVR.

Your saves (Last Human's high scores and calibration too), your other games, overlays and labels, and a look.txt you edited all stay. A look.txt you never edited is replaced by the new one.

If you had your own `Last Human.bin` before you first installed this package, it is still kept. To get v1.5.2, copy `files\Games\Vectrex\Last Human.bin` from the unpacked zip over it.

## Cartridge stands (optional)

Nine stands for Vectrex cartridges: the carts stand in rows that rise like stadium seating, so every label stays visible.

- Sizes, carts across x rows (number of carts): 5x5 (25), 6x6 (36), 6x8 (48), 8x6 (48), 7x7 (49), 10x5 (50), 8x8 (64), 9x9 (81), 10x10 (100).
- They are optional: take one from EmuVR's UGC list when you want it; nothing else needs them. `uninstall.bat` removes the ones the install added, like the rest.
- Play note: lower a cart into its pocket nearly straight. Held at a slant it rests on the rim or is pushed out.

## Settings
- `<EmuVR>\UserData\VectrexStereo\look.txt` lists every setting of the mod with its default, what it does and what it costs. Edit it with Notepad while EmuVR runs; most changes apply within a second.
- Emulator settings (3D Imager mode, picture size, sound) are the core's options in RetroArch's Quick Menu > Options.

## Uninstall
Close EmuVR and run `uninstall.bat` (or `uninstall.bat "D:\EmuVR"`). It:
- puts back every file the install replaced;
- removes every file it added (a file you changed since, such as your edited look.txt, is kept and listed);
- removes the backup folder.

## Troubleshooting
- **install.bat refuses after unpacking into the EmuVR folder, or EmuVR's README.TXT was overwritten:** unpack the zip into a folder of its own, then run `install.bat` there: it finds your EmuVR folder or asks for it. If an older package version overwrote EmuVR's `README.TXT`, take it from your EmuVR download again.
- **install.bat says MelonLoader is missing, or the wrong version:** install MelonLoader 0.6.1 from https://github.com/LavaGang/MelonLoader/releases/tag/v0.6.1 into the EmuVR folder (the game: `EmuVR.exe`). Start EmuVR once, close it, and run `install.bat` again. The installer accepts 0.6.x only (0.6.1 is the tested one).
- **install.bat says RetroArch is not there yet:** a new EmuVR has an empty RetroArch folder. Start `Game Scanner\Game Scanner.exe` once so it downloads RetroArch, close it, and run `install.bat` again.
- **install.bat closes at once, or says running scripts is disabled:** Windows blocks files that came from the internet.
  - Before unpacking, right-click the zip > Properties > tick "Unblock" > OK, then unpack again.
  - Or, in PowerShell in the unpacked folder: `Get-ChildItem -Recurse | Unblock-File`.
  - Always start `install.bat` / `uninstall.bat`, not `install.ps1`: they run it with the right settings.
- **Game Scanner finds no Vectrex games:**
  - `RetroArch\info\vectrex_emu_libretro.info` must be there: Game Scanner reads from it which files are games. v1.0.0 did not install it: [upgrade](#upgrade-from-an-older-version) and scan again.
  - The games must be `.bin`, `.vec`, `.gam` or `.um2` files in `Games\Vectrex\`.
  - In Game Scanner the Vectrex folder must use the core `vectrex_emu_libretro`.
- **The console shows no picture:**
  - Switch it on with its power switch: after a room loads, consoles are off.
  - In Game Scanner the Vectrex folder must use the core `vectrex_emu_libretro` (not `vecx_libretro`); scan again.
  - `RetroArch\system\vectrex_emu\bios.bin` must be there (the install adds it if you had none).
  - `RetroArch\cores\vectrex_emu_libretro.dll` must be there (run `install.bat` again if it is not).
- **The top of the picture is missing:** the game window is taller than your monitor. `Games\Vectrex\emuvr_override_custom.cfg` must have the line `video_scale = "1"`. The install adds this file when you have none (since v1.0.1); a file of your own is kept, so add the line there yourself. With the core option "Picture size" at 2x the window is 1481 pixels tall, so it needs a monitor with more rows than that.
- **An overlay does not show:**
  - It needs its label too: the same PNG as `Custom\Labels\Vectrex Overlay\<name>.png`.
  - The overlay's name must be the game's: `Games\Vectrex Overlay\Mine Storm.bin` goes with `Games\Vectrex\Mine Storm.bin`.
  - Run Game Scanner after adding overlays; the "Vectrex Overlay" folder must have the media "Vectrex Overlay".
- **3D Imager games:**
  - The 3D Imager works in VR with the core option "3D Imager" at "vr side by side" (the default; RetroArch's Quick Menu > Options).
  - The picture stays dark for a moment while the goggles spin up (look.txt `spinupdark`).
  - 3D Imager games alone: the glow round the lines with look.txt `imagerglow`, the afterglow (trail) with `imagertrail` and `imagertraillen`.
  - After a 3D Imager game stops, the disc coasts down like a flywheel and stops after look.txt `motorspindown` seconds (12): the hum keeps its pitch, while its once-a-turn swell slows and fades.
  - Before the motor starts (the BIOS intro), one eye sees the picture through the standing disc, in the colour where the disc stopped: random at a console's first power-on, then where its last spin-down left it (look.txt `imagerstart`).
- **It runs slowly:** use the low-spec preset in `UserData\VectrexStereo\look.txt` (its PERFORMANCE section) and keep `liverefl=0`. See [docs/PERFORMANCE.md](docs/PERFORMANCE.md).
- **Uninstall:** close EmuVR and run `uninstall.bat`; see Uninstall above.
- **Logs:**
  - The mod writes to `<EmuVR>\MelonLoader\Latest.log` (lines starting with `[VectrexStereo]`).
  - EmuVR's own log is `%USERPROFILE%\AppData\LocalLow\EmuVR\EmuVR\output_log.txt`.
  - The installer prints everything it does in its window and keeps a list of its changes in `<EmuVR>\Backup_Vectrex_EmuVR_<date>\MANIFEST.txt`.

## Source and building
| part | source | licence |
|---|---|---|
| the mod `VectrexStereo.dll` | [`mod/src/`](mod/src/); build: [`mod/BUILD.md`](mod/BUILD.md). https://github.com/hugonl31/Vectrex_EmuVR/tree/v1.0.2/mod | GPL-3.0 |
| the shaders of the two bundles (source here, compiled in the bundles) | [`mod/shaders/`](mod/shaders/) | GPL-3.0 (VxDeferredShading also Unity's MIT licence) |
| the core `vectrex_emu_libretro.dll` (EmuVR build 0.48) | https://github.com/hugonl31/Vectrex_EMU/tree/v2.1.0 plus [`core/`](core/) (the 0.48 patch: the 3D Imager keys and the version number) | GPL-3.0 |
| models (UGCs, the cartridge stands included) and their textures, the wear textures in vectrexwear.bundle, vxreflocc.bin, the motor sound, look.txt | (made in CAD; the files are in the release) | CC BY-NC 4.0 |

## Licences
- [`LICENSE`](LICENSE): the GNU GPL v3, for the mod, its shaders (source in `mod/shaders`, compiled in the two bundles) and the core. The core's own copy is in [`licenses/Vectrex_EMU_LICENSE.md`](licenses/Vectrex_EMU_LICENSE.md). The modified Unity built-in shader VxDeferredShading also carries Unity's MIT licence: [`licenses/Unity-BuiltinShaders-license.txt`](licenses/Unity-BuiltinShaders-license.txt).
- [`LICENSE-ASSETS`](LICENSE-ASSETS): CC BY-NC 4.0, for the models and their textures, the wear textures inside vectrexwear.bundle, vxreflocc.bin, the motor sound and look.txt. Not the shaders: they are GPL-3.0.
- [`THIRD_PARTY_NOTICES`](THIRD_PARTY_NOTICES): credits, third-party licences, trademarks.
