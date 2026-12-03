# aiBA Parametric 3D Asset Builder (Blender CLI → GLB)

A zero-dependency, headless Blender CLI framework for building **reusable, parametric, contract-validated game assets** instead of one-off hand-coded meshes.

Designed for **Three.js**, **Unity**, and **Godot** workflows: every asset is defined as `Preset JSON + Reusable Builder`, automatically checked against scale/grounding/anchor/triangle contracts, and compiled cleanly to `.glb` (+ optional studio preview PNGs).

## Design Principles

1. **Data separated from Builders**: Dimensions, style variants, and PBR material keys live in pure JSON presets (`presets/`). Builders (`builders/`) hold zero hard-coded venue numbers.
2. **One Builder covers an entire asset family**: Adding a new court theme means adding a 25-line JSON preset — not duplicating a modeling script.
3. **Built-in hard-gate validation (`core/validator.py`)**: Every build automatically asserts:
   - Ground seating (`min_z` within `±ground_tolerance_m` of `0.0 m`)
   - Realistic physical height (`min_height_m <= height <= max_height_m`)
   - Required named anchor empties / articulated joints (`required_nodes`, e.g., `BallSlot_0..4`, `SeatAnchor_0..2`)
   - Non-empty materials & triangle budget (`tris <= max_tris`)
4. **Idempotent & reproducible**: Every build starts from `bpy.ops.wm.read_factory_settings(use_empty=True)` and exports `+Y up / +Z front` meters glTF 2.0 `.glb`.

## Directory Structure

```text
tools/asset-builder/
├── build.py                      # Unified headless Blender CLI runner (--all or --preset)
├── core/
│   ├── primitives.py             # Declarative bmesh primitives (box, tube, lathe, loft, weathered plank)
│   ├── materials.py              # Calibrated PBR material library (AgX / HDRI safe albedo)
│   ├── validator.py              # Hard-gate grounding, scale, anchor & triangle-budget assertions
│   └── exporter.py               # glTF/GLB exporter + automatic EEVEE 3/4 studio preview renderer
├── builders/
│   ├── hoop_builder.py           # Basketball Hoop / Backstop family (arena_hydraulic, street_gooseneck, rustic_timber)
│   ├── basketball_builder.py     # Basketball Skin family (classic_8panel, tricolor_money, sci_fi_lunar)
│   ├── ball_rack_builder.py      # 5-Ball Shooting Rack family (pro_arena, rustic_wood, lunar_industrial)
│   └── bench_builder.py          # Courtside Bench family (park_slat, arena_padded, rustic_log)
└── presets/
    ├── hoops/                    # nba_arena.json, street_gooseneck.json, rustic_timber.json
    ├── balls/                    # classic_leather.json, aba_tricolor.json, lunar_alloy.json
    ├── racks/                    # nba_pro.json, wood_meadow.json, lunar_sec07.json
    └── benches/                  # park_slat.json, arena_padded.json, rustic_log.json
```

## Quick Start

Batch-build and validate all presets (with optional 3/4 studio previews):

```bash
/opt/homebrew/bin/blender --background --factory-startup --python-exit-code 1 \
  --python tools/asset-builder/build.py -- \
  --all --out-dir /tmp/aiba-built --preview-dir /tmp/aiba-previews
```

Build a single preset to a specific `.glb` path:

```bash
/opt/homebrew/bin/blender --background --factory-startup --python-exit-code 1 \
  --python tools/asset-builder/build.py -- \
  --preset presets/racks/nba_pro.json --out assets/props/ball-rack-nba-pro.glb
```

## Adding a New Asset Variant (No Code Needed)

Copy any JSON file under `presets/`, tweak `params`, `materials`, and `contract`, then re-run `build.py --preset <your-preset.json>`. If the generated geometry floats off `y=0`, exceeds the triangle budget, or violates its height bounds, the validator fails fast with an explicit error before export.
