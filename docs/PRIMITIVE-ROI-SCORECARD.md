# ArchTwin Primitive ROI Scorecard — Sovereign GPU Fleet Discovery

- **Generated (UTC):** `2026-12-12T10:35:46Z`
- **Source SQLite DB:** `data/loc-master.db`
- **Total Classified Measured Structures (`fleet_specs`):** **1,200**
- **Measured-Drawing Structures Currently in DB:** **10,195** (full LoC HABS/HAER/HALS measured corpus baseline: **~15,600**)
- **Cloud API Spend:** **`$0.00`** (100% local sovereign HEARTH GPU fleet via Door `:8710`, `X-Hearth-Workload-Class: bulk_evolution`)

## 1. Live Silicon Throughput Receipt

| Metric | Value |
| --- | --- |
| Items Classified This Run | **738 / 738** (100.0% success, 0 honest failures) |
| Retries (Parse / Transport) | 0 / 10 |
| Live GPU Concurrency | **4 seats / 28 parallel slots** |
| Run Wall-Clock Time | **92.40 s** |
| Sustained Fleet Throughput | **7.99 items/sec** (**125 ms/item**) |
| Extrapolated Wall-Clock for Full ~15,600 LoC Measured Structures | **32.6 min** at **`$0.00` cloud cost** |
| Extrapolated Wall-Clock for Current DB (10,195 Measured Structures) | **21.3 min** at **`$0.00` cloud cost** |

### Per-Seat Silicon Breakdown (`fleet_specs`)

| Seat | Classified | Share | Avg Latency (ms) | Avg Out Tokens | Total Out Tokens | Effective Stream tok/s |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| `i7-tool-5070` | 573 | 47.8% | 1923 | 81.3 | 46,573 | 42.3 |
| `am4-tool-4070ti` | 511 | 42.6% | 2162 | 80.1 | 40,917 | 37.0 |
| `am4-vllm` | 116 | 9.7% | 10290 | 68.2 | 7,913 | 6.6 |

## 2. Ranked Primitive ROI Table (All 12 Fixed Geometry Tags)

*Projected unlocks are scaled linearly across the **10,195** measured-drawing structures currently indexed in `data/loc-master.db` (and noted in parentheses for the full ~15,600 LoC measured corpus).*

