# Performance: the look.txt settings and the scene cost of the Vectrex models

## How it was measured
- **Probe:** a test add-on (not part of the release) in a copy of EmuVR 1.0.13.
  - Mod 0.37.0 (f2e9a83d); package files as in the release zip.
  - Room Slot13 with the CAD console running Mine Storm; desktop mode.
- **PC:** NVIDIA RTX 5090 (32 GB), AMD Ryzen 7 9800X3D, 64 GB RAM; Unity quality "Ultra".
- **The view:** a measuring camera 0.64 m in front of the console renders into 3840 x 2160 (8.3 megapixels, about a VR headset's two eyes). EmuVR's main camera is off, with vsync off and no frame cap.
- **Method:**
  - The copy's look.txt is the template plus the setting.
  - Each setting is given 4 s to settle and then measured for 8 s (about 1,500-4,000 frames).
  - Every setting is measured between two baseline runs. The cost is the difference from the mean of the two baselines.
- **Run perf1250_a (CPU-bound):** one view a frame. The frame took 2.0 ms and the CPU set the pace, so GPU costs were hidden.
- **Run perf1250_b (GPU-bound):** the view rendered 6 times a frame, so the frame took about 6 ms and the GPU set the pace. The cost "a frame" is the difference / 6, i.e. one 8.3-megapixel view.
- **Noise:** about +-0.01 ms a frame in run b; the first baseline of run b was high (7.05 ms) and is not used.
- **Measured vs estimated:** everything not in the table is an estimate, marked "estimate" in look.txt.

## Measured costs (GPU time for one 8.3-MP view, RTX 5090; run b)
| setting (default -> cheap) | saves a frame | visible change |
|---|---|---|
| our three models hidden (console, controller, cartridge) | 0.14-0.17 ms (two runs) | - (the whole Vectrex's GPU cost) |
| low-spec preset (reflocc, spotspec, all wear, peelbake, wallmirror, shade, cablesmooth at 0) | 0.060 ms | flatter, newer-looking plastic and screen |
| matte 1 -> 0 | 0.026 ms | the screen's sheen layer gone |
| peelbake 2 -> 0 | 0.020 ms | smooth tube glass |
| reflocc 1 -> 0 | 0.018 ms | hollows reflect the room more |
| all wear keys -> 0 | 0.010 ms | no scratches or smudges |
| spotspec 1 -> 0 | 0.005 ms | lamp highlights through blockers |
| shade 1 -> 0 | 0.003 ms | - |
| face 1 -> 0 | 0.002 ms | EmuVR's screen colour |
| wallmirror 1 -> 0, cablesmooth 3 -> 0 | 0.001 ms | - |
| liverefl 0 -> 1 (off by default) | +1.53 ms a frame GPU-bound; +3.43 ms CPU-bound (run a) | the live reflection |

liverefl=1 variants (run a, CPU-bound; cost compared with liverefl 0):

| variant | cost |
|---|---|
| all defaults | +3.43 ms |
| reflsync=0 | +2.39 ms |
| proberes / distres / bgres 128 | +3.23 ms |
| livebg=0 livepar=0 | +1.70 ms |
| probesec=0.1 | +1.55 ms |

Its cost is mostly the extra renders of the room each frame (draw calls), not the resolution.

On a slower GPU the GPU numbers scale up. Against a GTX 1060-class card (6 x the fill rate, 24 x the compute) the whole Vectrex would take roughly 1-4 ms a frame. This is an estimate, not measured. Every other key (material values, physics and hand smoothing, the core's values) has no measurable cost; look.txt says so key by key.

## Scene cost of the models (measured in the scene, run b)
| object | renderers | draw calls a pass (sub-meshes) | triangles | vertices | LODs | materials | textures (GPU, computed) |
|---|---|---|---|---|---|---|---|
| console, with all the mod adds under it (glass layers, plugs, ...) and the cartridge in its slot | 35 | 39 | 273,359 | 207,562 | none | 37 | 28 = 206.7 MB |
| - of which the cartridge (Mine Storm medium) | 5 | 7 | 2,991 | 4,559 | none | 7 | 9 = 19.7 MB |
| controller | 2 | 10 | 15,441 | 13,377 | none | 9 | 3 = 5.0 MB |
| overlay sheet (prefab) | 2 | 2 | 308 | 266 | none | 2 | the overlay picture, at run time |
| **the Vectrex in a room** (console + cart + controller) | 37 | 49 | **288,800** | 220,939 | none | | |

- Draw calls are a pass: deferred rendering draws each sub-mesh once into the G-buffer, plus once per shadow-casting light that reaches it.
- No LOD groups anywhere. The triangle count is the same at every distance.
- **The cartridge stands are optional:** 37.7k (5x5) to 137k (10x10) triangles each, no LODs (their GPU time was not measured). Place only the sizes you need.

### Texture memory (computed: width x height x bits a pixel x 4/3 for mips; not read from the driver)
- **Console's own label textures, stored uncompressed: 140 MB.**

  | texture | size | format | memory |
  |---|---|---|---|
  | caution_normal | 3720x2400 | RGBA32 | 45.4 MB |
  | caution_rgba | 3720x2400 | RGB24 | 34.1 MB |
  | plate_model | 3000x2000 | RGB24 | 22.9 MB |
  | sticker_vorsicht | 3056x1928 | RGB24 | 22.5 MB |
  | panel_words_sdf | 2159x1600 | RGB24 | 13.2 MB |
  | name_strip_mb | 3870x171 | RGB24 | 2.5 MB |

  Block compression (BC7 / BC5) would make these about 4 x smaller. That is a suggestion, not done: it needs a UGC re-export, which is the CAD route's job.
- **The mod's run-time textures on the console: about 44 MB.**
  - the picture mask (16 MB);
  - three 1144x1481 picture buffers (19.4 MB);
  - the peel bake (5.3 MB);
  - small ones.
- **Cartridge:** normal / occlusion 2048 BC7 (10.7 MB), insert mark (5.3 MB), gold contacts (2.7 MB).
- **Controller:** ctl_top_albedo 2048x1024 BC7 (2.7 MB) plus the grain maps (2.3 MB).
- **vectrexwear.bundle: 36 textures = 124.4 MB.**
  - **85 MB of it is the eight cartridge wear variants**, each 2048x2048 RG16 (10.7 MB). These are the per-game variants, all loaded with the bundle.
  - case_shell_w5: 4096x4096 R8, 21.3 MB.
  - case_wear: 1024 RGB24, 4.0 MB.
  - The rest are under 1.4 MB each.
- **vectrexstereo.bundle:** 17 shaders, no textures (0 MB).
- **vxreflocc.bin** (41.9 MB file):
  - Unpacked once, when the first CAD console appears.
  - The file read took 9 ms (warm disk cache).
  - On the GPU: 72 textures = 32.1 MB, plus vertex streams on 10 meshes (149,441 vertices, about 10.8 MB).
  - Its per-frame GPU cost is 0.018 ms (reflocc above).
- **Total for one Vectrex in a room:** about 206.7 + 5.0 + 124.4 + 32.1 + 10.8 = **about 380 MB of GPU memory**. Most of it is the uncompressed labels and the cartridge wear variants.

## Where the budget goes
- **The models' cost is light on the GPU.** The whole Vectrex measured 0.14-0.17 ms of GPU time for an 8.3-MP view on an RTX 5090.
- **Memory is the bigger lever.** The cheapest large savings, none of them done, are:
  - compressing the five big label textures: about 140 -> 35 MB;
  - lowering the eight cartridge wear variants to 1024 or BC5: about 85 -> 21 MB;
  - a lower-detail version of the console: 273k triangles, the bulk of the model.
