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

Monolith works like Blender's Object Mode: the same keys, mouse, 3D cursor, pivot points and numbers
(`BlenderParityTests` checks results recorded from Blender itself). **+Z is up**, and the origin of a new object is in
its middle; exports will convert to Noor Interchange's +Y up.

It starts with Blender's *select with right* keymap: right-click selects, right-drag moves, left-click places the
3D cursor, left-drag box-selects. Edit › Select With switches to the left button. **F1 lists every shortcut.**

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
