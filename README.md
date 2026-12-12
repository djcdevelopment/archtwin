# ArchTwin

**Open, zero-install 3D CAD digital twins compiled from Public-Domain Library of Congress architectural surveys (HABS / HAER / HALS).**

### [Launch the Live 3D Historic Atlas (50 Landmarks · Zero Install) →](https://djcdevelopment.github.io/archtwin/)

![ArchTwin 3D Historic Atlas with Bottom Filmstrip](docs/screenshots/filmstrip.png)

<p align="center">
  <img src="docs/screenshots/sliced.png" width="49%" alt="Interactive Floor Slice Cutaway" />
  <img src="docs/screenshots/atlas.png" width="49%" alt="Visual 3D Atlas Modal" />
</p>

---

## What It Does
- **50 Real Library of Congress Landmarks Across 25 States:** Lighthouses, Octagon Houses, Round Barns, Domed Courthouses, Mansard Mansions, Victorian Turrets, Church Steeples, Covered Bridges, Stone Forts, and Pioneer Cabins — every model links directly back to its public-domain `loc.gov` survey record.
- **100% Watertight CAD & 3D-Print Exports (`0` boundary edges, `0` non-manifold edges):**
  - **Binary glTF 2.0 (`.glb`)** — 1:1 right-handed meters, Y-up, PBR materials & semantic role nodes for **Blender / FreeCAD**.
  - **Watertight Binary STL (`.stl`)** — 1:100 tabletop millimeter scale, Z-up resting flat at `Z = 0` for **PrusaSlicer / Bambu Studio / OrcaSlicer / Cura**.
  - **Wavefront OBJ + MTL (`.obj` / `.mtl`)** — grouped CAD/BIM mesh interchange.
  - **Optional Playable Adapter (`.blueprint`)** — isolated downstream export (`ArchTwin.Adapters.Valheim`) with zero game coupling inside `ArchTwin.Core`.
- **Zero-Backend WebGL2 CAD Explorer (`web/`):** Edge-to-edge `100vw × 100vh` stage, interactive **Floor Slice Cutaway** revealing interior partitions/stairs/hearths, `Iso / Front / Plan / 4-Quad` CAD views, procedural world-space architectural shaders (fluted stone columns, running-bond brick, ashlar masonry, clapboard, logs, slope-aligned shingles & standing-seam metal, `2×3` paned mullioned windows + warm interior lighting), `⌘K` Visual Atlas, and Matterport-style bottom filmstrip.

## Architecture
- **`src/ArchTwin.Core/`** — Pure `.NET 10` (`net10.0`, `TreatWarningsAsErrors=true`, zero external NuGet dependencies): `RelationalEnvelopeSolver`, `ArchitecturalMassingIR` (`box`, `extruded_poly`, `frustum`, `cylinder`, `dome` watertight solids), `SolidMeshBuilder` (ear-clipping manifold triangulator + Euler/volume auditor), `MassingCompiler`, `RoofMassingBuilder`, `AppendageMassingBuilder`, `ExtravagantFormBuilder`, `GltfExporter`, `StlExporter`, `ObjExporter`.
- **`src/ArchTwin.Oracle/`** — Compiled `.NET 10` + in-process Roslyn `4.8.0` verification suite (`8/8` suites, `40/40` seeds validating watertightness, binary GLB/STL/OBJ roundtrips, and zero engine coupling).
- **`src/ArchTwin.Cli/`** — Live `loc.gov/?fo=json` harvester, OpenAI-compatible local-GPU classifier, and batch catalog compiler.
- **`src/ArchTwin.Adapters.Valheim/`** — Optional downstream game adapter (completely decoupled from `ArchTwin.Core`).
- **Honest Engineering Stress-Test Report:** See [docs/LOC-50-STRESS-TEST-LIMITS.md](docs/LOC-50-STRESS-TEST-LIMITS.md) for the real architectural geometry limits exposed across the 50-landmark stress test.

## Local Quickstart (`.NET 10`)
```bash
# Build all projects (zero external core dependencies)
dotnet build ArchTwin.sln -c Release

# Run all 8 in-process Roslyn verification suites (40 geometric & exporter seeds)
dotnet run --project src/ArchTwin.Oracle -c Release -- --suite all

# Rebuild all 50 watertight catalog bundles (.archtwin.json, .glb, .stl, .obj, .mtl, .blueprint)
dotnet run --project src/ArchTwin.Cli -c Release -- build-catalog --bench bench-pack/habs-10.json --out web/catalog
```

## License & Provenance
- **Code:** [MIT License](LICENSE)
- **Architectural Survey Records:** Public Domain — [Library of Congress Historic American Buildings Survey / Historic American Engineering Record / Historic American Landscapes Survey (HABS/HAER/HALS)](https://www.loc.gov/collections/historic-american-buildings-landscapes-and-engineering-records/).
