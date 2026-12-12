# Product Pivot, Structural Architecture & Go-To-Market Strategy
**From Niche Game Modding Tool → Open "Library of Congress Archive to Living 3D Digital Twin" Platform**

**Date:** `2026-12-11`  
**Status:** Active Strategic Pivot Blueprint (Grounded in Verified Silicon Receipts & Live Market Research)  
**Design Invariants Applied:** Bounded Ownership (`I1`), Orthogonal Identity (`I2`), Scenario-First Anti-Widget UX (`I3`), Verification ≠ Validation (`I4`), `85% Builder / 15% Publisher` Loading-Dock Ratio (*Temporal Capital Architect*), Thin-Slice Receipts (*PM Teammate*).

---

## 1. Where We Are Structurally (Honest Product X-Ray)

Right now, our front door says **"VALHEIM BUILD INSPECTOR"**, which hides the fact that **~85% of the engine we actually built is game-agnostic architectural intelligence**:

| Layer | What Already Exists Today (Verified Live) | Game-Agnostic? | Current Bottleneck / Framing Trap |
| :--- | :--- | :---: | :--- |
| **1. Public Archive Ingest** | `.NET 10` cross-sheet OCR, metadata, CLIP perception (`omen-perception :18099`), & 16-slot fast-lane `FleetDossierPrep.cs` (`28` HABS buildings in `13.16 s`, `$0.00`). | **100% Yes** | Currently reads local archive mirrors instead of direct `loc.gov/?fo=json` URL/search paste. |
| **2. Metric Constraint Solver** | `RelationalEnvelopeSolver.cs` + `ArchitecturalDetailExtractor` + `ArchitecturalFormExtractor` (reconciles width, depth, eave, ridge, pitch to `< 25 mm`; extracts gambrel/hip/gable roofs, dormers, wings, porticos, log/stone/wood materials). | **100% Yes** | `46.4%` honest OCR yield on `dev-28` (`2/5` OCR-readable on blind `v3-holdout`); hand-lettered cursive sheets need local VLM (`mmproj`) or dossier fusion. |
| **3. Parametric 3D Structural Compiler** | `PieceCompiler.cs` + 6 verbatim local-GPU emitters (`Gambrel`, `Dormer`, `Wing`, `InteriorFloor` with stairs/stairwell cutouts/hearths, `HipRoof`, `Portico`) verified across `18/18` `.NET 10` Roslyn seeds. | **~85% Yes** *(thin adapter)* | Currently emits Valheim prefabs (`.blueprint`/`.rewind`) directly instead of emitting a clean **Architectural Massing IR** that fans out to `glTF/OBJ/STL` **and** `Valheim`. |
| **4. Zero-Backend 3D CAD Explorer** | Static WebGL2 `fwidth()` CAD edge-highlighting, interactive **Floor Slice Slider**, **Spectral Material Bar**, **4-Quadrant Snapshot**, URL deep-links, PNG export (`valheim-build-inspector`, `21/21` Playwright checks, permanent GitHub Pages). | **95% Yes** | Copy, landing CTA, and file-drop types scream *"Valheim gaming utility"* — filtering out non-gamer engineers, architects, historians, and makers on sight. |
| **5. Spatial AI Benchmark & Dyno** | `ValheimArch.Dyno` v1.0 (`.NET 10` + Roslyn `4.8.0` in-process grader, self-contained `HABS-10` public-domain pack, 7-model sovereign fleet shootout `118.3 tok/s`, `$0.00`, SVG Dyno Sheet + authentic 3D trophies). | **100% Yes** | Lives inside `valheim-arch-intake` locally — unshipped on GitHub (`Loading-Dock Inventory Hazard`). |

### The Core Insight (Validated by Real Human Signal)
When Derek showed the browser 3D floor-slice viewer + Library of Congress pipeline to **non-gamer engineering friends**, their immediate reaction was *"one of the neatest things they've seen."* They didn't care about Valheim — they saw **flat 1930s archival blueprints turning into an interactive, floor-sliceable, provenance-tracked 3D CAD model inside a zero-install browser link.**

---

## 2. Verified Market Gap (2026 Research)

