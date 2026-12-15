# Monolith

**A 3D asset studio for game makers.** Model it, unwrap it, paint it, check it, ship it to your engine.
Familiar if you know Blender, without the parts a game artist never touches.

> Status: early days. Objects you can add, select, move, duplicate and delete (with undo), 154 features on the wish list, unlimited optimism.

- 📖 **Devlog:** https://badsadcode.github.io/Monolith/
- 📋 **Feature catalogue:** [docs/MONOLITH_FEATURES.md](docs/MONOLITH_FEATURES.md)

## Repository layout

| Path | What |
|---|---|
| `docs/` | Design documents and the feature catalogue |
| `assets/` | Sparky's icon pack: `icons/*.svg` (UI icons, embedded in the app), `app/` (app icon), contact sheet |
| `src/Monolith.Core/` | Scene, geometry, camera, picking, undo and all viewport interaction logic. No UI, no GPU |
| `src/Monolith.Rendering/` | OpenGL viewport renderer (Silk.NET). Knows nothing about the UI toolkit |
| `src/Monolith.App/` | The desktop app (Avalonia 12, .NET 10) |
| `tests/Monolith.Core.Tests/` | xUnit tests for the core |
| `devlog/` | The devlog website (Astro). Deployed to GitHub Pages by `.github/workflows/devlog.yml` |

### Running the app

Requires the .NET 10 SDK.

```
dotnet run --project src/Monolith.App
```

Monolith feels like Blender (and like NoorMesh): Blender's keys, **+Z up** (the floor is X by Y, the front view
looks from −Y; exports will convert to Noor Interchange's +Y up). One deliberate difference: **selection is on the
right mouse button** by default, old-school Blender style. Switch it in Edit › Select With. F1 shows every shortcut.

| Action | Keys |
|---|---|
| Select / add or remove | Right-click / Shift + right-click (empty space deselects) |
| Box select | Right-drag (Shift adds, Ctrl takes away) |
| Select all / none / invert | A / Alt + A / Ctrl + I |
| Move | G, then X / Y / Z (axis) or Shift + X / Y / Z (plane), or hold the middle button and move towards an axis; type a number for metres; Ctrl for 0.1 m steps; left-click or Enter confirms, right-click or Esc cancels |
| Move with the gizmo | Move tool, then drag an arrow (one axis) or the centre box (free) with the left button |
| Add / duplicate / delete | Shift + A / Shift + D / X or Delete |
| Clear location / rename | Alt + G / F2 |
| Hide / show all / hide others | H / Alt + H / Shift + H |
| Undo / redo | Ctrl + Z / Ctrl + Shift + Z (or Ctrl + Y) |
| Orbit / pan / zoom | Middle drag (or Alt + left drag) / Shift + middle drag / wheel |
| Frame selected / everything | Numpad . / Home |
| Front / right / top (Ctrl: opposite) / perspective ↔ orthographic | Numpad 1 / 3 / 7 / 5 |

### Tests

```
dotnet test
```

The viewport's behaviour (clicking, dragging, keyboard) lives in `Monolith.Core` with no UI dependency,
so the tests drive real clicks and drags through the real camera maths.

## License

Not decided yet. Until a license is added, all rights are reserved.

---

*Bad Ideas Works: where bad ideas get suspiciously serious engineering.*
