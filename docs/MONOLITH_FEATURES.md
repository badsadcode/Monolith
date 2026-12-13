# MONOLITH
## 3D Asset Studio — Feature List

A game-focused application for creating, texturing, organizing, optimizing and exporting 3D assets.

## 1. User Interface & Workspaces

- Modern dark interface with customizable themes and accent colors
- Dockable, resizable and detachable panels
- Custom workspace layouts and multiple viewports
- Multi-monitor support
- Customizable keyboard shortcuts and Blender-style controls
- Searchable commands and context-sensitive menus
- Drag-and-drop workflow
- Undo/redo history, autosave and crash recovery
- Workspaces: Asset Library, Modeling, Sculpting, UV Editing, Texturing, Materials, Asset Workshop and Animation (later)

## 2. Asset Library & Management

- Scan selected folders across multiple drives
- Non-destructive cataloguing of existing assets
- Optional managed asset library with copy and organization tools
- Support for external drives and multiple library locations
- Automatic thumbnail generation and interactive 3D previews
- Preview models, textures, materials and animations
- Folder monitoring, incremental rescanning and offline asset indicators
- Categories, collections, tags, favorites and ratings
- Search and filtering by name, format, dimensions, polygon count, texture resolution and other metadata
- Duplicate model and texture detection
- Asset dependency tracking and missing-file detection
- Relink missing textures and source files
- Asset source, author and license metadata
- Asset pack import and organization
- Asset versioning and variant management
- Batch renaming, tagging, conversion and processing
- Drag assets directly into the modeling workspace
- Export selected assets or complete collections
- Portable library metadata and backup/restore

## 3. 3D Modeling

- Object, vertex, edge and face editing modes
- Mesh primitives and custom geometry creation
- Move, rotate, scale and transform gizmos
- Extrude, inset, bevel, bridge and merge
- Loop cuts, knife, dissolve and subdivide
- Edge loops, rings and connected selection
- Fill, grid fill and face creation
- Boolean operations
- Proportional editing, symmetry and mirroring
- Grid, vertex, edge, face and surface snapping
- Precision modeling with real-world units
- Pivot, origin and local coordinate controls
- Mesh joining, separation and duplication
- Object instancing, grouping and hierarchy management
- Vertex colors, normals and smoothing groups
- Curve and spline modeling
- Non-destructive modifier stack
- Modifiers: mirror, array, bevel, subdivision, solidify, boolean, weld, decimate, bend, taper and twist
- Procedural generators for common game assets (stairs, fences, pipes, cables, walls, doors and windows)
- Convert procedural geometry to editable meshes

## 4. Sculpting & Retopology

- Sculpting brushes and customizable brush settings
- Symmetry and masking
- Dynamic topology and voxel remeshing
- Surface smoothing and detail sculpting
- Manual retopology with surface snapping
- Automatic remeshing and retopology tools
- High-poly and low-poly mesh workflows

## 5. UV Editing

- Manual and automatic UV unwrapping
- UV seam creation and editing
- UV island selection and transformation
- Automatic UV packing
- Texel density controls and visualization
- UV distortion and overlap visualization
- Multiple UV channels
- Lightmap UV generation
- UV layout export

## 6. Texture Management

- Dedicated texture library and image previews
- Automatic detection and grouping of PBR texture sets
- Texture naming conventions and batch renaming
- Texture dependency tracking and relinking
- Texture resolution and format conversion
- Duplicate texture detection
- Channel packing and unpacking
- Normal map convention conversion (OpenGL/DirectX)
- Texture atlas generation
- Seamless texture tools
- Color space management

## 7. Texturing & Painting

- Direct painting on 3D meshes and 2D textures
- Layer-based, non-destructive texturing
- Paint layers, fill layers, masks and blend modes
- Custom brushes, stamps, stencils and decals
- Projection and triplanar texturing
- Procedural dirt, dust, rust, moss and edge wear
- Smart materials and reusable presets
- Texture sets and material IDs
- PBR channels: base color, metallic, roughness, normal, ambient occlusion, height, emissive and opacity
- High-poly to low-poly texture baking
- Normal, AO, curvature, position, thickness and material ID baking
- Configurable texture resolution and export profiles

## 8. Materials

- PBR material editor
- Reusable material library and presets
- Material instances and variations
- Material slots and per-face material assignment
- Drag-and-drop material application
- Material preview spheres and meshes
- Node-based material authoring
- Procedural textures and material generation
- Convert procedural materials into baked PBR textures for game engines

## 9. Real-Time Viewport & Previews

- Real-time PBR rendering
- Wireframe, solid, material and lit viewport modes
- Perspective and orthographic cameras
- Multiple synchronized viewports
- HDRI environments and studio lighting presets
- Real-time shadows and ambient occlusion
- Configurable exposure, tone mapping and background
- Transparency and emissive material previews
- Grid, axis, normals, topology and UV overlays
- Geometry and performance statistics
- Offscreen rendering for asset thumbnails and previews

## 10. Game Asset Workshop

- Asset validation and geometry cleanup
- Detect non-manifold geometry, degenerate faces and duplicate vertices
- Missing texture, material and UV checks
- Geometry optimization, triangulation and polygon reduction
- Automatic and manual LOD generation
- Collision mesh generation and editing
- Convex hull and primitive colliders
- Scale, orientation and pivot adjustment
- Attachment points, sockets and markers
- Modular asset preparation and grid alignment
- Mesh merging and material consolidation
- Texture atlas creation and optimization
- Polygon, material and texture budget checks
- Before/after optimization previews
- Asset readiness reports
- Reusable batch-processing and export presets
- Non-destructive preparation with originals preserved

## 11. Import & Export

- Model formats: glTF/GLB, FBX, OBJ, STL and PLY
- Common image and PBR texture formats
- Native editable Monolith project format
- Generic game-ready export profiles
- Engine-specific profiles for Godot, Unity, Unreal Engine and NoorEngine
- Configurable scale, units, coordinate systems and naming conventions
- Export meshes, textures, materials, LODs, collisions and attachment points where supported
- Embed or package external dependencies
- Configurable texture channel packing
- Batch export and collection export
- Export directly to selected game project folders
- Re-export using saved settings
- Engine-specific metadata or companion files where standard formats are insufficient

## 12. Animation & Rigging (Later)

- Skeleton and bone editing
- Automatic and manual rigging
- Skinning and weight painting
- FK and IK systems
- Keyframe animation
- Timeline, dope sheet and graph editor
- Animation clips and reusable animation library
- Animation retargeting
- Root motion and animation preview
- Morph targets and shape keys
- Game-ready skeletal animation export

## 13. Extensibility

- Scripting and plugin support
- Custom importers and exporters
- Custom procedural generators and modifiers
- Custom asset metadata and validation rules
- Batch-processing pipelines and automation
- Optional command-line tools

## Scope Boundaries

- Focused exclusively on game asset production and management
- No dedicated offline or cinematic rendering workspace
- No still-image or movie production pipeline
- No compositing or video editing
- No film-oriented simulation systems
- Real-time rendering, thumbnail generation and texture baking remain essential

> Feature catalogue, not a development roadmap. Features are not assigned to releases or priorities, except animation and rigging, which are intended for a later stage.