| Rank | Missing Primitive | Hits (of 1,200) | % of Unique Measured Corpus | Est. Measured Buildings Unlocked | Exemplar LoC Landmarks |
| ---: | --- | ---: | ---: | ---: | --- |
| 1 | `ornate_arcade` | 813 | 67.8% | **6,907** (~10,569 full LoC) | `dc0776` L'Enfant-McMillan Plan of Washington, DC,...; `il0752` Center & Chestnut Streets, Le Roy, McLean...; `ca4333` Parker Center, 150 North Los Angeles Stre... |
| 2 | `industrial_machinery` | 741 | 61.8% | **6,295** (~9,633 full LoC) | `pa0654` Tannery, Monocacy Creek vicinity, Bethleh...; `ca4333` Parker Center, 150 North Los Angeles Stre...; `nj0313` Riverside, West Delaware Street, Burlingt... |
| 3 | `battered_grade` | 709 | 59.1% | **6,024** (~9,217 full LoC) | `dc0776` L'Enfant-McMillan Plan of Washington, DC,...; `il0752` Center & Chestnut Streets, Le Roy, McLean...; `ca4333` Parker Center, 150 North Los Angeles Stre... |
| 4 | `polygon_wall_loop` | 429 | 35.8% | **3,645** (~5,577 full LoC) | `pa0654` Tannery, Monocacy Creek vicinity, Bethleh...; `nj1777` Whitesbog Village & Cranberry Bog, Whites...; `nj0857` Reverend Jacob R. Castner Parsonage, Main... |
| 5 | `cruciform_plan` | 405 | 33.8% | **3,441** (~5,265 full LoC) | `dc0776` L'Enfant-McMillan Plan of Washington, DC,...; `il0752` Center & Chestnut Streets, Le Roy, McLean...; `ca4333` Parker Center, 150 North Los Angeles Stre... |
| 6 | `fort_bastion` | 196 | 16.3% | **1,665** (~2,548 full LoC) | `dc0776` L'Enfant-McMillan Plan of Washington, DC,...; `il0752` Center & Chestnut Streets, Le Roy, McLean...; `ny0656` Boscobel, State Route 9D, Garrison, Putna... |
| 7 | `arch_extrusion` | 175 | 14.6% | **1,487** (~2,275 full LoC) | `wv0160` William Richards Building, Shenandoah Str...; `pa0508` The Cloisters, Ephrata, Lancaster County, PA; `il1012` Beecher Mausoleum, Route 1 and Horner Lan... |
| 8 | `cantilever_deck` | 99 | 8.2% | **841** (~1,287 full LoC) | `la0274` Avery Island Salt Works, Akzo Salt Incorp...; `oh0415` Mount Healthy Mill, Covered Bridge Road,...; `ca4367` John Muir Trail, Lies close to the crest... |
| 9 | `truss_web` | 73 | 6.1% | **620** (~949 full LoC) | `or0386` Historic Columbia River Highway, Troutdal...; `oh0415` Mount Healthy Mill, Covered Bridge Road,...; `va1083` Locust Grove, State Route 641, Stanardsvi... |
| 10 | `spiral_interior` | 65 | 5.4% | **552** (~845 full LoC) | `hi0040` Ali'Iolani Hale, 463 South King Street, H...; `pa0668` U.S. Naval Asylum, Biddle Hall, Gray's Fe...; `oh0348` Florence Graves White House, Mentor Avenu... |
| 11 | `onion_or_ribbed_dome` | 61 | 5.1% | **518** (~793 full LoC) | `pr0076` Castillo de San Felipe del Morro, Northwe...; `pa0837` Fairmount Waterworks, East bank of Schuyl...; `oh2024` C. H. Burroughs House, 1010 Chapel Street... |
| 12 | `curved_mansard` | 28 | 2.3% | **238** (~364 full LoC) | `in0250` Knightstown Academy, Carey Street, Knight...; `va1083` Locust Grove, State Route 641, Stanardsvi...; `va0984` Amherst Street, Winchester, Winchester (I... |

## 3. Complexity & Archetype Breakdown

### Complexity Tiers

| Complexity Tier | Count | Share | Avg Missing Primitives | Avg Envelope (W × D × Ridge m) |
| --- | ---: | ---: | ---: | --- |
| **Extravagant** | 369 | 30.8% | 3.58 | 40.1 × 30.2 × 10.9 m |
| **Compound** | 53 | 4.4% | 2.49 | 29.6 × 18.5 × 11.8 m |
| **Standard** | 778 | 64.8% | 3.01 | 18.2 × 16.5 × 7.5 m |

### Archetype Distribution

| Archetype | Count | Share | Primary Category | Avg Envelope (m) | Top Missing Primitive |
| --- | ---: | ---: | --- | --- | --- |
| `civic_hall` | 271 | 22.6% | Civic & Domes | 31.7 × 24.5 × 9.5 | `ornate_arcade` (261) |
| `cabin` | 265 | 22.1% | Cabins & Cottages | 10.9 × 10.3 × 6.0 | `ornate_arcade` (223) |
| `industrial_mill` | 110 | 9.2% | Industrial & Civil | 39.2 × 29.1 × 10.3 | `industrial_machinery` (109) |
| `barn` | 101 | 8.4% | Barns & Mills | 22.4 × 18.1 × 7.5 | `industrial_machinery` (86) |
| `fort` | 87 | 7.2% | Forts & Military | 35.3 × 32.1 × 8.8 | `fort_bastion` (80) |
| `grand_estate` | 78 | 6.5% | Civic & Domes | 35.1 × 25.9 × 12.0 | `ornate_arcade` (73) |
| `standard` | 62 | 5.2% | Civic & Domes | 21.0 × 14.3 × 8.9 | `ornate_arcade` (29) |
| `church` | 58 | 4.8% | Churches & Steeples | 21.5 × 25.7 × 12.1 | `ornate_arcade` (53) |
| `octagon_house` | 42 | 3.5% | Octagon & Round | 14.6 × 15.5 × 8.0 | `polygon_wall_loop` (40) |
| `railroad_depot` | 28 | 2.3% | Bridges & Engineering | 33.3 × 25.1 × 8.5 | `industrial_machinery` (24) |
| `rowhouse` | 22 | 1.8% | Cabins & Cottages | 14.2 × 17.6 × 7.2 | `ornate_arcade` (21) |
| `truss_bridge` | 22 | 1.8% | Bridges & Engineering | 41.1 × 21.0 × 7.8 | `truss_web` (22) |
| `courthouse` | 15 | 1.2% | Civic & Domes | 34.9 × 27.8 × 14.2 | `cruciform_plan` (14) |
| `lighthouse` | 13 | 1.1% | Lighthouses & Towers | 19.4 × 18.3 × 11.1 | `industrial_machinery` (10) |
| `victorian_turret` | 11 | 0.9% | Mansions & Victorian | 22.6 × 20.4 × 9.3 | `ornate_arcade` (11) |
| `round_barn` | 8 | 0.7% | Barns & Mills | 13.5 × 15.0 × 7.5 | `polygon_wall_loop` (8) |
| `covered_bridge` | 4 | 0.3% | Bridges & Engineering | 24.0 × 18.5 × 6.8 | `arch_extrusion` (3) |
| `mansard_mansion` | 3 | 0.2% | Mansions & Victorian | 34.7 × 24.7 × 13.2 | `ornate_arcade` (3) |

## 4. Recommended Next MechNet.Factory Primitive Tickets (Auto-Ranked by ROI)

### Ticket P1: `ornate_arcade` — Multi-Bay Colonnade, Arcaded Loggia & Double-Tier Veranda Emitter
- **Measured ROI:** **813 / 1,200** classified structures (**67.8%**) -> unlocks est. **6,907** DB measured buildings (~**10,569** across full LoC measured corpus).
- **Target Pure `ArchTwin.Core` Module (`<= 120` LoC):** `src/ArchTwin.Core/OrnateArcadeBuilder.cs`
- **Gap Definition:** Multi-bay colonnades, arcaded loggias, double-tier verandas, decorative balustrades
- **Emitter Contract:** Emit rhythmic multi-bay columned/arched facades, entablatures, double-height verandas, and turned balustrade panels.
- **Benchmark Validation Landmarks:** `dc0776` (L'Enfant-McMillan Plan of Washingto...), `il0752` (Center & Chestnut Streets, Le Roy,...), `ca4333` (Parker Center, 150 North Los Angele...), `nj0313` (Riverside, West Delaware Street, Bu...)

### Ticket P2: `industrial_machinery` — Historic Industrial Rig, Waterwheel, Kiln & Lock Chamber Emitter
- **Measured ROI:** **741 / 1,200** classified structures (**61.8%**) -> unlocks est. **6,295** DB measured buildings (~**9,633** across full LoC measured corpus).
- **Target Pure `ArchTwin.Core` Module (`<= 120` LoC):** `src/ArchTwin.Core/IndustrialMachineryBuilder.cs`
- **Gap Definition:** Waterwheels, cranes, kilns, blast furnaces, canal locks, dams, heavy industrial rigs
- **Emitter Contract:** Parametric geometric assemblies for overshot/undershot waterwheels, timber/steel cranes, masonry kilns, canal locks, and spillway dams.
- **Benchmark Validation Landmarks:** `pa0654` (Tannery, Monocacy Creek vicinity, B...), `ca4333` (Parker Center, 150 North Los Angele...), `nj0313` (Riverside, West Delaware Street, Bu...), `hi0040` (Ali'Iolani Hale, 463 South King Str...)

### Ticket P3: `battered_grade` — Battered Sloping Wall & Stepped Hillside Foundation Emitter
- **Measured ROI:** **709 / 1,200** classified structures (**59.1%**) -> unlocks est. **6,024** DB measured buildings (~**9,217** across full LoC measured corpus).
- **Target Pure `ArchTwin.Core` Module (`<= 120` LoC):** `src/ArchTwin.Core/BatteredGradeBuilder.cs`
- **Gap Definition:** Battered sloping walls, hillside foundations, stepped terraced terrain
- **Emitter Contract:** Emit tapered/battered masonry walls, sloped grade plinths, retaining abutments, and stepped multi-level foundation courses.
- **Benchmark Validation Landmarks:** `dc0776` (L'Enfant-McMillan Plan of Washingto...), `il0752` (Center & Chestnut Streets, Le Roy,...), `ca4333` (Parker Center, 150 North Los Angele...), `nj0313` (Riverside, West Delaware Street, Bu...)