- **Massive, Copyright-Free Supply:** The Library of Congress **HABS / HAER / HALS** collection (Historic American Buildings Survey, Engineering Record, Landscapes Survey) contains **46,000+ historic structures and sites** across **581,000+ digitized items** (measured drawings, large-format photos, historical reports) — **virtually 100% Public Domain** and accessible programmatically via JSON API (`https://www.loc.gov/collections/historic-american-buildings-landscapes-and-engineering-records/?fo=json`).
- **The Missing Bridge:** Even in 2026, LoC distributes these surveys primarily as **flat 2D rasterized TIFF/JPEG/PDF sheets**. Meanwhile, the open-source Historic BIM (HBIM) toolchain (`CloudCompare` → `FreeCAD` / `BlenderBIM` → `IfcOpenShell` → `xeokit` / `Three.js`) requires **hours of manual point-cloud cleanup and human CAD modeling per building**.
- **Our Wedge:** An **automated, verifiable, provenance-linked "Archive → Living 3D Twin" pipeline** running on `$0.00` local sovereign hardware — where every metric wall, roof slope, dormer, and floor slice traces back to its exact Library of Congress sheet citation and reconciliation error (`mm` delta), with **Valheim survival physics (`WearNTear`)** preserved as an awesome *playable physics export adapter* rather than the front-door cage.

---

## 3. Four Distinct Product Offerings (All Powered by ONE `.NET 10` Core)

Instead of four separate codebases, **one shared `.NET 10` engine** (`LoC API → Cross-Sheet Solver → Architectural Massing IR → Multi-Target Exporters`) feeds four cleanly scoped offerings tailored to distinct Surface Profiles (`design-methodology` Module 2):

| Offering | Primary Audience (ICP) | Core User Job (1-Sentence Scenario) | Surface Profile | Primary Export / Output | Monetization / Strategic Leverage |
| :--- | :--- | :--- | :--- | :--- | :--- |
| **1. Historic Twin Explorer** *(Public Atlas & URL Drop)* | Engineers, architects, history buffs, curious generalists | *"Paste any Library of Congress HABS URL (or pick a landmark), orbit and floor-slice it in 3D in 5 seconds, and trace every dimension to its archival sheet."* | **Public Proof & Editorial Web** | Shareable `?build=` link, `glTF (.glb)`, `STL` (3D print), `OBJ`, `PNG` cutaway, `Valheim .rewind` | **Top-of-funnel viral engine** (`HN`, engineering blogs, Reddit, LinkedIn); proves pipeline credibility immediately. |
| **2. Measured-Sheet Engineering Studio** *(Split-Pane Workbench)* | Structural/civil/mechanical engineers, preservation architects, BIM/CAD pros | *"Inspect original LoC measured drawings side-by-side with the reconstructed 3D twin, audit the `mm` reconciliation delta, edit/verify assumptions, and export clean CAD/BIM."* | **Analytical Debugger** | `glTF`/`OBJ`, `IFC/JSON` spec, `CSV/Sheets BOM`, provenance audit receipt | **Pro / Consulting / GovCon wedge** (historic preservation grants, NPS/SHPO heritage documentation, AEC rapid massing). |
| **3. ArchDyno Spatial AI Benchmark Portal** *(Sovereign Fleet Showcase)* | AI/ML engineers, local-LLM enthusiasts, hardware reviewers | *"Put your local GPU/LLM (`Ollama`/`vLLM`/`llama.cpp`) on a real spatial engineering dyno and inspect the actual 3D building your model compiled."* | **Live Operator / Public Proof** | `ArchDynoReceipt.v1` JSON, SVG Dyno Sheet, click-to-orbit 3D trophy build | **Direct GTM showcase for Derek's Sovereign FabShop / variable-gearbox moat** (`myos-owner-intent`) — zero paid ads, pure technical authority. |
| **4. Maker & Playable Sandbox Kit** *(3D Print + Game Adapter)* | 3D-printer makers, educators, Valheim / Minecraft / Unreal builders | *"Turn a real 19th-century American barn or cabin into a watertight tabletop 3D print or a live survival-physics build in one click."* | **Human-Partner Kit** | Watertight `STL`, `glTF`, `Valheim .blueprint/.rewind` (`WearNTear` verified), classroom sheet card | **Community pull & crossover adoption** — keeps existing Comfy / Valheim builders delighted without trapping the brand. |

