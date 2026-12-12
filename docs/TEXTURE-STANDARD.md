# Vintage Fluxworks texture standard

**Version 1.1, 2026-12-12.** (v1.1 made brick shading and grain much heavier.) Based on the Arcforge and Fluxworks reference screenshots: the arched furnace mouth on riveted steel, and the dark brick smelter. Applies to every block and item texture in `assets/vintagefluxworks/`. The palette in code is `tools/palette.py`. The swatch is `palette.png`.

## 1. Look in one sentence
Dark, heavy, hand-built industry: chocolate-brown brick and olive-grey riveted steel, lit from the top-left, with fire as the only bright colour.

## 2. Format
| Rule | Value |
|---|---|
| Size | **32×32 px per block face** (vanilla VS density). Items 32×32. |
| Shape UV space | `textureWidth/Height: 16`. 1 shape unit = 2 px. |
| Smallest detail | 2 px (= 1 shape unit) for anything that must read at a distance (rivets, seams, outlines). 1 px only for highlights, flecks and noise. |
| File type | 8-bit PNG. RGB for opaque surfaces. RGBA with hard 0/255 alpha for cutouts (flames, grates). No partial alpha. |
| Naming | `textures/block/machine/<machine>/<part>[-<state>].png`. States: `-unlit`/`-lit`, `-off`/`-on`. Shared materials go in `textures/block/material/` once a second machine uses them. |
| UV mapping | World-aligned (`autoUv` style) by default, so brick courses and seams line up across elements and blocks. Override UVs only to pick a feature band (e.g. the rivet row). |

## 3. Palette
Stay inside these ramps. Per-pixel noise of ±3–4 per channel is allowed; new hues are not. Steel and fire use at most 4 main tones plus noise. Brick is built from its ramp with the multiplier recipe in section 4, so it ends up with many more values.

| Ramp | Hi | Base | Shade | Deep | Notes |
|---|---|---|---|---|---|
| Brick | `#6e4d3a` | `#563b2c` | `#442e22` | `#36241a` | Variants: red `#643726`, grey `#52453b`. Mortar `#261a13`, deep mortar `#1e140e`, sand `#3a2c22` |
| Steel | `#7c796a` | `#5c5a4e` | `#45433a` | `#2e2d27` | Cool olive grey, never pure neutral grey |
| Rivet | `#a8a490` | | | `#22211c` | |
| Rust accent | `#6e4a30` | | `#4c301f` | | Seam bands and trim strips only |
| Soot | `#3a2c26` | `#2a201c` | `#181210` | | Fire chambers, flues, chimney insides |
| Coal | `#48464a` | `#222022` | ash `#6a6660` | | |
| Fire (emissive) | core `#ffd060`, white `#fff0b8` | amber `#e8902c` | orange `#c4561c` | red `#7a2410`, back `#4a0e07` | Only on glowing faces |
| Outline | | | | `#120e0b` | Joints of feature masonry, slot interiors |

Later ramps to add when needed (same rules): copper (pipes and wires), brass (gauges), and a cool energy accent for "flux" power. Add them to this table and `palette.py` before using them.

## 4. Materials

**Brick (walls).** Bricks must never read as flat colour. Use a running bond: each brick is 16×8 px, including a 1 px mortar line on the bottom and right. Build each brick's value as a multiplier on its own colour, in layers:
1. **Per-brick colour and tone.** About 35% of bricks lean toward `BRICK_RED` or `BRICK_GREY` (blend 35–70%). Every brick also takes one of six value steps: −16%, −8%, 0 (twice as likely), +7% or +14%.
2. **Surface noise at two scales.** Large blotches (8 px value noise, ±10%), medium mottling (4 px, ±9%), and per-pixel grain (±11%).
3. **Bevel.** The top row is +24% and the second row +9%. The left column is +14% and the second column +4%. The bottom row is −22% and the second-from-bottom −8%. The right column is −16%. Together these make a lit top-left corner and a shadowed bottom-right.
4. **Clay streak.** Half the bricks get one horizontal −8% streak, 3+ px long.
5. **Pits.** 1–3 per brick at −35%, with the pixel diagonally below-right +12%, which gives the pit a lit lip.
6. **Chipped corners.** About a third of bricks lose 1–3 corner pixels to mortar colour.
7. **Flecks.** About 5% of pixels are `Deep` and 4% are `Hi`.

