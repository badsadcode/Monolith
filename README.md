# Monolith

**A 3D asset studio for game makers.** Model it, unwrap it, paint it, check it, ship it to your engine.
Familiar if you know Blender, without the parts a game artist never touches.

> Status: day zero. A window, a cube you can orbit, 154 features on the wish list, unlimited optimism.

- 📖 **Devlog:** https://badsadcode.github.io/Monolith/
- 📋 **Feature catalogue:** [docs/MONOLITH_FEATURES.md](docs/MONOLITH_FEATURES.md)

## Repository layout

| Path | What |
|---|---|
| `docs/` | Design documents and the feature catalogue |
| `assets/` | Sparky's icon pack: `icons/*.svg` (UI icons, embedded in the app), `app/` (app icon), contact sheet |
| `src/Monolith.Core/` | Geometry, scene and camera math. No UI, no GPU |
| `src/Monolith.Rendering/` | OpenGL viewport renderer (Silk.NET). Knows nothing about the UI toolkit |
| `src/Monolith.App/` | The desktop app (Avalonia 12, .NET 10) |
| `devlog/` | The devlog website (Astro). Deployed to GitHub Pages by `.github/workflows/devlog.yml` |

### Running the app

Requires the .NET 10 SDK.

```
dotnet run --project src/Monolith.App
```

Viewport controls are Blender-style: middle drag (or Alt + left drag) orbits, Shift + middle drag
pans, the wheel zooms, Home frames the model, Numpad 1 / 3 / 7 give front / right / top views.

### Writing a devlog post

Add a Markdown file to `devlog/src/pages/posts/`, copying the frontmatter from an existing post
(`number`, `title`, `date`, `summary`, `mood`). Images go in `devlog/public/images/` and are referenced
as `/Monolith/images/<file>`. Preview locally:

```
cd devlog
npm install
npm run dev
```

## License

Not decided yet. Until a license is added, all rights are reserved.

---

*Bad Ideas Works: where bad ideas get suspiciously serious engineering.*
