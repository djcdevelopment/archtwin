# ArchTwin

**Open, zero-install 3D CAD digital twins compiled from Public-Domain Library of Congress architectural surveys (HABS / HAER / HALS).**

### [Launch the Live 3D Historic Atlas (255 Landmarks & World Kits · All 50 States · Zero Install) →](https://djcdevelopment.github.io/archtwin/)

![ArchTwin 3D Historic Atlas with Bottom Filmstrip](docs/screenshots/filmstrip.png)

<p align="center">
  <img src="docs/screenshots/sliced.png" width="49%" alt="Interactive Floor Slice Cutaway" />
  <img src="docs/screenshots/atlas.png" width="49%" alt="Visual 3D Atlas Modal" />
</p>

---

## What It Does
- **255 Real Library of Congress Landmarks & Game-Dev World Kits Across All 50 States (+ DC, PR, VI):** Suspension Bridges (`Brooklyn Bridge`), Multi-Arch Stone Viaducts & Aqueducts (`Arlington Memorial Bridge`, `Erie Canal`), Hydroelectric Dams & Canal Locks (`Fairmount Waterworks`), Open Steel Truss Bridges, Covered Bridges, Water Towers, Braced Fire Lookout Towers, Windmills & Overshot Waterwheels, Tapered Blast Furnaces, Full Measured Historic Ships (`Ship Balclutha`, `Schooner Ernestina`), Timber Piers, Stepped Pueblos (`Pueblo of Acoma`), Obelisks & Triumphal Arches (`Washington Monument`, `National Memorial Arch`), Octagonal Bandstands, Lighthouses, Octagon Houses, Round Barns, Domed Courthouses, Spanish Missions, Russian Orthodox Onion-Dome Churches, Multi-Bastion Forts, Arched Colonnades, Railroad Depots, and Mansions — every model links back to its public-domain `loc.gov` survey record.
- **100% Watertight CAD & 3D-Print Exports (`0` boundary edges, `0` non-manifold edges):**
  - **Binary glTF 2.0 (`.glb`)** — 1:1 right-handed meters, Y-up, PBR materials & semantic role nodes for **Blender / FreeCAD**.
  - **Watertight Binary STL (`.stl`)** — 1:100 tabletop millimeter scale, Z-up resting flat at `Z = 0` for **PrusaSlicer / Bambu Studio / OrcaSlicer / Cura**.
  - **Wavefront OBJ + MTL (`.obj` / `.mtl`)** — grouped CAD/BIM mesh interchange.
  - **Optional Playable Adapter (`.blueprint`)** — isolated downstream export (`ArchTwin.Adapters.Valheim`) with zero game coupling inside `ArchTwin.Core`.
- **Zero-Backend WebGL2 CAD Explorer (`web/`):** Edge-to-edge `100vw × 100vh` stage, interactive **Floor Slice Cutaway** revealing interior partitions/stairs/hearths, `Iso / Front / Plan / 4-Quad` CAD views, procedural world-space architectural shaders (fluted stone columns, running-bond brick, ashlar masonry, clapboard, logs, slope-aligned shingles & standing-seam metal, `2×3` paned mullioned windows + warm interior lighting), `⌘K` Visual Atlas, and Matterport-style bottom filmstrip.

## Architecture
- **`src/ArchTwin.Core/`** — Pure `.NET 10` (`net10.0`, `TreatWarningsAsErrors=true`, zero external NuGet dependencies): `RelationalEnvelopeSolver`, `ArchitecturalMassingIR` (`box`, `extruded_poly`, `frustum`, `cylinder`, `dome` watertight solids), `SolidMeshBuilder` (ear-clipping manifold triangulator + Euler/volume auditor), `MassingCompiler`, `RoofMassingBuilder`, `AppendageMassingBuilder`, `ExtravagantFormBuilder`, `OrnateArcadeBuilder`, `BatteredGradeBuilder`, `CruciformAndBastionBuilder`, `TrussAndCanopyBuilder`, `SpansAndWaterBuilder`, `TowersAndIndustryBuilder`, `LandmarksAndPropsBuilder`, `GltfExporter`, `StlExporter`, `ObjExporter`.
- **`src/ArchTwin.Oracle/`** — Compiled `.NET 10` + in-process Roslyn `4.8.0` verification suite (`15/15` suites, `75/75` seeds validating watertightness, binary GLB/STL/OBJ roundtrips, and zero engine coupling).
- **`src/ArchTwin.Cli/`** — Rate-limit-safe SQLite-resumable `loc.gov/?fo=json` discovery crawler (`crawl-loc`, 45,082 LoC records indexed), 24-core TF-IDF + Spherical K-Means++ uniqueness clusterer (`cluster-loc`, 869 ms across 45K items), multi-slot local-GPU classifier (`discover-fleet`, 1,200 measured landmarks at `$0`), and 50-state catalog compiler (`build-catalog`).
- **`src/ArchTwin.Adapters.Valheim/`** — Optional downstream game adapter (completely decoupled from `ArchTwin.Core`).
- **Empirical Corpus & Geometry Reports:** [docs/LOC-45K-CORPUS-MAP.md](docs/LOC-45K-CORPUS-MAP.md), [docs/PRIMITIVE-ROI-SCORECARD.md](docs/PRIMITIVE-ROI-SCORECARD.md), and [docs/LOC-50-STRESS-TEST-LIMITS.md](docs/LOC-50-STRESS-TEST-LIMITS.md).

## Local Quickstart (`.NET 10`)
```bash
# Build all projects (zero external core dependencies)
dotnet build ArchTwin.sln -c Release

# Run all 15 in-process Roslyn verification suites (75 geometric & exporter seeds)
dotnet run --project src/ArchTwin.Oracle -c Release -- --suite all

# Rebuild all 255 watertight 50-state & World-Builder Kit catalog bundles (.archtwin.json, .glb, .stl, .obj, .mtl, .blueprint)
dotnet run --project src/ArchTwin.Cli -c Release -- build-catalog --bench bench-pack/habs-10.json --classified bench-pack/loc-extravagant-classified.json --discovery-db data/loc-master.db --discovery-max 160 --world-kit-max 45 --out web/catalog
```

## License & Provenance
- **Code:** [MIT License](LICENSE)
- **Architectural Survey Records:** Public Domain — [Library of Congress Historic American Buildings Survey / Historic American Engineering Record / Historic American Landscapes Survey (HABS/HAER/HALS)](https://www.loc.gov/collections/historic-american-buildings-landscapes-and-engineering-records/).
