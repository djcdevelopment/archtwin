# ArchTwin — Library of Congress 50-Structure Stress-Test & Architectural Limits Report

**Date:** 2026-12-12  
**Compiler Core:** `.NET 10` (`ArchTwin.Core`, `ArchTwin.Oracle`, `ArchTwin.Cli`) — `0` warnings, `TreatWarningsAsErrors=true`, zero third-party CAD dependencies  
**Oracle Gate:** `8/8` suites (`40/40` seeds, `oracle_score = 1.0048`) including MechNet.Factory-evolved `ExtravagantFormBuilder.cs` (`154 LoC`, `5/5 PASS`, `1.0204`)  
**Catalog Output:** `50/50` real Library of Congress HABS/HAER/HALS structures across **25 US states & territories**, **`4,872` watertight solids**, **`62,412` triangles**, **`300` exported CAD/game artifacts** (`.archtwin.json`, `.glb`, `.stl`, `.obj`, `.mtl`, `.blueprint`)

---

## 1. Harvest & Local Sovereign GPU Fleet Throughput (`$0.00` Cloud Cost)

| Stage | Metric | Details |
| :--- | :--- | :--- |
| **Live LoC Archive Harvest** | `44` new unique records + `6` curated measured-fit = **`50` real LoC structures** | Fetched via polite `loc.gov/?fo=json` across 13 queries covering 10 extravagant archetypes (`25 s`, `0` overlap with `habs-10.json` or frozen holdout) |
| **Local GPU Classification** | `44/44` classified in **`122.78 s`** wall-clock (`$0.00` cloud cost) | Concurrent dispatch via Door `:8710/v1/chat/completions` (`X-Hearth-Workload-Class: bulk_evolution`, `enable_thinking: false`, per-seat concurrency gates + fail-loud cross-seat retry) |
| **Seat Breakdown** | `am4-vllm`: `22` · `i7-tool-5070`: `11` · `am4-tool-4070ti`: `11` | `i7-tool-5070` averaged `~4.2 s/building`; `am4-tool-4070ti` averaged `~5.3 s/building`; `omen-qwen4-35b` was mid-restart (`HTTP 503`) during the wave and automatically failed over to `am4-vllm` (`~20.5 s/building`) with `0` dropped items and `0` synthetic fallbacks |
| **Factory Codegen (`ExtravagantFormBuilder.cs`)** | **`5/5` watertight seeds PASS** (`154 LoC`, `1.0204`) | Evolved on `MechNet.Factory` (`:8790`, `archtwin-l2-extravagant-builder-v3`, pure unpinned FabShop, Gen 2 `am4-vllm` Batched CoW `n=2` auto-healed from Gen 1 truncation) |
| **Watertight Compilation Audit** | **`50/50` (`100%`) WATERTIGHT** | Every solid audited via `SolidMeshBuilder.AuditWatertight`: `0` boundary edges, `0` non-manifold edges, `0` degenerate triangles, `0` negative-volume solids (`< 1 s` full 50-building compile + 6-format export) |

