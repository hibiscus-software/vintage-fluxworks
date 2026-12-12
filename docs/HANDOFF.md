# Vintage Fluxworks: Claude Code handoff (assets package 1)

**Mod:** Vintage Fluxworks · **mod id:** `vintagefluxworks` · **game:** Vintage Story 1.22.7 · **framework:** `net10.0` · **package date:** 2026-12-12

This handoff covers everything in this zip: the **Firebox** (1-block heat source), its **GUI**, and the **Large Firebox** (3×3×3 multiblock, higher tier). The art (shapes, textures, GUI images) is finished. You (Claude Code) write the mod code and the JSON that isn't delivered: blocktypes, lang, recipes. Part A is the overview and build order. Parts B and C are the full per-block specs.

---

# Part A: Overview

## A1. What's in the zip
```
vintagefluxworks/                       <- drop the contents into the root of a fresh mod project
  modinfo.json                          DRAFT (A4)
  assets/vintagefluxworks/
    shapes/block/machine/firebox/       firebox-unlit.json, firebox-lit.json
    shapes/block/machine/largefirebox/  casing, mouth-{unlit,lit}, grate-{unlit,lit}, outlet-{unlit,lit}
    textures/block/material/            shared: brick, archbrick, chamber-{unlit,lit}, fireback-lit, flames-back,
                                        flames-front, coals-{unlit,lit}, steel, grate-{unlit,lit}
    textures/block/machine/largefirebox/ casing, casing-top
    textures/gui/firebox/               flame-full, flame-empty, gauge-frame, gauge-fill
  HANDOFF.md                            this file
  docs/
    TEXTURE-STANDARD.md, palette.png    art rules; follow them for any new art
    firebox-preview.png                 Firebox unlit / lit / front + brick tile
    firebox-gui-mockup.png              GUI burning / unlit
    largefirebox-preview.png            Large Firebox unlit / lit / front
    largefirebox-parts.png              grate (lit), mouth (from behind), casing
  tools/                                Python generators + preview raytracer. Not part of the mod;
                                        keep them out of the release zip.
```
Still **to create** (specs are in Parts B and C): `blocktypes/machine/firebox.json`, `blocktypes/machine/largefirebox/*.json`, `lang/en.json`, recipes, and all C#.

## A2. Conventions
- All shapes face **north (−Z)**. Rotate per `side` variant with `rotateY`.
- Textures are 32×32, and shapes use 16-unit UV space. Shapes reference textures with domain-qualified paths, so blocktypes need no `textures` block.
- Lit and unlit are separate shapes plus block variants (`state`: `unlit`/`lit`), swapped with `ExchangeBlock` so the block entity survives.
- Flame planes are zero-thickness, single-sided, alpha-cutout faces, and need an alpha-tested render pass (see the [VERIFY] list).
- Heat moves **upward only**, through the mod interface `IFluxHeatSource { float Temperature {get;} float GetHeatOutput(BlockFacing toFace); }`. Future machines read it from the block below them.
- Every tunable number lives in blocktype `attributes`.

## A3. Suggested build order
1. **Project setup.** `dotnet new install VintageStory.Mod.BasicTemplate`, create the project, set `net10.0`, copy this zip's `assets/` and `modinfo.json` in, and confirm the mod loads.
2. **Firebox, static.** Write the blocktype (B §5) and lang. Check that it places in 4 facings and that both shapes render with no missing textures. Fix the render pass so the flames cut out cleanly.
3. **Firebox block entity.** Inventory, fuel rule, burn/temperature tick, ignition, lit swap, save/load (B §6.1–6.3).
4. **Heat API.** `IFluxHeatSource` plus vanilla `IHeatSource`. Add a debug block that reads heat from below and prints it.
5. **Firebox GUI** (B §12). Then particles and sound (B §6.5).
6. **Large Firebox parts, static** (C §3–4). Then the structure check (C §5.1–5.2), then burning and heat through the outlet (C §5.3–5.4), then the GUI changes (C §5.5).
7. **Recipes last**, after the person confirms ingredients (B §9, C §5.7).

## A4. modinfo.json (draft, included in the zip)
See B §10. Version `0.1.0`, `type: code`, dependency `game: 1.22.7`.

## A5. Open [VERIFY] items (best guesses; check against the 1.22.7 API and assets)
| # | Item | Where |
|---|---|---|
| 1 | Render pass for alpha-cutout flame planes (`OpaqueNoCull` guessed) | B §5, C §3 |
| 2 | `rotateY` per side (N 0, E 270, S 180, W 90) | B §5 |
| 3 | Sound asset paths (rock place/break/hit, fire loop `game:sounds/environment/fireplace`) | B §5, B §6.5 |
| 4 | `lightHsv` values: tune in game | B §5, C §4 |
| 5 | `HorizontalOrientable` `dropBlockFace` property | B §5 |
| 6 | Ignition interface names (`IIgnitable`, `OnTryIgniteBlock`) | B §6.1 |
| 7 | `CollectibleObject.GetCombustibleProperties(...)` signature (new in 1.22) | B §6.2 |
| 8 | Vanilla `IHeatSource.GetHeatStrength` signature and typical values | B §6.3 |
| 9 | GUI: PNG → Cairo surface helper name; `capi.Gui.Icons.DrawFlame` fallback | B §12.3 |
| 10 | Creative tab lang key format (`tabname-<code>`) | B §8 |
| 11 | 1.22 grid recipe format (tags rework) and vanilla item codes for bricks, iron plate, bars | B §9, C §5.7 |
| 12 | `HighlightBlocks` signature for showing missing multiblock parts | C §5.1 |

