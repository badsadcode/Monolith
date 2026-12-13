# Monolith

**A 3D asset studio for game makers.** Model it, unwrap it, paint it, check it, ship it to your engine.
Familiar if you know Blender, without the parts a game artist never touches.

> Status: day zero. Zero lines of app code, 154 features on the wish list, unlimited optimism.

- 📖 **Devlog:** https://badsadcode.github.io/Monolith/
- 📋 **Feature catalogue:** [docs/MONOLITH_FEATURES.md](docs/MONOLITH_FEATURES.md)

## Repository layout

| Path | What |
|---|---|
| `docs/` | Design documents and the feature catalogue |
| `devlog/` | The devlog website (Astro). Deployed to GitHub Pages by `.github/workflows/devlog.yml` |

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
