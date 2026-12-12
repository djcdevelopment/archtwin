# Lumberjack Pivot & Clean Cutover Handoff (`archtwin`)

**Date:** `2026-12-11`  
**Mode:** `/lumberjack pivot` — Clean repo boundary cutover out of Valheim workbenches into standalone game-agnostic `/home/derek/work/archtwin`.

---

## 1. Blunt Wind-Read (Where We Are & Why We Pivoted)

1. **Where we are:**
   - In `/home/derek/work/valheim-arch-intake` (`bfda3b5`) and `/home/derek/work/valheim-build-inspector` (`815f003`), we proved a pure `.NET 10` + WebGL2 pipeline that converts Library of Congress HABS architectural records into watertight, multi-story, floor-sliceable 3D structures (`gambrel`, `hip`, `gable` roofs; `dormers`; `L-wings/ells`; `4-column pediment porticos`; `interior partitions, staircases, stairwell cutouts, hearths`), verified `18/18` in `.NET 10` Roslyn, `21/21` in Node Playwright, and `100%` standing in live Valheim `1.0.32` `WearNTear` physics (`co0395` `685/685`, `va0044` `399/399`, `hip-manor-s17` `203/203`).
   - We also built `ValheimArch.Dyno` v1.0 (`7`-model sovereign fleet shootout, `i7-tool-5070` #1 at `118.3 tok/s` / `93.3%` intake / `29/45` Roslyn seeds, `$0.00`) and evolved `4/4` Figma-grade `1440×900` PNG product & GTM wireframes via MechNet.Factory (`0.9954` mean oracle score, `5.147` LAION aesthetic, zero Mermaid).
2. **What the last cut revealed:**
   - Showing the browser 3D floor-slicer + LoC pipeline to **non-gamer engineering friends** produced an immediate *"one of the neatest things they've seen"* reaction — **despite** the "Valheim Build Inspector" wrapper!
   - `~85%` of what we built is already game-agnostic architectural intelligence. Keeping it inside `valheim-arch-intake` / `valheim-build-inspector` hardwires a horizontal engineering/CAD/preservation platform inside a single game's prefab model and brand cage.
3. **Keep / Re-Slice / Drop Decision:**
   - **KEEP (Port cleanly into `ArchTwin.Core`):**
     - `RelationalEnvelopeSolver` (`< 25 mm` metric reconciliation)
     - `CrossSheetEvidenceExtractor`, `ArchitecturalDetailExtractor`, `ArchitecturalFormExtractor`, `PerceptionSheetReader`, `FleetDossierPrep` (`.NET 10` 16-slot fast-lane runner)
     - In-process Roslyn `4.8.0` `.NET 10` Oracle harness pattern & `ArchDyno` orthogonal benchmark harness
     - Zero-backend WebGL2 `fwidth()` CAD renderer + interactive Floor-Slice Slider + Spectral Bar + 4-Quadrant Snapshot (`valheim-build-inspector` `cad_mesh_gl.js` / `build_3d.js` architecture)
   - **RE-SLICE (Decouple cleanly):**
     - Replace direct Valheim prefab emission with a **pure metric `ArchitecturalMassingIR`** (closed watertight 3D boxes/prisms/roof slopes/openings/stairs/columns/hearths in meters + semantic material class + LoC provenance tags) → pluggable exporters: **`GltfExporter` (`.glb`)**, **`StlExporter` (watertight 3D print)**, **`ObjExporter`**, **`JsonIrExporter`**, and optional **`ValheimAdapter`**!
     - Add live **`loc.gov/?fo=json` URL/search intake** (46,000+ public-domain HABS/HAER/HALS structures) instead of requiring local private archive paths.
   - **LEAVE BEHIND (Do NOT import into `archtwin`):**
     - Valheim BepInEx mods (`BuildInspectorBridge`), `.rewind` ZDO binary patching workbench, `comfy-hub` guild sheets, and any `valheim-*` naming or prefabs inside core domain models. (`valheim-build-inspector` & `valheim-arch-intake` stay live and untouched for Valheim/Comfy users!)

---

## 2. Exact Upstream Provenance (Pinned Read-Only SHAs)

| Upstream Repo | Branch | Commit SHA | What To Reference / Port Cleanly |
| :--- | :---: | :---: | :--- |
| `/home/derek/work/valheim-arch-intake` | `main` | `bfda3b5` | `RelationalEnvelopeSolver.cs`, `CrossSheetEvidenceExtractor.cs`, `ArchitecturalDetailExtractor.cs`, `ArchitecturalFormExtractor.cs`, `FleetDossierPrep.cs`, `PerceptionSheetReader.cs`, `src/ValheimArch.Oracle/` (Roslyn `4.8.0` runner), `src/ValheimArch.Dyno/`, `docs/wireframes/` |
| `/home/derek/work/valheim-build-inspector` | `main` | `815f003` | `cad_mesh_gl.js`, `build_3d.js`, `gallery_drawer.js`, `tests/verify-viewer.mjs` (Node 24 Playwright harness pattern) |
| `/home/derek/work/comfy-hub` | `main` | `e8bd91b` | Pruned reference only; `archtwin` has zero dependency on `comfy-hub`. |

---

## 3. Bounded Cutover Roadmap (3 Thin Slices, Zero Big-Bang Rewrite)

### Slice 1 — Walking Skeleton (`ArchTwin.Core` Massing IR + `glTF/STL` + Non-Gamer WebGL2 Explorer) [START HERE]
*Goal:* End-to-end game-agnostic **LoC HABS Spec → Parametric Massing IR → `.glb` (glTF 2.0) + `.stl` (3D Print) + Interactive Browser 3D Floor-Slice Explorer** matching wireframe [01-historic-twin-explorer.png](wireframes/01-historic-twin-explorer.png).
- **Brush 1A (`src/ArchTwin.Core/` + `src/ArchTwin.Oracle/`):**
  - Port metric solver & extractors (`0` Valheim prefabs), define clean `ArchitecturalMassingIR` (metric prisms/roofs/openings/stairs/columns/hearths + material categories `timber|log|stone|brick|shingle|slate` + LoC sheet provenance).
  - Build pure `.NET 10` Roslyn Oracle (`ArchTwin.Oracle`) verifying watertight geometry, metric bounds, valid binary `.glb` (`glTF 2.0` header/JSON/BIN chunks) and binary `.stl` (triangle count, finite normals, manifold bounds).
- **Brush 1B (Factory Parallel Wave across 40 slots):**
  - Evolve `MassingCompiler.cs` (gambrel/hip/gable roofs, dormers, wings, classical porticos, interior rooms/stairs/cutouts) + `GltfExporter.cs` (`.glb`) + `StlExporter.cs` (watertight binary `.stl`) + `ObjExporter.cs` — scored directly by `ArchTwin.Oracle.dll` (`~800 ms` Roslyn, zero Python).
- **Brush 1C (`web/` — Historic 3D Twin Explorer):**
  - Build zero-backend WebGL2 CAD floor-slicer reading `ArchTwin` JSON IR / `.glb` directly (reusing the crisp `fwidth()` shader & floor-slice ergonomics proven in `valheim-build-inspector`), leading with **`Download glTF (.glb)`**, **`Download Watertight STL`**, **`Download OBJ`**, **LoC Provenance Receipt**, and an optional **Playable Adapter (`Valheim`)** slot.
- **Milestone 1 Pivot Gate (`I4` Validation Ritual):**
  - Ship Slice 1 live (static web / GitHub Pages) and hand the link cold to **3 of Derek's non-gamer engineering buddies** (*"Pick a historic structure, slice the interior, download `.glb` or `.stl` into Blender/FreeCAD/slicer, tell me what broke"*). Do NOT start Slice 2 until observed use confirms what pulls!

### Slice 2 — Live `loc.gov/?fo=json` Intake + Side-by-Side Measured-Sheet Studio
*Matches wireframe [02-measured-sheet-studio.png](wireframes/02-measured-sheet-studio.png).*
- Add `archtwin fetch <loc-url-or-id>` using the live Library of Congress JSON API (`46,000+` structures, `581,000+` public-domain items) + wire `DossierEvidenceFuser` (`46% → 65%+` yield) + optional local VLM (`mmproj`) for hand-lettered cursive sheets.
- Render original LoC measured sheet side-by-side with the 3D cutaway + explicit `mm` reconciliation delta audit (`< 25 mm`) & flagged assumptions (`I3` inline honesty).

### Slice 3 — Public `ArchDyno` Spatial AI Benchmark & 85/15 Loading-Dock Launch
*Matches wireframe [03-archdyno-portal.png](wireframes/03-archdyno-portal.png) & [04-product-gtm-architecture.png](wireframes/04-product-gtm-architecture.png).*
- Port `ArchDyno` to grade models on **game-agnostic `ArchTwin` IR + `.glb` compilation** (`Ollama`/`vLLM`/`llama.cpp` 1-command CLI) and publish `archtwin` publicly on GitHub as both an open historic-architecture twin platform and live proof of Derek's sovereign FabShop compute architecture.
