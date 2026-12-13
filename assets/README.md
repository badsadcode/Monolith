# Monolith icon pack

- **icons/** contains 92 SVGs using the exact filenames in the brief, with no prefixes or aliases added: 91 UI icons plus the app mark.
- **manifest.json** maps the IDs to UI groups and handoff priority, without changing names.
- **app/** contains the violet M as a six-size Windows ICO and matching transparent PNGs.
- **First to wire:** toolbar (§1) and the vertex/edge/face triplet (§3), 14 files in total. All other sections, including later tools and tabs, are present.

## Use in Monolith

UI art: square 24-unit viewBox, 1.75-unit rounded strokes, single-channel currentColor. Pass the app's normal, active or highlighted foreground color to the SVG renderer. If a standalone rasterizer defaults currentColor to black, supply its foreground CSS or substitute currentColor at raster time. Do not recolor the app mark; it uses the violet-to-orchid gradient on #0D0B1A.

The 16 px proof shows the first group in gray, white and violet. The contact sheet covers every named icon. Favor the supplied SVG masters in the app rather than cropping artwork out of the preview.