## A6. Not decided yet (ask the person)
- Recipe ingredients (drafts in B §9 and C §5.7).
- Final heat balance. The HU numbers are placeholders until the first consumer (boiler, engine) exists.

---

# Part B: Firebox (single block) + GUI

## Handoff: Firebox block (Vintage-Fluxworks, Vintage Story 1.22.7)

**For:** Claude Code, implementing the code side.
**From:** the asset thread, which made the shapes, textures, and this spec. Shapes and textures are final unless the person asks for changes. Everything else here is a spec you implement.

Items marked **[VERIFY]** are my best guess and need checking against the 1.22.7 game assets/API (decompile `VintagestoryAPI.dll` / `VSSurvivalMod.dll`, or grep the game's `assets/survival` folder) before relying on them.

---

### 1. What the Firebox is

The first power-generation block. You load it with coal-grade fuel and light it. It then burns the fuel, heats up toward the fuel's burn temperature, and gives off **heat** that later machines (boiler, Stirling engine, etc.) placed **directly on top** of it will draw from. The top face is an iron grate for that reason.

- Full 1×1×1 block. Its front (a brick-arched fire mouth) faces the player when placed.
- Two visual states: `unlit` (cold black coals, dark grate slots) and `lit` (glowing coals, orange grate slots, glow on the chamber, block emits light).
- Right-click opens a small GUI with one fuel slot plus temperature and burn readouts.

### 2. Project facts

| Item | Value |
|---|---|
| Mod id | `vintagefluxworks` (VS mod ids allow only lowercase letters and digits, so no hyphen) |
| Display name | Vintage Fluxworks (repo/zip may be `Vintage-Fluxworks`) |
| Game version | 1.22.7 |
| Target framework | `net10.0` (1.22 templates use .NET 10; `dotnet new install VintageStory.Mod.BasicTemplate`, then use its template) |
| Mod type | `code` |

### 3. Files delivered and files to create

```
assets/vintagefluxworks/
  shapes/block/machine/firebox/
    firebox-unlit.json        DELIVERED
    firebox-lit.json          DELIVERED  (same geometry, lit textures + face glow)
  textures/block/material/       (shared materials, also used by the Large Firebox)
    brick.png                 DELIVERED  dark brown brick masonry (outer walls)
    archbrick.png             DELIVERED  darker voussoir brick with black joints (arch rings)
    chamber-unlit.png         DELIVERED  soot-blackened brick (fire chambers; Firebox back wall when unlit)
    chamber-lit.png           DELIVERED  soot brick tinted red toward the bottom
    fireback-lit.png          DELIVERED  lit back wall: deep red with painted flames
    flames-back.png           DELIVERED  RGBA cutout flame layer (rear plane)
    flames-front.png          DELIVERED  RGBA cutout flame layer (front plane, shorter)
    coals-unlit.png           DELIVERED  cold coal lumps
    coals-lit.png             DELIVERED  glowing coal lumps
    steel.png                 DELIVERED  riveted olive-steel plate with a rust seam
    grate-unlit.png           DELIVERED  heat grate, dark slots
    grate-lit.png             DELIVERED  heat grate, glowing slots
  textures/gui/firebox/
    flame-full.png, flame-empty.png, gauge-frame.png, gauge-fill.png   DELIVERED  (section 12)
  blocktypes/machine/firebox.json   TO CREATE (draft in section 5)
  lang/en.json                       TO CREATE (section 8)
  recipes/grid/firebox.json          TO CREATE (section 9, optional for first pass)
src/ (C#)                            TO CREATE (section 6)
modinfo.json                         TO CREATE (section 10)
```

All art follows `docs/TEXTURE-STANDARD.md` (shipped alongside this file). `tools/` holds the Python generators that produced the shapes, textures, and preview. They aren't part of the mod; keep them out of the release zip (or out of the repo, your call).

### 4. Shape and texture notes

- Format: standard VS shape JSON (`textureWidth/Height: 16`, `elements[]` with `from/to/faces`). Opens in VS Model Creator.
- **Front faces north (-Z).** That's the vanilla convention for `HorizontalOrientable` blocks; rotate with `rotateY` per side variant.
- No element rotations, no animations, no attachment points.
- Geometry: brick body, a 3-unit-deep front wall with a stepped round-arch fire mouth (opening 8 units wide, about 9 tall), a brick arch ring standing 1 unit proud (z -1..0, so it extends 1 unit past the block's north bound), coal bed with lumps on the hearth, and a 2-unit steel cap band whose top is the heat grate. Keep `selectionBox`/`collisionBox` as the default full cube.
- **Lit shape only:** two zero-thickness flame planes (`FlamesBack` at z 2.6, `FlamesFront` at z 1.2), north face only, using RGBA cutout textures. They need alpha-tested rendering (see `renderpass` in section 5).
- Texture codes used in the shape: `brick`, `archbrick`, `chamber`, `back`, `coals`, `steel`, `grate`, plus `flamesback` and `flamesfront` in the lit shape. The shapes already point at domain-qualified paths (`vintagefluxworks:block/material/...`), so the blocktype does not need a `textures` block. If you add one, use those same codes.
- Textures are **32×32 px**, the same density as vanilla VS block textures (UVs are in 16-unit space, so this works with no changes).
- Lit glow: `firebox-lit.json` sets per-face `glow` (flames and coals 255, back wall 200, chamber walls 80, top grate 60). Glow only makes faces self-lit; actual light comes from `lightHsv` in the blocktype.
- The lit state is static. Flicker and flames come from particles in code (section 6.5).

### 5. Blocktype JSON (draft)

`assets/vintagefluxworks/blocktypes/machine/firebox.json`

```json
{
  "code": "firebox",
  "class": "vintagefluxworks.BlockFirebox",
  "entityClass": "vintagefluxworks.Firebox",
  "variantgroups": [
    { "code": "state", "states": ["unlit", "lit"] },
    { "code": "side", "loadFromProperties": "abstract/horizontalorientation" }
  ],
  "behaviors": [ { "name": "HorizontalOrientable", "properties": { "dropBlockFace": "north" } } ],
  "creativeinventory": { "general": ["firebox-unlit-north"], "vintagefluxworks": ["firebox-unlit-north"] },
  "shapeByType": {
    "*-north": { "base": "vintagefluxworks:block/machine/firebox/firebox-{state}", "rotateY": 0 },
    "*-east":  { "base": "vintagefluxworks:block/machine/firebox/firebox-{state}", "rotateY": 270 },
    "*-south": { "base": "vintagefluxworks:block/machine/firebox/firebox-{state}", "rotateY": 180 },
    "*-west":  { "base": "vintagefluxworks:block/machine/firebox/firebox-{state}", "rotateY": 90 }
  },
  "renderpass": "OpaqueNoCull",
  "blockmaterial": "Brick",
  "resistance": 3.5,
  "requiredMiningTier": 1,
  "sideopaque": { "all": false },
  "sidesolid": { "all": true },
  "lightAbsorption": 0,
  "lightHsvByType": { "*-lit-*": [4, 6, 13] },
  "drops": [ { "type": "block", "code": "vintagefluxworks:firebox-unlit-north" } ],
  "sounds": {
    "place": "game:block/rock-place",
    "break": "game:block/rock-break",
    "hit":   "game:block/rock-hit",
    "walk":  "game:walk/stone"
  },
  "attributes": {
    "fuelMinBurnTemperature": 1100,
    "burnDurationMultiplier": 6.0,
    "heatingRatePerSecond": 8.0,
    "coolingRatePerSecond": 4.0,
    "heatOutputPerDegree": 0.01,
    "minWorkingTemperature": 200,
    "requiresIgnition": true
  }
}
```

**[VERIFY]** `renderpass`: the flame planes need alpha cutout. `OpaqueNoCull` is my guess (it's what leaf-like blocks use). If flames render as black rectangles or not at all, try the default pass or `Transparent`, and check how vanilla's firepit/forge render fire. **[VERIFY]** `rotateY` per side (vanilla commonly uses north 0, east 270, south 180, west 90, but confirm by placing it facing each way). **[VERIFY]** sound asset paths. **[VERIFY]** `lightHsv` value; tune in game to roughly a firepit's brightness. **[VERIFY]** `dropBlockFace` property name on `HorizontalOrientable`. If it's wrong, remove it and use the `drops` entry alone. Placement must always drop the `unlit-north` item, even when broken while lit.

### 6. Code spec

Namespace suggestion: `VintageFluxworks`. Register in a `ModSystem`:

```csharp
api.RegisterBlockClass("vintagefluxworks.BlockFirebox", typeof(BlockFirebox));
api.RegisterBlockEntityClass("vintagefluxworks.Firebox", typeof(BlockEntityFirebox));
```

Use the domain-prefixed class names exactly as in the blocktype.

#### 6.1 `BlockFirebox : Block`
- `OnBlockInteractStart`: hand off to the block entity (open GUI). If the player holds an igniter (torch, firestarter) and `requiresIgnition`, let the ignition path run instead of opening the GUI. Vanilla firepit/forge ignition uses `IIgnitable` on the BE with `OnTryIgniteBlock`/`OnTryIgniteBlockOver` **[VERIFY 1.22 names]**.
- `GetPlacedBlockInfo`: append temperature and remaining fuel for the look-at tooltip.
- Swap between `-unlit-` and `-lit-` with `api.World.BlockAccessor.ExchangeBlock(newId, Pos)`. That keeps the block entity, unlike `SetBlock`.

#### 6.2 `BlockEntityFirebox : BlockEntityOpenableContainer`
Inventory: one slot, `InventoryGeneric(1, "firebox-0", api)` (use the real `InventoryClassName` pattern, e.g. `"vintagefluxworks-firebox"`). The slot only accepts valid fuel (below).

**Valid fuel** = an item whose `CombustibleProps` is not null and whose `BurnTemperature >= fuelMinBurnTemperature` (1100). In 1.22, `CollectibleObject.GetCombustibleProperties(...)` exists and is the preferred way to read it **[VERIFY signature]**. That rule gives "burns coal" without hardcoding codes:

| Fuel (vanilla) | Burn temp °C | Burn duration s | In Firebox (×6) |
|---|---|---|---|
| Charcoal | 1300 | 40 | 4 min |
| Brown coal (lignite) | 1100 | 77 | 7.7 min |
| Black coal (bituminous) | 1200 | 84 | 8.4 min |
| Anthracite | 1200 | 196 | 19.6 min |
| Coke | 1340 | 40 | 4 min |

Peat (900), contaminated coal (900), and wood are rejected. (Values from the official wiki Fuel page; re-read from `CombustibleProps` at runtime anyway.)

**State (persist in `ToTreeAttributes`/`FromTreeAttributes`, sync to client via `MarkDirty()`):**
- `float temperature` (°C, starts at ambient ~20)
- `float burnTimeLeft` (s) and `float burnTimeTotal` (s)
- `float fuelBurnTemp` (°C) of the piece currently burning
- `bool lit`

**Tick (server, every 500 ms via `RegisterGameTickListener`):**
1. If `lit` and `burnTimeLeft <= 0`: if the slot has valid fuel, take 1, set `burnTimeTotal = burnTimeLeft = BurnDuration * burnDurationMultiplier`, `fuelBurnTemp = BurnTemperature`. Otherwise set `lit = false`.
2. If burning: `temperature = min(fuelBurnTemp, temperature + heatingRatePerSecond * dt)` and `burnTimeLeft -= dt`.
3. If not burning: `temperature = max(ambient, temperature - coolingRatePerSecond * dt)`.
4. Block variant: `lit` → `-lit-`, else `-unlit-` (only call `ExchangeBlock` on change).
5. `MarkDirty()` only when a value the client shows changed noticeably (e.g. temperature moved ≥1 °C, lit flipped), to keep network traffic low.

Ignition: when `requiresIgnition` is true, an unlit Firebox with fuel needs a torch/firestarter to set `lit = true`. Once lit, it keeps feeding itself from the slot until empty. If false, it lights itself whenever valid fuel is present.

#### 6.3 Heat output API (for future machines)
Define a small mod interface so later blocks don't depend on the Firebox class:

```csharp
public interface IFluxHeatSource
{
    /// Current temperature in °C.
    float Temperature { get; }
    /// Heat units per second offered to a consumer on the given face. 0 when cold.
    float GetHeatOutput(BlockFacing toFace);
}
```

Firebox implementation: output only to `BlockFacing.UP`. `heat = temperature >= minWorkingTemperature ? (temperature - minWorkingTemperature) * heatOutputPerDegree : 0` (charcoal at 1300 °C → 11 HU/s with the defaults). A consumer above reads `BlockAccessor.GetBlockEntity(pos.DownCopy()) as IFluxHeatSource`. Heat is not stored or depleted by consumers in this first pass. Balancing comes when the first consumer exists.

Also implement vanilla `IHeatSource` so players and beehive/warmth logic feel it like a firepit: `float GetHeatStrength(IWorldAccessor world, BlockPos heatSourcePos, BlockPos heatReceiverPos)`, returning roughly `lit ? 10 : clamp(temperature/100, 0, 5)` **[VERIFY interface signature and typical firepit values in 1.22]**.

#### 6.4 GUI: `GuiDialogFirebox : GuiDialogBlockEntity`
See `docs/firebox-gui-mockup.png` (left: burning, right: unlit) and section 12 for the full spec. Summary: vanilla dialog chrome, a pixel-art flame that drains as fuel burns, the fuel slot, a thermometer gauge, and text readouts with a status pill. Standard open/close packets come from `BlockEntityOpenableContainer` (`OnPlayerRightClick`, `OnReceivedClientPacket`).

#### 6.5 Client effects
- While lit: spawn a few smoke particles above the top grate and occasional ember sparks at the mouth (mouth centre is at local (8, 5, -0.5) in shape units, i.e. (0.5, 0.31, -0.03) in block units, rotated with the block's side). Copy vanilla firepit particle props as a starting point.
- Looping fire sound while lit, e.g. `game:sounds/environment/fireplace` **[VERIFY path]**, started/stopped on lit change via `ILoadedSound`. Volume ~0.4, range ~8 blocks.

### 7. Tunables
All numbers in `attributes` (section 5) are read in `Initialize` from `Block.Attributes`, so they can be balanced without recompiling.

### 8. Lang: `assets/vintagefluxworks/lang/en.json`

```json
{
  "block-firebox-*": "Firebox",
  "blockdesc-firebox-*": "Burns coal-grade fuel to produce heat. Machines placed on top draw heat from its grate.",
  "tabname-vintagefluxworks": "Vintage Fluxworks",
  "firebox-title": "Firebox",
  "firebox-temperature": "Temperature: {0}°C",
  "firebox-heatoutput": "Heat output: {0} HU/s",
  "firebox-burntime": "Burning: {0}s left",
  "firebox-needsignition": "Unlit. Light it with a torch or firestarter.",
  "firebox-invalidfuel": "Only coal-grade fuel burns hot enough (1100°C or more)."
}
```
In code, use `Lang.Get("vintagefluxworks:firebox-temperature", ...)`. **[VERIFY]** the creative tab lang key format (`tabname-<code>`).

### 9. Recipe (draft, optional for first pass)
Grid, 3×3:
```
B B B
B G B
B P B
```
- `B` = fired clay bricks
- `G` = iron grate or iron bars (or a metal plate)
- `P` = iron metal plate

The 1.22 recipe system was reworked to support tags. **[VERIFY]** the current grid recipe JSON shape and the vanilla item codes for fired bricks and iron plate before writing this file. Ask the person if the ingredients should be different.

### 10. modinfo.json
```json
{
  "type": "code",
  "modid": "vintagefluxworks",
  "name": "Vintage Fluxworks",
  "authors": ["Cody Wellman"],
  "description": "Power generation and automation.",
  "version": "0.1.0",
  "dependencies": { "game": "1.22.7" }
}
```

### 11. Done when
- [ ] Block appears in the creative tab, places facing the player, and shows the fire mouth on the front for all 4 directions.
- [ ] Textures load with no missing-texture (pink/black) faces, in both states. Check the client log for shape/texture warnings.
- [ ] Right-click opens the GUI. Coal-grade fuel goes into the slot. Wood/peat is refused.
- [ ] Lighting it switches to the lit model, gives off light, shows particles, and plays the loop.
- [ ] Temperature climbs toward the fuel's burn temperature and falls back after fuel runs out, at which point the block reverts to unlit.
- [ ] State survives a save/reload and a chunk unload/reload.
- [ ] Breaking it drops the unlit block and the fuel in the slot.
- [ ] A test block entity above can read `IFluxHeatSource.GetHeatOutput(BlockFacing.UP)`.

### 12. GUI spec (Firebox dialog)

Mockup: `docs/firebox-gui-mockup.png`. Left is burning (7 charcoal, 1,046 °C rising toward 1,300 °C). Right is unlit. The mockup is drawn at 2× and approximates vanilla chrome. In game, use the real vanilla elements so it matches every other VS dialog.

#### 12.1 Assets (delivered)
```
assets/vintagefluxworks/textures/gui/firebox/
  flame-full.png    16×16 RGBA  burning flame (fire ramp)
  flame-empty.png   16×16 RGBA  same silhouette in soot tones (drawn underneath)
  gauge-frame.png   12×64 RGBA  steel thermometer frame with an empty soot channel and tick marks every 1/6
  gauge-fill.png    12×64 RGBA  fire-ramp fill (dark red at bottom → white-yellow at top), same footprint as the frame
```
The inner channel of both gauge textures is x 3..8, y 3..60 (the fill only has pixels there). Scale all of them with **nearest-neighbour** so they stay crisp.

#### 12.2 Layout (unscaled GUI units; dialog content ≈ 360 × 146 below the title bar)
| Element | Bounds (x, y, w, h) relative to content area | Composer call |
|---|---|---|
| Background + title "Firebox" | fill, with padding | `AddShadedDialogBG(ElementBounds.Fill)`, `AddDialogTitleBar(Lang.Get("vintagefluxworks:firebox-title"), OnTitleBarClose)` |
| Burn flame | 24, 12, 40, 40 | `AddDynamicCustomDraw(bounds, OnDrawFlame, "flame")` |
| Fuel slot | 20, 66, 48, 48 | `AddItemSlotGrid(Inventory, SendInvPacket, 1, new[] {0}, bounds, "fuelslot")` |
| "Fuel" label | under slot, 9 pt | `AddStaticText(..., CairoFont.WhiteSmallText())` (dim colour) |
| Thermometer | 96, 10, 18, 108 | `AddDynamicCustomDraw(bounds, OnDrawGauge, "gauge")` |
| Scale labels 0/500/1000/1500 and "°C" | right of gauge, 8 pt | static text, or drawn inside `OnDrawGauge` |
| "Temperature" + value | 160, 12 | `AddStaticText` (label) + `AddDynamicText(..., "temp")` with a large bold font; value turns amber (`#e8902c`) while lit |
| Fuel line ("Charcoal burns at 1,300 °C" / "No fuel burning") | 160, 46 | `AddDynamicText(..., "fuelinfo")` |
| "Heat output" + value (HU/s) | 160, 66 | `AddStaticText` + `AddDynamicText(..., "heat")` |
| "Burn time" + value (m:ss left / "-") | 160, 100 | `AddStaticText` + `AddDynamicText(..., "burntime")` |
| Status pill | 160, 118, to right edge, 18 | `AddDynamicCustomDraw(..., OnDrawStatus, "status")` (rounded rect + text), or `AddInset` + `AddDynamicText` for v1 |

#### 12.3 Drawing
- **Flame:** draw `flame-empty` scaled 40×40. Then draw `flame-full` clipped to the bottom `burnTimeLeft / burnTimeTotal` of the box, so it drains from the top as fuel burns. Show nothing when not lit. Load the PNGs once into Cairo surfaces (e.g. `GuiElement.getImageSurfaceFromAsset(capi, loc)` **[VERIFY name]**). Set the Cairo filter to nearest (`pattern.Filter = Filter.Nearest`). If loading PNGs gets in the way, `capi.Gui.Icons.DrawFlame` (used by the vanilla firepit dialog **[VERIFY]**) is an acceptable fallback.
- **Gauge:** draw `gauge-frame`, then `gauge-fill` clipped from the bottom to `temperature / 1500` of the inner channel. When a fuel piece is burning, draw a small amber triangle (`#e8902c`) on the left of the gauge at `fuelBurnTemp / 1500`. Scale max is 1500 °C (fixed, covers coke at 1340).
- **Status pill:** `Burning` = `#c4561c`. `Unlit` = `#45433a` with the text "Unlit: light it with a torch" when fuel is present, or "Unlit: add coal" when the slot is empty. `Cooling` = `#6e4a30` when not lit but above 100 °C. Text is bold, 9 pt, `#e8dcc8`.
- Text colours: labels `#a09280` (dim), values `#e8dcc8`.

#### 12.4 Updating
- The client BE calls `dialog.Update()` from `FromTreeAttributes` when the dialog is open. `Update()` sets the dynamic texts (`GetDynamicText("temp").SetNewText(...)`) and calls `Redraw()` on the three custom-draw elements.
- Don't recompose the dialog on updates. Only redraw the dynamic parts.
- Number formatting: temperature as a whole number with a thousands separator, heat to 1 decimal place, burn time as m:ss.

#### 12.5 Extra lang keys
```json
"firebox-fuel": "Fuel",
"firebox-temperature-label": "Temperature",
"firebox-heat-label": "Heat output",
"firebox-burntime-label": "Burn time",
"firebox-fuelinfo": "{0} burns at {1} °C",
"firebox-nofuel": "No fuel burning",
"firebox-timeleft": "{0} left",
"firebox-status-burning": "Burning",
"firebox-status-cooling": "Cooling",
"firebox-status-unlit-ignite": "Unlit: light it with a torch",
"firebox-status-unlit-empty": "Unlit: add coal"
```


---

# Part C: Large Firebox (3×3×3 multiblock)

## Handoff: Large Firebox (3×3×3 multiblock), Vintage Fluxworks, VS 1.22.7

**For:** Claude Code. **Read first:** Part B. The Large Firebox reuses its fuel logic, `IFluxHeatSource`, GUI, lang style and conventions. This file only covers what's different. Items marked **[VERIFY]** need checking against 1.22.7.

Previews: `docs/largefirebox-preview.png` (unlit, lit, front at eye level) and `docs/largefirebox-parts.png` (lit grate, mouth from behind, casing).

---

### 1. Concept
A higher tier of the Firebox. The player builds a 3×3×3 brick-and-steel structure around a hollow centre, with a **mouth** (the controller) in the middle of the front face and a **heat outlet** grate in the middle of the top. It holds more fuel, uses it more efficiently, and puts out about 5× the heat of the single Firebox, from the outlet's top face. The single Firebox stays as the early-game heat source.

### 2. Structure
Shown for a mouth facing **north**. North is −Z, so "behind" the mouth is +Z. Offsets are relative to the mouth block. x is left/right, y is up, z is depth.

```
Layer y=+1 (top)         Layer y=0 (middle)        Layer y=-1 (bottom)
z=2  C C C               z=2  C C C                z=2  C C C
z=1  C O C               z=1  C G C                z=1  C C C
z=0  C C C               z=0  C M C   <- front     z=0  C C C
     x=-1 0 +1                x=-1 0 +1                 x=-1 0 +1
```
- `M` mouth (controller, 1). It's where the player places the first block and interacts.
- `G` grate (1). It's the fire bed in the hollow centre.
- `O` outlet (1). It's top-centre, and consumers sit **on top of it** (y=+2).
- `C` casing (24).

Offsets list (`w`: 1 = casing, 2 = grate, 3 = outlet), north-facing; rotate for other facings:
```json
[{"x":-1,"y":-1,"z":0,"w":1},{"x":0,"y":-1,"z":0,"w":1},{"x":1,"y":-1,"z":0,"w":1},
 {"x":-1,"y":-1,"z":1,"w":1},{"x":0,"y":-1,"z":1,"w":1},{"x":1,"y":-1,"z":1,"w":1},
 {"x":-1,"y":-1,"z":2,"w":1},{"x":0,"y":-1,"z":2,"w":1},{"x":1,"y":-1,"z":2,"w":1},
 {"x":-1,"y":0,"z":0,"w":1},{"x":1,"y":0,"z":0,"w":1},
 {"x":-1,"y":0,"z":1,"w":1},{"x":0,"y":0,"z":1,"w":2},{"x":1,"y":0,"z":1,"w":1},
 {"x":-1,"y":0,"z":2,"w":1},{"x":0,"y":0,"z":2,"w":1},{"x":1,"y":0,"z":2,"w":1},
 {"x":-1,"y":1,"z":0,"w":1},{"x":0,"y":1,"z":0,"w":1},{"x":1,"y":1,"z":0,"w":1},
 {"x":-1,"y":1,"z":1,"w":1},{"x":0,"y":1,"z":1,"w":3},{"x":1,"y":1,"z":1,"w":1},
 {"x":-1,"y":1,"z":2,"w":1},{"x":0,"y":1,"z":2,"w":1},{"x":1,"y":1,"z":2,"w":1}]
```

### 3. Delivered assets
```
assets/vintagefluxworks/
  shapes/block/machine/largefirebox/
    casing.json                     full cube
    mouth-unlit.json / mouth-lit.json   controller: 4-unit-thick front wall with a tall round arch (opening 12 wide,
                                    ~13 tall), proud arch ring, steel sill and keystone; behind the wall the block is
                                    open chamber (floor + ceiling slabs) holding the front of the fire bed;
                                    lit adds two flame planes
    grate-unlit.json / grate-lit.json   iron grate on 4 legs with a stepped coal mound; lit adds an X of flame planes
                                    plus a front flame plane
    outlet-unlit.json / outlet-lit.json casing sides, heat grate on top, chamber texture underneath (glows when lit)
  textures/block/machine/largefirebox/
    casing.png                      heavy-shaded brick between two riveted steel bands (stacking forms continuous bands)
    casing-top.png                  riveted steel plate with a centre seam (top/bottom of casing)
  textures/block/material/          shared with the Firebox (brick, archbrick, chamber, coals, flames, steel, grate)
```
Notes:
- Front faces north. Rotate with `rotateY` per side, as for the Firebox.
- The mouth's arch ring, sill and keystone stand up to 1.5 units proud of the north face. Keep the selection and collision boxes as a full cube.
- Flame planes need the same alpha-cutout render pass as the Firebox (`renderpass` **[VERIFY]**).
- Casing is a normal opaque full cube. The mouth, grate and outlet should be `sideopaque: false`. The outlet can stay solid on all sides.

### 4. Blocktypes (drafts)
All in `blocktypes/machine/largefirebox/`. Codes are `largefirebox-<part>`.

| Block | Variants | Class / entity | Notes |
|---|---|---|---|
| `largefirebox-casing` | none | plain `Block` | Drops itself. Resistance like brick. `requiredMiningTier: 2`. |
| `largefirebox-mouth` | `state` unlit/lit × `side` (horizontalorientation) | `vintagefluxworks.BlockLargeFireboxMouth` / entity `vintagefluxworks.LargeFirebox` | `HorizontalOrientable`. `lightHsvByType` lit `[4, 6, 14]`. Drops `-unlit-north`. Holds the inventory and all state. |
| `largefirebox-grate` | `state` unlit/lit | plain `Block` | Not solid, not opaque. `lightHsvByType` lit `[4, 6, 16]`. Swapped by the controller with `ExchangeBlock`. |
| `largefirebox-outlet` | `state` unlit/lit | `vintagefluxworks.BlockLargeFireboxOutlet` / entity `vintagefluxworks.LargeFireboxOutlet` | Its BE implements `IFluxHeatSource` by forwarding to the controller (it stores the controller position). |

Mouth `attributes` (tunables):
```json
"attributes": {
  "fuelSlots": 4,
  "fuelMinBurnTemperature": 1100,
  "burnDurationMultiplier": 8.0,
  "insulationBonusTemp": 100,
  "heatingRatePerSecond": 4.0,
  "coolingRatePerSecond": 1.5,
  "heatOutputPerDegree": 0.05,
  "minWorkingTemperature": 200,
  "structureCheckIntervalMs": 3000,
  "requiresIgnition": true
}
```
These numbers make charcoal at 1,300 °C (target 1,400 °C with insulation) give about 60 HU/s, against 11 for the small Firebox, with each piece lasting 8× vanilla (5.3 min). That's about 5.5× the heat and better fuel efficiency. These are placeholders until the first consumer exists.

### 5. Code spec

#### 5.1 Structure check
Implement the check yourself. It's about 30 lines and avoids depending on how vanilla `MultiblockStructure` handles wildcard codes and variants:
1. Rotate the offset list by the mouth's facing (north 0°, east 90°, south 180°, west 270°, rotating x/z around y). Do this once in `Initialize`.
2. For each offset, read the block at `Pos + offset` and match by code path **prefix**: w1 → `largefirebox-casing`, w2 → `largefirebox-grate-`, w3 → `largefirebox-outlet-`, all in the `vintagefluxworks` domain. Count the mismatches.
3. Run it on a server tick every `structureCheckIntervalMs`, and immediately when a part notifies the controller (below). Cache `bool formed` and `int missing`, and sync both to the client.
4. On `formed → false`: set `lit = false`, swap the grate and outlet to unlit, and clear the outlet's controller link. The fuel stays in the mouth.
5. On `formed → true`: set the outlet BE's controller position.

Optional, nice to have: on sneak + right-click with an empty hand while unformed, highlight the missing positions with `IWorldAccessor.HighlightBlocks(player, slotId, positions, colors)` **[VERIFY signature]**, and clear the highlights after 10 s or on the next click. Vanilla `MultiblockStructure.HighlightIncompleteParts` is the reference implementation.

#### 5.2 Part notifications
Casing, grate and outlet override `OnNeighbourBlockChange` or `OnBlockRemoved`, or simpler: the controller re-checks when any block in its 3×3×3 changes. Easiest correct approach: in `OnBlockRemoved` of each part, search the 3×3×3 neighbourhood for a `BlockEntityLargeFirebox` and call `MarkStructureDirty()`. Placement is covered by the periodic check.

#### 5.3 Burning
Same as the Firebox (Part B §6.2), with these differences:
- `fuelSlots` (4) slots. Burn one item at a time, pulling from the first non-empty slot.
- Target temperature is `fuelBurnTemp + insulationBonusTemp`.
- It can only be lit or burn while `formed`.
- Lit state swaps **three** blocks: the mouth (keeping its side), the grate, and the outlet.
- Particles: smoke rises from the outlet's top face (only if the block above is air). Embers and sparks at the mouth opening (mouth-local (8, 6, −0.5)).
- Sound: the same fire loop at a higher volume (~0.6) and range (~12).

#### 5.4 Heat output
`IFluxHeatSource` is offered **only by the outlet, on its UP face**, using the controller's temperature: `(T − minWorkingTemperature) × heatOutputPerDegree` when formed, otherwise 0. The mouth itself offers no heat. Also implement vanilla `IHeatSource` on the mouth for warmth (about 2× the Firebox's value).

#### 5.5 GUI
Reuse `GuiDialogFirebox` with a "large" mode (or subclass it):
- Title "Large Firebox".
- **2×2 fuel slot grid** (`AddItemSlotGrid(inv, ..., 2, new[] {0,1,2,3}, ...)`) instead of the single slot. The flame sits above it as before, and the dialog grows by one slot row.
- Thermometer scale 0 to 1,600 °C.
- An extra line under the status pill: "Structure complete" (dim), or "Incomplete: {N} blocks missing (sneak-click the mouth to show)" in `RUST`.
- A new status, `Unformed` (pill colour `#4c301f`), which takes priority over the others.

#### 5.6 Lang
```json
"block-largefirebox-casing": "Firebox Casing",
"block-largefirebox-mouth-*": "Large Firebox Mouth",
"block-largefirebox-grate-*": "Firebox Grate",
"block-largefirebox-outlet-*": "Heat Outlet",
"blockdesc-largefirebox-mouth-*": "Controller of the Large Firebox. Build a 3×3×3 of Firebox Casing around a Firebox Grate, with this in the middle of the front and a Heat Outlet in the middle of the top.",
"largefirebox-title": "Large Firebox",
"largefirebox-structure-ok": "Structure complete",
"largefirebox-structure-missing": "Incomplete: {0} blocks missing (sneak-click the mouth to show)",
"firebox-status-unformed": "Unformed"
```

#### 5.7 Recipes (draft, **[VERIFY]** item codes and the 1.22 recipe format)
- Casing ×4: 4 fired bricks around 1 iron plate, plus mortar if 1.22 has a suitable item.
- Mouth: a **Firebox** in the centre, surrounded by casing. This gives a progression link from the small Firebox.
- Grate: iron bars or rods in a grid, plus 2 iron plates.
- Outlet: casing plus 1 iron plate plus 1 iron bars.
Ask the person to confirm the ingredients.

### 6. Done when
- [ ] All four parts are placeable and show correct textures in both states and all mouth facings.
- [ ] Building the full structure flips it to formed within about 3 s. Removing any block un-forms it and puts the fire out.
- [ ] A wrong block at any offset (e.g. vanilla brick instead of casing) keeps it unformed. The GUI shows the missing count, and sneak-click highlights the missing blocks.
- [ ] Lit: the mouth shows fire through the arch, the grate and outlet glow, smoke rises from the outlet, and it gives off light.
- [ ] A test consumer on top of the outlet reads `IFluxHeatSource` heat, and reads 0 when unformed or cold.
- [ ] It works facing all 4 directions (offsets rotated).
- [ ] State survives save/reload. Breaking the mouth drops its fuel.