### Evolved Visual Wireframes (MechNet.Factory PNG Lab — Zero Mermaid)
Generated & visually audited via our 40-slot local GPU fleet + Playwright `1440×900` containment oracle + `omen-perception` CLIP scorer:
- **2×2 Contact Sheet:** `docs/wireframes/00-gtm-wireframes-contact-sheet.png`
- **Offering 1 (`atlas`):** `docs/wireframes/01-historic-twin-explorer.png`
- **Offering 2 (`studio`):** `docs/wireframes/02-measured-sheet-studio.png`
- **Offering 3 (`dyno`):** `docs/wireframes/03-archdyno-portal.png`
- **GTM & Offerings Architecture (`gtm-map`):** `docs/wireframes/04-product-gtm-architecture.png`

---

## 4. Go-To-Market Operating Model (`85/15` Loading-Dock + Thin-Slice Validation)

Applying **Temporal Capital Architect** (`85%` engineering / `15%` external proof shipping) and **PM Teammate** (`I3` source-limit honesty — never mistake working demos for proven customer demand):

### What Is Verified vs What Is Still `Unknown` (`I4`)
- **Verified (`Form/Setup`):** Pure `.NET 10` compiler + `18/18` Roslyn Oracle, `21/21` static WebGL2 CAD floor-slicer on GitHub Pages, `7`-model `ArchDyno` shootout (`118.3 tok/s`, `$0.00`), `100%` live Valheim `1.0.32` `WearNTear` survival (`co0395 685/685`, `va0044 391/391`, `hip-manor 203/203`), positive informal reaction from Derek's engineering friends.
- **Unverified (`Substance / Demand`):** We have **NOT YET** observed a non-gamer engineer use the explorer cold without Derek coaching them, download a `glTF`/`STL` into Blender/FreeCAD/PrusaSlicer, or paste a fresh Library of Congress URL of their own choosing.

### Recommended 3-Slice Execution Sequence (Zero Big-Bang Rewrite)

1. **Slice 1 — Non-Gamer Front Door + Generic 3D Export (`glTF 2.0 / OBJ / STL`) [Highest Immediate ROI]:**
   - **Code cut (`ValheimArch.Core`):** Add a pure `.NET 10` `MeshExporter.cs` (`<= 180` LoC) translating our existing compiled metric piece boxes/roof prisms into standard **`.glb` (glTF 2.0)** and **`.stl` (3D print)** right alongside `.blueprint`/`.rewind` — ZERO rewrite of our 6 emitters!
   - **Viewer cut (`valheim-build-inspector` or twin landing mode):** Reframe the top-level copy & export bar around **"Historic 3D Twin Explorer (Library of Congress HABS)"** — lead with **Floor Slice + Provenance Link + `Download .glb / .stl / .obj`** and place **`Valheim (.blueprint / .rewind)`** cleanly as a first-class export target (preserving `100%` of Miker's `.rewind` workbench!).
   - **Validation Ritual (`I4`):** Hand the refreshed URL to **3 of Derek's non-gamer engineering friends** with zero coaching: *"Pick a building, slice the interior, download the `.glb` or `.stl`, and tell me what broke or felt missing."*

2. **Slice 2 — Live LoC API Intake (`loc.gov/?fo=json`) + Side-by-Side Sheet Provenance + Dossier Yield Lift (`46% → 65%+`):**
   - Wire direct `loc.gov` HABS JSON API fetch (`fetch-loc <id-or-url>`) into `ValheimArch.Cli` so any of the **46,000+ public-domain HABS surveys** can enter the pipeline in 1 command.
   - Evolve `DossierEvidenceFuser.cs` on the 40-slot Factory to lift honest `dev` yield (`46% → 65%+`, `v3-holdout` untouched) and display the original LoC sheet thumbnail + exact `mm` delta beside the 3D cutaway.

3. **Slice 3 — Public Loading-Dock Launch (`15%` Publisher Cut):**
   - Publish `valheim-arch-intake` (or dual-branded `arch-twin` / `ArchDyno`) cleanly on GitHub with the **7-Model Sovereign Dyno Sheet** (`dyno-sheet.svg`), live interactive 3D atlas link, and 1-command `Ollama`/`vLLM`/`llama.cpp` quickstart.
   - Distribute one crisp technical write-up (*"Turning 1930s Library of Congress Measured Drawings into Interactive 3D Twins on Local GPUs at $0.00"*) to engineering + local-AI communities — simultaneously validating **Historic Twin Explorer** AND showcasing Derek's **Sovereign FabShop** architecture.
