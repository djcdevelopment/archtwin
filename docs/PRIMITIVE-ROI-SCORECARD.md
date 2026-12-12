# ArchTwin Primitive ROI Scorecard — Sovereign GPU Fleet Discovery

- **Generated (UTC):** `2026-12-12T08:10:34Z`
- **Source SQLite DB:** `/home/derek/work/archtwin/data/loc-master.db`
- **Total Classified Measured Structures (`fleet_specs`):** **462**
- **Measured-Drawing Structures Currently in DB:** **462** (full LoC HABS/HAER/HALS measured corpus baseline: **~15,600**)
- **Cloud API Spend:** **`$0.00`** (100% local sovereign HEARTH GPU fleet via Door `:8710`, `X-Hearth-Workload-Class: bulk_evolution`)

## 1. Live Silicon Throughput Receipt

| Metric | Value |
| --- | --- |
| Items Classified This Run | **462 / 462** (100.0% success, 0 honest failures) |
| Retries (Parse / Transport) | 16 / 0 |
| Live GPU Concurrency | **4 seats / 32 parallel slots** |
| Run Wall-Clock Time | **67.99 s** |
| Sustained Fleet Throughput | **6.80 items/sec** (**147 ms/item**) |
| Extrapolated Wall-Clock for Full ~15,600 LoC Measured Structures | **38.3 min** at **`$0.00` cloud cost** |
| Extrapolated Wall-Clock for Current DB (462 Measured Structures) | **1.1 min** at **`$0.00` cloud cost** |

### Per-Seat Silicon Breakdown (`fleet_specs`)

| Seat | Classified | Share | Avg Latency (ms) | Avg Out Tokens | Total Out Tokens | Effective Stream tok/s |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| `i7-tool-5070` | 217 | 47.0% | 1855 | 79.8 | 17,307 | 43.0 |
| `am4-tool-4070ti` | 191 | 41.3% | 2110 | 78.4 | 14,971 | 37.2 |
| `am4-vllm` | 54 | 11.7% | 8713 | 67.8 | 3,663 | 7.8 |

## 2. Ranked Primitive ROI Table (All 12 Fixed Geometry Tags)

*Projected unlocks are scaled linearly across the **462** measured-drawing structures currently indexed in `/home/derek/work/archtwin/data/loc-master.db` (and noted in parentheses for the full ~15,600 LoC measured corpus).*