### Archetype Coverage (50 Real LoC Structures)
- **Measured-Fit HABS Landmarks (`6`):** `co0395` Altman Farm Gambrel Barn (CO), `va0044` 117 Cream Street House (VA), `tx1037` Bastrop Stone Cabin #4 (TX), `ak0535` 105 Dunkel Street Log Cabin (AK), `pa0119` Bertolet-Herbein Log Cabin (PA), `tn0304` The Hermitage West Cabin (TN).
- **Parametric-HABS Extravagant Wave (`44`):**
  - Lighthouses & Towers (`5`): Grosse Point (`il0901`), Hudson-Athens (`ny1544`), North Point (`wi0665`), Cedar Point (`ma0894`), Cape Hatteras Oil House (`nc0605`)
  - Octagon & Round Houses (`4`): Mendota (`il0075`), Elkhorn (`wi0110`), Afton (`mn0049`), DC Ice House (`dc0938`)
  - Round & Polygonal Barns (`4`): Shaker Church Family Round Barn (`ma0103`), Konig-Speicher Octagonal Smokehouse (`pa0118`), Glen Echo Chautauqua Tower (`md1575`), Doughoregan Manor (`md2161`)
  - Civic & Monumental Domes (`5`): Old St. Louis Courthouse (`mo0107`), Colorado County Courthouse (`tx0719`), Old Montgomery County Courthouse (`oh0045`), Old Madison County Courthouse (`al0352`), Holy Assumption Russian Orthodox Church (`ak0069`)
  - Mansard Mansions (`4`): Chateau-sur-Mer (`ri0341`), George Hildreth House (`nj0022`), Fryer's Cottage (`nj0021`), Capt. Edward Penniman Barn (`ma0016`)
  - Victorian Turret Estates (`4`): Norris-Higgins House (`md1464`), C. H. Burroughs House (`oh2024`), Anna & William Hinckley House (`il0905`), Marion National Home (`in0475`)
  - Churches & Steeples (`5`): Avon Congregational (`ct0736`), St. John's Episcopal (`ny1323`), Old Stone Church (`va0257`), Grace Methodist Episcopal (`va2437`), Steeple Building Christiansted (`vi0117`)
  - Bridges & Engineering (`5`): Pleasantville (`pa3662`), Cedarburg (`wi0814`), Busching (`in0214`), Wickecheoke Creek (`nj0548`), Carlisle (`ia0028`)
  - Forts & Stone Mills (`4`): Fort Jefferson (`fl0132`), Fort Washington (`md1313`), Sugar River Grist Mill (`nh0134`), Mount Healthy Mill (`oh0415`)
  - Depots & Grand Estates (`4`): Kenmore Plantation (`va1073`), McGavock House (`tn0038`), Riverside Railroad Depot (`il0907`), Southern Pacific Depot (`tx0547`)

---

## 2. Honest Engineering Limits Exposed Across the 50 Structures

Stress-testing our 5-primitive engine (`box`, `extruded_poly`, `frustum`, `cylinder`, `dome`) against 50 real Library of Congress structures surfaced **138 per-building geometry limit notes** clustering into **6 concrete architectural boundaries**:

