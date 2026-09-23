# Historical 4X UI ImageGen prompt set

These assets were created with the built-in ImageGen tool. The direction uses general historical 4X conventions only and deliberately avoids copying Civilization franchise branding, icons, ornaments, or an exact proprietary layout.

## Full-screen UI concept

```text
Use case: ui-mockup
Input images: Image 1 is the current 1920×1080 gameplay screen and the layout/content reference.
Primary request: redesign only the game HUD into an original, shippable historical 4X strategy interface with a map-first presentation. Use high-level genre principles only; do not copy any Civilization franchise logo, leader frame, icon, ornament, or exact proprietary layout.
Asset type: full-screen desktop game UI concept mockup, 16:9 landscape, intended for Unity implementation.
Composition and hierarchy:
- Keep the existing hex map artwork, hex topology, selected turquoise tile, red attack target, terrain, and gameplay state recognizable and unchanged in the center.
- Expand the map visually beneath the HUD so it dominates roughly 85–88% of the screen.
- A slim fixed top empire ribbon: small original kingdom seal and kingdom name at far left; compact resource chips across the center; round/phase/action timer and prestige target grouped at right.
- A compact collapsible phase card at upper left, around one quarter of the current left panel height, showing phase, remaining actions, and concise guidance.
- A contextual selected-tile card at upper right with a dark navy header and warm ivory parchment body; show terrain, production, owner, forces, attack/defense.
- Below it, compact collapsed tabs for ranking and chronicle instead of always-open full-height sections.
- A bottom-center command dock with four categories: construction, army, combat, research; show at most four clear action buttons.
- A single prominent aged-brass “next phase” action at bottom right, visually dominant but not ornate.
- Small map controls remain at upper left of the map.
Visual direction: “royal atlas and kingdom archive”; understated historical strategy, not fantasy RPG and not science fiction.
Color palette: deep ink #0A1822, atlas navy #142D3C, raised navy #1C3A4A, parchment #E8DFC8, raised parchment #F3ECD9, aged brass #AA824A, brass highlight #D2B06C, patina #4B7C75, dark ink text #253239, warm off-white text #F4ECDC.
Materials: subtle dyed leather/navy lacquer, very light paper grain, matte aged brass, restrained 1–2 px borders, small chamfered corners, soft low-opacity shadows. No gems, crowns, glossy gold, neon cyan, thick fantasy frames, excessive filigree, or photorealistic objects.
Typography: clean readable Korean sans-serif, clear hierarchy, no tiny text. Preserve existing Korean wording where legible; do not invent paragraphs. If exact text cannot be preserved, use short neutral Korean labels only.
Constraints: preserve the 1920×1080 functional screen composition and map state; change only the HUD layout and skin; no extra characters, world-map scenery, franchise branding, trademarks, watermark, or decorative clutter. This must look like a practical in-game UI mockup, not concept art.
```

## Secondary navy/brass button

```text
Use case: stylized-concept
Input images: Image 1 is the approved historical 4X UI style reference. Image 2 is the exact wide chamfered button silhouette and proportions to preserve.
Asset type: production-ready game UI button background for Unity 9-slice.
Primary request: create one original secondary action button frame with the exact wide 3:1 silhouette of Image 2, restyled to match Image 1's understated royal-atlas material language.
Composition/framing: one centered horizontal button filling most of a 3:1 landscape canvas, perfectly symmetrical, straight-on orthographic view, generous but minimal transparent padding, consistent border thickness, clean corners suitable for 9-slice scaling.
Style/material: deep atlas navy dyed-leather/lacquer center (#142D3C), very subtle fine paper/leather grain, thin matte aged-brass outer border (#AA824A), one restrained brass highlight line (#D2B06C), tiny patina shadow (#4B7C75), soft internal bevel only. Historical strategy UI, practical and readable.
Constraints: transparent background outside the button; no text, no icon, no emblem, no logo, no watermark, no gems, no crown, no filigree, no neon cyan, no glossy gold, no dramatic lighting, no drop shadow beyond 4 pixels. Preserve Image 2's overall chamfered geometry and aspect ratio; change only its material and palette.
```

## Seven-resource icon atlas

```text
Use case: stylized-concept
Input images: Image 1 is the approved understated historical 4X UI style reference. Image 2 is the current seven-cell resource icon atlas whose exact left-to-right semantic order and spacing must be preserved.
Asset type: production-ready horizontal game UI icon atlas for Unity, seven equal-width cells.
Primary request: redesign all seven icons as an original restrained royal-atlas / kingdom-archive set. Keep exactly seven isolated icons, evenly centered one per cell, in this exact order: 1 wood logs, 2 grain sheaf, 3 cut stone blocks, 4 iron ingots, 5 knowledge manuscript, 6 influence sun seal, 7 prestige laurel star.
Composition/framing: one continuous approximately 2.75:1 horizontal strip matching Image 2, generous clear spacing between cells, every icon same perceived size and centered, readable at 30×30 px, strong simple silhouettes, no overlap.
Style/medium: clean flat painted game UI symbols, 2–3 material tones per icon, thin dark ink outline, tiny muted aged-brass accent only, subtle parchment-map engraving influence, matte finish, minimal internal detail.
Palette: muted natural resource colors, dark ink #253239, aged brass #AA824A, parchment highlight #E8DFC8, small patina #4B7C75. Reduce saturation and gold by at least half relative to Image 2.
Constraints: genuinely transparent alpha behind and between icons; do not draw checkerboard or solid backdrop. No text, labels, cell lines, borders, medallion frames, crown, gemstone, jewel, glossy gold, neon, glow, heavy shadow, franchise logo, trademark, watermark, or extra eighth icon. Preserve the exact seven-item semantic order.
```

The generated resource atlas arrived with a light checkerboard baked into RGB pixels. Unity therefore removes only light neutral pixels connected to the image border at runtime, preserving enclosed icon highlights while producing a clean transparent atlas.