Mortar is recessed. It's `MORTAR_DEEP` directly under each brick (the brick's cast shadow) and `MORTAR` elsewhere, with about 12% `MORTAR_SAND` speckles. Mortar is always darker than any brick pixel next to it.

Soot, fire-back and feature brick use the same recipe with their own ramps. Feature brick also takes the red and grey variants.

**Feature brick (arches, frames, chimneys).** Bricks are 8×8 px with `Outline` joints, one tone step darker than the wall, so a frame reads as a separate course. In 3D it always stands at least 1 shape unit proud of the wall.

**Steel plate.** 1 px bevel: `Hi` top and left, `Deep` bottom and right. Construction seams are 4 px rust bands with a `Deep` line above and a `Hi` line below. Rivets are 2×2: `RIVET_HI` top-left, two mid-tones, `RIVET_SHADE` bottom-right. They're spaced every 6 px in rows that run alongside seams or the plate edge.

**Grates and vents.** Slots are 3 px tall with a 2 px steel bar between them. Each slot has a `Deep` left edge and a `Hi` right edge. Unlit slot interiors are `Outline` or `Soot deep`. Lit interiors run from fire red to amber, brightest in the middle.

**Fire chambers.** Soot brick using the brick layout. When lit, tint toward `FIRE_RED`, strongest at the bottom near the fuel.

**Flames.** Tongue shapes rising from the bottom. From the edge inward: 1–1.5 px red rim, orange body, amber, then a yellow core only in the lower quarter. Layer them in 3D: a backdrop painted on the back wall, plus cutout planes in front of it. Flames never cover more than about two-thirds of the opening, so the dark red backdrop shows at the top.

**Coal.** Voronoi lumps. Unlit cracks are ash-grey. Lit cracks are amber with a yellow centre line, and the lump faces stay near-black.

## 5. Light and shading
- Light comes from the **top-left**. Highlights go on top and left edges, shade on bottom and right, on every brick, plate and rivet.
- Don't bake ambient occlusion or face-direction shading into textures. The game shades faces. Bake only the per-feature bevels above.
- Avoid smooth gradients, except the fire tint in lit chambers and lit grate slots.
- No dithering patterns. Use random noise only.

## 6. Glow and states
- Anything that has a lit state ships two textures (`-unlit`, `-lit`) and two shapes. Geometry is identical, except that cutout flame planes exist only in the lit shape.
- Face `glow` values in shapes: flames and coals 255, lit back wall 200, lit grate 60, chamber walls 80, everything else 0.
- Only fire-ramp pixels may be bright. A lit texture still uses the steel and brick ramps unchanged for everything that isn't burning.

## 7. Modelling rules that go with the textures
- Openings, frames, and protrusions are real geometry, not paint. Mouths are at least 3 shape units deep. Frames stand at least 1 unit proud.
- Curves are stepped in 0.5–1 unit increments (see the Firebox arch).
- Front faces north (-Z). Keep the collision/selection box a full cube unless the block is visibly smaller.
- Machines that pass heat or power through a face show it with a steel grate or plate on that face.

## 8. GUI
- Use vanilla dialog chrome (`AddShadedDialogBG`, title bar, item slots) so dialogs match the base game. The mod's style shows up in the icons and gauges drawn on it.
- Icons are 16×16 pixel art using the palette, with an `OUTLINE` border, scaled by whole numbers with nearest-neighbour filtering.
- Gauges are steel frames (1 px outline, bevel, soot channel) with a palette-ramp fill clipped to the value: fire ramp for heat. Future power and fluid gauges get their own ramps.
- Each state has a pair of images (full/empty). Show progress by clipping the full image over the empty one, never by tinting.
- Text: labels `#a09280`, values `#e8dcc8`, live hot values `FIRE_AMBER`. Status pills: Burning `FIRE_ORANGE`, idle `STEEL_SHADE`, cooling/warning `RUST`.

## 9. Checklist for a new texture
1. Colours come only from `palette.py`. 2. 32×32, correct folder and name. 3. Top-left light. 4. 2 px minimum for features. 5. Lit/unlit pair if it burns or runs. 6. Check it in the preview renderer (`tools/render.py`) and in game beside the Firebox.