### Limit 1 — Rectangular Primary Shell Assumption (Non-Rectangular Plans)
- **Exposed by:** Star forts (`fl0132` Fort Jefferson 6-bastion hexagon, `md1313` Fort Washington polygonal bastions), cruciform churches (`va0257` Old Stone Church transepts, `ny1323` St. John's), octagonal houses (`il0075`, `wi0110`, `mn0049`), and round barns (`ma0103`, `pa0118`).
- **Root Cause:** `MassingCompiler.BuildExteriorWalls` always generates 4 axis-aligned rectangular facade walls `[0..W] × [0..D]`. Octagonal/round buildings currently superimpose an N-sided cylinder over the rectangular base rather than replacing the primary shell with a polygonal wall loop.

### Limit 2 — Curved Surfaces, Arches, Diagonal Truss Webs & Gothic Apertures
- **Exposed by:** Covered bridges (`pa3662` triple Burr stiffening arches, `wi0814` Town lattice, `in0214` Howe diagonals, `nj0548` queen-post bracing), concave/bell-cast Second Empire & Queen Anne roofs (`ny1544`, `ri0341`, `ma0016`, `md1464`), and arched/lancet/rose church openings (`ny1323`, `tx0719`, `ct0736`).
- **Root Cause:** Our `BridgeTruss` emits vertical posts and horizontal chords (no diagonal struts or parabolic arch ribs); `frustum` has linear slopes (no concave lofting); `BuildExteriorWalls` pierces strictly rectangular window openings.

### Limit 3 — Orientation & Axis-Convention Coupling
- **Exposed by:** `pa3662` (Pleasantville Covered Bridge), where `am4-vllm` emitted `widthM = 5.0, depthM = 27.4` (span along Z), while `ExtravagantFormBuilder` anchored covered-bridge abutments and truss chords along X.
- **Mitigation Applied:** Normalized `covered_bridge` span onto X (`widthM >= depthM`) in `HabsCatalogBuilder.cs`; long-term, `ExtravagantFormBuilder` should follow `input.RidgeAxis` for all directional structures.
- **Additional LLM Hygiene Finding:** Early prompt templates with literal example numbers (`"widthM": 14.0`) caused 8B fast lanes (`i7-tool-5070`, `am4-tool-4070ti`) to echo `14.0×10.0×9.5m` across ~14 landmarks. Replacing example literals with typed placeholders + archetype ranges eliminated echoing completely (`0` echoed footprints in the final 44-building run).

### Limit 4 — Archive Search Drift & Outbuilding Contamination
- **Exposed by:** Live LoC full-text search returned `ak0069` (Holy Assumption Russian Orthodox Church, onion-domed log church) under `"courthouse dome"`, `nc0605` (Cape Hatteras Lighthouse *Oil House*) under `"lighthouse measured drawings"`, and `md1575` (Glen Echo Chautauqua Tower) + `md2161` (Doughoregan Manor) under `"circular barn"`.
- **Root Cause:** Text-only LoC queries match incidental keywords in historical notes and ancillary outbuildings without inspecting the actual measured-drawing sheets.

### Limit 5 — Interior Structural Complexity & Sloping Site Topography
- **Exposed by:** Spiral lighthouse stairs (`ny1544`, `wi0665`), multi-tier fort casemates & powder magazines (`fl0132`, `md1313`), hammerbeam nave trusses (`ny1323`), industrial mill shafts/grain chutes (`co0395`, `nh0134`, `oh0415`), and battered walls on sloping grades (`tx1037`).
- **Root Cause:** `MassingCompiler` assumes a flat datum (`Y = 0`), a single interior bisecting wall, and a straight 8-tread staircase.

### Limit 6 — Fine Ornamental & Material-Course Relief
- **Exposed by:** Classical portico column capitals/fluting (`va0044`, `tx0719`, `oh0045`, `va1073`), bracketed Italianate cornices (`tn0038`), brick corbeling (`il0901`), individual saddle-notched log courses (`ak0535`, `tn0304`, `pa0118`), and Queen Anne porch spindlework (`oh2024`, `nj0022`).
- **Root Cause:** Intentional CAD massing abstraction — prioritizing `100%` manifold watertightness and low triangle budgets (`~1.2K` tris/building) over high-poly decorative relief.

---

## 3. Concrete Next Geometry Primitives for Slice 2

1. **`polygon_wall_loop` (N-gon & Star-Fort Wall Shell):** Arbitrary closed 2D footprint polygons with wall thickness + pierced openings per edge — unlocks true octagon houses, round barns, cruciform churches, and bastion star forts (`fl0132`, `md1313`, `il0075`, `ma0103`).
2. **`arch_extrusion` & `curved_roof_loft`:** Segmental/pointed masonry arches for porticoes, bridges (Burr arch ribs), and Gothic apertures, plus multi-ring concave/bell-cast lofted frustums for true Second Empire mansards (`ri0341`, `ny1544`, `md1464`).
3. **`truss_web` (Oriented Strut Primitive):** Watertight oriented box/prism struts between arbitrary `(p0, p1)` endpoints — unlocks Howe, Town lattice, queen-post, and hammerbeam timber trusses (`pa3662`, `wi0814`, `in0214`, `ny1323`).
4. **`spiral_stair` & `sloped_terrain_plinth`:** Helical stepped solids for lighthouses/turrets and stepped grade foundations for hillside structures (`tx1037`, `wi0665`).
5. **Measured-Sheet Perception Intake Gate (`omen-perception :18099`):** Run CLIP + OCR sheet verification on LoC drawing thumbnails before classification so `parametric-habs` buildings upgrade to sheet-verified `measured-fit` (`< 25 mm` reconciliation) and filter out ancillary outbuildings automatically.
