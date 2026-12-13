# Monolith — Icon Brief for Sparky

Hi Sparky! 👋 Monolith is our 3D asset studio for game makers (think "Blender, but only the parts
a game artist needs"). It has a dark navy UI with a violet accent. We need a set of UI icons for it.
This document lists them all, what each one represents, and the technical rules so they drop
straight into the app.

## Style and technical rules

| Rule | Value |
|---|---|
| Format | **SVG**, one file per icon |
| Canvas | **24 × 24** viewBox, keep ~2 px padding (draw inside 20 × 20) |
| Style | **Outline / line icons**, consistent stroke weight (~1.75 px at 24 px), rounded caps and joins |
| Colour | **Single colour**, use `currentColor` (no hard-coded fills). The app tints them: grey normally, white when active, violet when highlighted |
| Fills | Small solid accents are fine (e.g. a filled dot or a selected face), but keep them `currentColor` too |
| Legibility | Must still read at **16 × 16**. No text or letters inside icons, no fine detail |
| Consistency | Same perspective for all 3D-ish shapes (a gentle isometric cube is our "object" motif) |
| Naming | `kebab-case.svg`, exactly the names in the tables below (e.g. `tool-move.svg`) |
| Familiarity | Blender users should recognise tools at a glance. Similar ideas are good, but don't copy Blender's icons |

For reference, the mood is "modern pro tool": clean, slightly soft, like the concept mockup in
`devlog/public/images/noor-mockup.webp`.

---

## 1. Toolbar tools (left strip) — **highest priority**

These are on screen right now as placeholder shapes I drew myself.

| File | Tool | What it should suggest |
|---|---|---|
| `tool-select.svg` | Select | Classic mouse cursor arrow |
| `tool-select-box.svg` | Box select | Dashed rectangle, maybe with a small cursor in the corner |
| `tool-select-lasso.svg` | Lasso select | Freehand dashed loop |
| `tool-move.svg` | Move | Four-way arrow cross |
| `tool-rotate.svg` | Rotate | Circular arrow (about ¾ of a circle with an arrowhead) |
| `tool-scale.svg` | Scale | Diagonal two-headed arrow from a small square to a big corner |
| `tool-transform.svg` | Transform (move + rotate + scale combined) | Combination of the three above, simplified |
| `tool-add-primitive.svg` | Add object | Cube with a small "+" badge |
| `tool-paint.svg` | Paint | Paint brush |
| `tool-measure.svg` | Measure | Ruler or measuring tape |
| `tool-annotate.svg` | Annotate | Pencil leaving a squiggle |

## 2. Mesh editing tools (Edit Mode) — **next up**

| File | Tool | What it should suggest |
|---|---|---|
| `tool-extrude.svg` | Extrude | A face being pulled out of a box, arrow pointing outwards |
| `tool-inset.svg` | Inset | A square face with a smaller square inside it |
| `tool-bevel.svg` | Bevel | A cube corner/edge that's been chamfered (cut at an angle) |
| `tool-loop-cut.svg` | Loop cut | A box with a highlighted ring line going around its middle |
| `tool-knife.svg` | Knife | A knife blade cutting a line across a face |
| `tool-bridge.svg` | Bridge | Two edge loops joined by faces |
| `tool-merge.svg` | Merge | Two dots converging into one |
| `tool-dissolve.svg` | Dissolve | A face/edge fading out (dashed or broken lines) |
| `tool-subdivide.svg` | Subdivide | Square split into a 2 × 2 grid |
| `tool-fill.svg` | Fill | Open outline being filled with a face |
| `tool-boolean.svg` | Boolean | Two overlapping shapes, one subtracted from the other |
| `tool-mirror.svg` | Mirror / symmetry | Shape reflected across a dashed centre line |
| `tool-snap.svg` | Snapping (toggle) | Magnet |
| `tool-proportional.svg` | Proportional editing (toggle) | Concentric circles / soft falloff |

## 3. Selection modes (viewport header)

| File | Meaning | What it should suggest |
|---|---|---|
| `select-vertex.svg` | Vertex select mode | Cube outline with one corner dot highlighted (filled) |
| `select-edge.svg` | Edge select mode | Cube outline with one edge highlighted (thicker) |
| `select-face.svg` | Face select mode | Cube outline with one face highlighted (filled) |

These three must look like a matching set.

## 4. Workspace tabs (top row)

| File | Workspace | What it should suggest |
|---|---|---|
| `ws-library.svg` | Asset Library | Grid of thumbnails, or a box/shelf of assets |
| `ws-modeling.svg` | Modeling | Isometric cube |
| `ws-sculpting.svg` | Sculpting | Sculpting tool shaping a blob (clay) |
| `ws-uv.svg` | UV Editing | An unfolded cube (cross-shaped net) |
| `ws-texturing.svg` | Texturing | Paint brush over a checker square |
| `ws-materials.svg` | Materials / Shading | Shaded sphere (material ball) |
| `ws-workshop.svg` | Game Asset Workshop | Wrench and cube, or a checklist with a cube |
| `ws-animation.svg` | Animation (later) | Running figure, or a keyframe diamond on a timeline |

## 5. Viewport shading and overlays (viewport header, right side)

| File | Meaning | What it should suggest |
|---|---|---|
| `shading-wireframe.svg` | Wireframe view | Sphere drawn as a wire mesh only |
| `shading-solid.svg` | Solid view | Flat-shaded grey sphere |
| `shading-material.svg` | Material preview | Sphere with a texture/shine |
| `shading-lit.svg` | Fully lit view | Sphere with a small sun beside it |
| `view-overlays.svg` | Overlays on/off | Two overlapping circles |
| `view-grid.svg` | Grid on/off | Perspective floor grid |
| `view-perspective.svg` | Perspective/orthographic toggle | Box drawn in perspective, edges converging |
| `view-frame.svg` | Frame selected | Four corner brackets around a dot |
| `view-camera.svg` | Camera view | Simple camera body |

## 6. Outliner (scene tree, right panel)

| File | Meaning | What it should suggest |
|---|---|---|
| `obj-mesh.svg` | Mesh object | Small triangle-mesh glyph (a triangle split into triangles) |
| `obj-collection.svg` | Collection (group) | Folder or stacked boxes |
| `obj-light.svg` | Light | Light bulb |
| `obj-camera.svg` | Camera | Camera |
| `obj-empty.svg` | Empty / locator | Three-axis cross |
| `obj-socket.svg` | Socket / attachment point | Plug with a small cross-hair |
| `obj-collider.svg` | Collision mesh | Dashed box around a shape |
| `obj-lod.svg` | LOD group | Three cubes getting smaller/simpler |
| `obj-bone.svg` | Bone / armature (later) | Classic octahedral bone shape |
| `eye-visible.svg` | Visible | Open eye |
| `eye-hidden.svg` | Hidden | Eye with a slash |
| `lock.svg` / `unlock.svg` | Locked / unlocked | Padlock closed / open |
| `chevron-right.svg` / `chevron-down.svg` | Collapse / expand | Simple chevrons |

## 7. Properties panel tabs (right panel)

| File | Tab | What it should suggest |
|---|---|---|
| `props-object.svg` | Object (transform) | A square with small X/Y/Z axis arrows coming out of one corner |
| `props-modifiers.svg` | Modifiers | Wrench |
| `props-material.svg` | Material | Material sphere (checker-shaded) |
| `props-texture.svg` | Textures | Checkerboard square |
| `props-uv.svg` | UV maps | Unfolded cube net (smaller version of `ws-uv`) |
| `props-export.svg` | Export settings | Box with an arrow leaving it |
| `props-validation.svg` | Asset validation | Shield with a check mark |
| `props-scene.svg` | Scene / world | Globe or a cone and sphere on a plane |

## 8. Asset Library

| File | Meaning | What it should suggest |
|---|---|---|
| `lib-folder.svg` | Library folder | Folder |
| `lib-drive-offline.svg` | Offline drive | Hard drive with a small "x" |
| `lib-tag.svg` | Tag | Price-tag shape |
| `lib-favourite.svg` | Favourite | Star (we fill it when active) |
| `lib-duplicate.svg` | Duplicate detected | Two overlapping cards |
| `lib-missing.svg` | Missing file | Document with a question mark shape (no letters, so a hook + dot) |
| `lib-import-pack.svg` | Import asset pack | Box with an arrow going in |

## 9. Common actions (menus, buttons)

| File | Action |
|---|---|
| `act-new.svg` | New (blank page with a fold) |
| `act-open.svg` | Open (folder opening) |
| `act-save.svg` | Save (floppy is fine — it's tradition) |
| `act-import.svg` | Import (arrow into tray) |
| `act-export.svg` | Export (arrow out of tray) |
| `act-undo.svg` / `act-redo.svg` | Undo / redo (curved arrows) |
| `act-delete.svg` | Delete (bin) |
| `act-duplicate.svg` | Duplicate (two stacked squares) |
| `act-search.svg` | Search (magnifier) |
| `act-settings.svg` | Settings / preferences (cog) |
| `act-play.svg` / `act-pause.svg` | Play / pause (for animation preview, later) |
| `act-warning.svg` | Warning (triangle with a bar and dot) |
| `act-error.svg` | Error (circle with a cross) |
| `act-ok.svg` | OK / valid (circle with a check) |

## 10. App icon (bonus, separate style rules)

| File | Use | Notes |
|---|---|---|
| `app-icon.svg` | Windows taskbar, installer, devlog favicon | Bold violet "M" monogram (the one in the mockup), works at 16 px and 256 px. This one **may** use colour and a gradient (#7C3AED → #A855F7 → #E879F9) on a dark rounded square (#0D0B1A). |

---

### Priorities, if she'd rather not draw 93 icons in one sitting

1. **Sections 1 and 3** (toolbar + selection modes): these are visible right now.
2. **Sections 4, 5 and 6** (workspaces, viewport, outliner).
3. Everything else when we get to those features.

Thank you, Sparky! Sage will wire them in as soon as they land. 💜