| Rank | Missing Primitive | Hits (of 462) | % of Unique Measured Corpus | Est. Measured Buildings Unlocked | Exemplar LoC Landmarks |
| ---: | --- | ---: | ---: | ---: | --- |
| 1 | `ornate_arcade` | 320 | 69.3% | **320** (~10,805 full LoC) | `ak0556` YMCA Gymnasium, 475 State Street, Skagway...; `ar0123` Lewis Brothers' Building, 1 South Bank, F...; `ak0339` Russian-American Company, Building No. 29... |
| 2 | `battered_grade` | 256 | 55.4% | **256** (~8,644 full LoC) | `ar0123` Lewis Brothers' Building, 1 South Bank, F...; `al0965` Rickwood Field, 1137 Second Avenue West,...; `az0292` Painted Desert Inn, Navajo, Apache County... |
| 3 | `industrial_machinery` | 229 | 49.6% | **229** (~7,732 full LoC) | `ak0556` YMCA Gymnasium, 475 State Street, Skagway...; `ar0123` Lewis Brothers' Building, 1 South Bank, F...; `ar0049` Johnson Mill, Johnson Road, Johnson, Wash... |
| 4 | `polygon_wall_loop` | 180 | 39.0% | **180** (~6,078 full LoC) | `ak0556` YMCA Gymnasium, 475 State Street, Skagway...; `az0067` Barrio Libre, West Kennedy & West Sevente...; `ar0123` Lewis Brothers' Building, 1 South Bank, F... |
| 5 | `cruciform_plan` | 129 | 27.9% | **129** (~4,356 full LoC) | `al0965` Rickwood Field, 1137 Second Avenue West,...; `ar1156` Deepwood House, 4697 West Finger Road, Fa...; `ak0413` Sheldon Jackson College, Richard H. Allen... |
| 6 | `fort_bastion` | 93 | 20.1% | **93** (~3,140 full LoC) | `al0426` Southern Market & Municipal Building, 107...; `ar1156` Deepwood House, 4697 West Finger Road, Fa...; `az0047` Pipe Spring Fort, Moccasin, Mohave County... |
| 7 | `arch_extrusion` | 47 | 10.2% | **47** (~1,587 full LoC) | `ak0556` YMCA Gymnasium, 475 State Street, Skagway...; `al0426` Southern Market & Municipal Building, 107...; `al0755` East Alabama Masonic Female Institute, 20... |
| 8 | `onion_or_ribbed_dome` | 36 | 7.8% | **36** (~1,216 full LoC) | `az0258` Montezuma Castle, Off I-17, Camp Verde, Y...; `al0711` Elmoreland, U.S. Highway 241, Glenville,...; `az0061` San Xavier del Bac Mission, Mission Road,... |
| 9 | `spiral_interior` | 30 | 6.5% | **30** (~1,013 full LoC) | `ca3305` Hotel San Diego, 301-385 West Broadway, b...; `al1325` Dexter Avenue King Memorial Baptist Churc...; `ak0388` St. George's Episcopal Church, 100 Lake A... |
| 10 | `cantilever_deck` | 10 | 2.2% | **10** (~338 full LoC) | `az0459` Grand Canyon Lodge, Main Lodge, North Rim...; `ak0555` Meyer Meat Market Building, 495 State Str...; `ak0128` Mount McKinley Headquarters, Administrati... |
| 11 | `truss_web` | 10 | 2.2% | **10** (~338 full LoC) | `ar0049` Johnson Mill, Johnson Road, Johnson, Wash...; `al1293` Early Iron Work, Mobile, Mobile County, AL; `al1172` Maxwell Air Force Base, Building No. 690,... |
| 12 | `curved_mansard` | 6 | 1.3% | **6** (~203 full LoC) | `al0435` Waring House, 351 Government Street, Mobi...; `az0204` Desert Botanical Laboratory, Shop Buildin...; `az0002` J. L. Hubbell Trading Post, Unfinished Sh... |

## 3. Complexity & Archetype Breakdown

### Complexity Tiers

| Complexity Tier | Count | Share | Avg Missing Primitives | Avg Envelope (W × D × Ridge m) |
| --- | ---: | ---: | ---: | --- |
| **Extravagant** | 103 | 22.3% | 3.47 | 38.1 × 30.3 × 11.1 m |
| **Compound** | 16 | 3.5% | 2.19 | 26.2 × 16.2 × 10.8 m |
| **Standard** | 343 | 74.2% | 2.78 | 16.1 × 14.6 × 6.9 m |

### Archetype Distribution

| Archetype | Count | Share | Primary Category | Avg Envelope (m) | Top Missing Primitive |
| --- | ---: | ---: | --- | --- | --- |
| `cabin` | 140 | 30.3% | Cabins & Cottages | 10.0 × 8.8 × 5.3 | `ornate_arcade` (112) |
| `civic_hall` | 82 | 17.7% | Civic & Domes | 31.8 × 23.6 × 9.0 | `ornate_arcade` (79) |
| `fort` | 52 | 11.3% | Forts & Military | 31.7 × 30.3 × 7.9 | `fort_bastion` (50) |
| `barn` | 39 | 8.4% | Barns & Mills | 20.3 × 16.6 × 7.1 | `industrial_machinery` (31) |
| `church` | 34 | 7.4% | Churches & Steeples | 20.8 × 25.3 × 11.8 | `ornate_arcade` (30) |
| `grand_estate` | 34 | 7.4% | Civic & Domes | 32.0 × 24.1 × 11.8 | `ornate_arcade` (30) |
| `octagon_house` | 28 | 6.1% | Octagon & Round | 13.9 × 15.1 × 8.0 | `polygon_wall_loop` (27) |
| `standard` | 21 | 4.5% | Cabins & Cottages | 20.9 × 13.9 × 7.3 | `ornate_arcade` (11) |
| `courthouse` | 10 | 2.2% | Civic & Domes | 33.9 × 26.5 × 13.4 | `ornate_arcade` (10) |
| `industrial_mill` | 6 | 1.3% | Forts & Military | 21.5 × 17.2 × 10.5 | `industrial_machinery` (5) |
| `rowhouse` | 5 | 1.1% | Cabins & Cottages | 12.0 × 16.4 × 7.1 | `polygon_wall_loop` (5) |
| `railroad_depot` | 4 | 0.9% | Industrial & Civil | 38.2 × 16.5 × 9.4 | `arch_extrusion` (4) |
| `round_barn` | 3 | 0.6% | Barns & Mills | 12.0 × 10.0 × 6.5 | `polygon_wall_loop` (3) |
| `victorian_turret` | 2 | 0.4% | Mansions & Victorian | 16.5 × 12.0 × 13.0 | `ornate_arcade` (2) |
| `lighthouse` | 1 | 0.2% | Lighthouses & Towers | 12.0 × 10.0 × 12.0 | `battered_grade` (1) |
| `mansard_mansion` | 1 | 0.2% | Mansions & Victorian | 24.0 × 18.0 × 9.5 | `ornate_arcade` (1) |

## 4. Recommended Next MechNet.Factory Primitive Tickets (Auto-Ranked by ROI)

### Ticket P1: `ornate_arcade` — Multi-Bay Colonnade, Arcaded Loggia & Double-Tier Veranda Emitter
- **Measured ROI:** **320 / 462** classified structures (**69.3%**) -> unlocks est. **320** DB measured buildings (~**10,805** across full LoC measured corpus).
- **Target Pure `ArchTwin.Core` Module (`<= 120` LoC):** `src/ArchTwin.Core/OrnateArcadeBuilder.cs`
- **Gap Definition:** Multi-bay colonnades, arcaded loggias, double-tier verandas, decorative balustrades
- **Emitter Contract:** Emit rhythmic multi-bay columned/arched facades, entablatures, double-height verandas, and turned balustrade panels.
- **Benchmark Validation Landmarks:** `ak0556` (YMCA Gymnasium, 475 State Street, S...), `ar0123` (Lewis Brothers' Building, 1 South B...), `ak0339` (Russian-American Company, Building...), `al0965` (Rickwood Field, 1137 Second Avenue...)

### Ticket P2: `battered_grade` — Battered Sloping Wall & Stepped Hillside Foundation Emitter
- **Measured ROI:** **256 / 462** classified structures (**55.4%**) -> unlocks est. **256** DB measured buildings (~**8,644** across full LoC measured corpus).
- **Target Pure `ArchTwin.Core` Module (`<= 120` LoC):** `src/ArchTwin.Core/BatteredGradeBuilder.cs`
- **Gap Definition:** Battered sloping walls, hillside foundations, stepped terraced terrain
- **Emitter Contract:** Emit tapered/battered masonry walls, sloped grade plinths, retaining abutments, and stepped multi-level foundation courses.
- **Benchmark Validation Landmarks:** `ar0123` (Lewis Brothers' Building, 1 South B...), `al0965` (Rickwood Field, 1137 Second Avenue...), `az0292` (Painted Desert Inn, Navajo, Apache...), `az0258` (Montezuma Castle, Off I-17, Camp Ve...)

### Ticket P3: `industrial_machinery` — Historic Industrial Rig, Waterwheel, Kiln & Lock Chamber Emitter
- **Measured ROI:** **229 / 462** classified structures (**49.6%**) -> unlocks est. **229** DB measured buildings (~**7,732** across full LoC measured corpus).
- **Target Pure `ArchTwin.Core` Module (`<= 120` LoC):** `src/ArchTwin.Core/IndustrialMachineryBuilder.cs`
- **Gap Definition:** Waterwheels, cranes, kilns, blast furnaces, canal locks, dams, heavy industrial rigs
- **Emitter Contract:** Parametric geometric assemblies for overshot/undershot waterwheels, timber/steel cranes, masonry kilns, canal locks, and spillway dams.
- **Benchmark Validation Landmarks:** `ak0556` (YMCA Gymnasium, 475 State Street, S...), `ar0123` (Lewis Brothers' Building, 1 South B...), `ar0049` (Johnson Mill, Johnson Road, Johnson...), `al0965` (Rickwood Field, 1137 Second Avenue...)

